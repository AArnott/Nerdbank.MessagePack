// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;
using PolyType.Roslyn;
using PolyType.Roslyn.Helpers;

namespace Nerdbank.MessagePack.Analyzers;

/// <summary>
/// Emits per-type object converter factories so NativeAOT roots only the map or array converter each shaped type needs.
/// </summary>
[Generator]
public sealed class ObjectConverterGenerator : IIncrementalGenerator
{
	/// <summary>
	/// Display format that omits the <c>global::</c> alias so <c>GenerateShapeFor</c> patterns can match namespace-qualified names.
	/// </summary>
	private static readonly SymbolDisplayFormat QualifiedNameOnlyFormat = new(
		globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
		typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
		memberOptions: SymbolDisplayMemberOptions.IncludeContainingType);

	/// <summary>
	/// Encodings a generated factory can build.
	/// </summary>
	[Flags]
	private enum FactoryEncodings
	{
		/// <summary>
		/// No explicit encoding request.
		/// </summary>
		Default = 0,

		/// <summary>
		/// Map encoding.
		/// </summary>
		Map = 1,

		/// <summary>
		/// Array encoding.
		/// </summary>
		Array = 2,

		/// <summary>
		/// Both map and array encodings.
		/// </summary>
		Both = Map | Array,
	}

	/// <inheritdoc/>
	public void Initialize(IncrementalGeneratorInitializationContext context)
	{
		context.RegisterSourceOutput(context.CompilationProvider, static (spc, compilation) => Execute(spc, compilation));
	}

	/// <summary>
	/// Collects generic types that need a compile-visible factory or preserve stub so PolyType can generate an associated shape.
	/// </summary>
	/// <param name="compilation">The compilation to inspect.</param>
	/// <returns>The generic host types and the nested stub kinds they need.</returns>
	internal static List<(INamedTypeSymbol Host, bool Factory, bool Preserve)> CollectAssociatedTypeStubHosts(Compilation compilation)
	{
		List<(INamedTypeSymbol Host, bool Factory, bool Preserve)> hosts = [];
		if (compilation.AssemblyName == "Nerdbank.MessagePack" ||
			!ReferenceSymbols.TryCreate(compilation, out ReferenceSymbols? referenceSymbols))
		{
			return hosts;
		}

		KnownSymbols knownSymbols = new(compilation);
		INamedTypeSymbol? shapeableInterface = compilation.GetTypeByMetadataName("PolyType.IShapeable`1");
		INamedTypeSymbol? marshalerInterface = compilation.GetTypeByMetadataName("PolyType.IMarshaler`2");
		List<ITypeSymbol> shapeRoots = [];
		List<string> shapePatterns = [];
		CollectShapeRootsFromNamespace(compilation.Assembly.GlobalNamespace, shapeRoots, shapePatterns, referenceSymbols, shapeableInterface);
		CollectTypeShapeExtensionRoots(compilation.Assembly, shapeRoots);
		foreach (IAssemblySymbol referencedAssembly in compilation.SourceModule.ReferencedAssemblySymbols)
		{
			CollectTypeShapeExtensionRoots(referencedAssembly, shapeRoots);
			if (ShouldScanReferencedAssembly(referencedAssembly) && AssemblyCanDeclarePolyTypeShapes(referencedAssembly))
			{
				CollectShapeRootsFromNamespace(referencedAssembly.GlobalNamespace, shapeRoots, shapePatterns, referenceSymbols, shapeableInterface);
			}
		}

		if (shapeRoots.Count == 0 && shapePatterns.Count == 0)
		{
			return hosts;
		}

		PolyTypeShapeSynthesis generator = new(compilation.Assembly, knownSymbols, referenceSymbols, CancellationToken.None, includeDerivedTypes: true);
		foreach (ITypeSymbol shapeRoot in shapeRoots)
		{
			generator.IncludeType(shapeRoot);
		}

		foreach (string pattern in shapePatterns)
		{
			if (pattern.Length == 0)
			{
				continue;
			}

			foreach (INamedTypeSymbol declaredType in GetPatternCandidateTypes(compilation))
			{
				if (declaredType is not { IsGenericType: true, IsDefinition: true } &&
					IsMatch(declaredType.ToDisplayString(QualifiedNameOnlyFormat), pattern))
				{
					generator.IncludeType(declaredType);
				}
			}
		}

		IncludeMarshalerSurrogates(generator, marshalerInterface, compilation);
		return CollectAssociatedTypeStubHosts(compilation, referenceSymbols, shapeRoots, generator, marshalerInterface);
	}

	/// <summary>
	/// Gets the partial type declaration used to extend <paramref name="type"/>, including generic parameters.
	/// </summary>
	/// <param name="type">The type being extended.</param>
	/// <returns>The partial declaration text.</returns>
	internal static string GetPartialTypeDeclaration(INamedTypeSymbol type) => CreatePartialTypeDeclaration(type);

	/// <summary>
	/// Escapes a symbol name when it is a C# keyword.
	/// </summary>
	/// <param name="name">The unescaped symbol name.</param>
	/// <returns>The identifier text that can appear in generated source.</returns>
	internal static string EscapeIdentifier(string name) => EscapeIdentifierCore(name);

	/// <summary>
	/// Returns a <c>new</c> modifier when a nested generated type hides an inherited generated type or a containing type's nested type.
	/// </summary>
	/// <param name="type">The type that will host the nested generated type.</param>
	/// <param name="compilation">The current compilation.</param>
	/// <param name="pendingStubHosts">Generic hosts that will receive stubs in the current stub emission pass.</param>
	/// <param name="memberAccessibility">The accessibility of the generated member that may hide a base member.</param>
	/// <returns><c>new </c> when hiding is visible to the compiler; otherwise an empty string.</returns>
	internal static string GetNewModifier(INamedTypeSymbol type, Compilation compilation, IReadOnlyCollection<INamedTypeSymbol>? pendingStubHosts = null, Accessibility memberAccessibility = Accessibility.Public)
	{
		if (memberAccessibility == Accessibility.Private)
		{
			// Nested types can access private members of their enclosing types, so CS0108 applies there.
			// Top-level derived types cannot access a base type's private members, so `new` would be CS0109.
			return type.ContainingType is null ? string.Empty : GetNewModifier(type, compilation, pendingStubHosts);
		}

		for (INamedTypeSymbol? baseType = type.BaseType; baseType is not null && baseType.SpecialType != SpecialType.System_Object; baseType = baseType.BaseType)
		{
			if (HasAccessibleGeneratedNestedType(baseType) || HostWillReceiveGeneratedNestedType(baseType, pendingStubHosts))
			{
				return "new ";
			}

			for (INamedTypeSymbol? containingType = type.ContainingType; containingType is not null; containingType = containingType.ContainingType)
			{
				if (SymbolEqualityComparer.Default.Equals(containingType, baseType) && CanHostNestedFactory(baseType, compilation))
				{
					return "new ";
				}
			}
		}

		return string.Empty;
	}

	/// <summary>
	/// Collects generic stub hosts from shape roots and models that a generator run has already produced.
	/// </summary>
	/// <param name="compilation">The current compilation.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <param name="shapeRoots">The discovered shape roots.</param>
	/// <param name="generator">The completed shape synthesis.</param>
	/// <param name="marshalerInterface">The marshaler interface used to discover surrogate types.</param>
	/// <returns>The generic host types and the nested stub kinds they need.</returns>
	private static List<(INamedTypeSymbol Host, bool Factory, bool Preserve)> CollectAssociatedTypeStubHosts(
		Compilation compilation,
		ReferenceSymbols referenceSymbols,
		List<ITypeSymbol> shapeRoots,
		PolyTypeShapeSynthesis generator,
		INamedTypeSymbol? marshalerInterface)
	{
		List<(INamedTypeSymbol Host, bool Factory, bool Preserve)> hosts = [];
		Dictionary<INamedTypeSymbol, (bool Factory, bool Preserve)> needed = new(SymbolEqualityComparer.Default);
		foreach (ITypeSymbol shapeRoot in shapeRoots)
		{
			if (shapeRoot is INamedTypeSymbol namedRoot && namedRoot.IsGenericType && namedRoot.ContainsGenericParameters())
			{
				INamedTypeSymbol host = namedRoot.OriginalDefinition;
				if (CanHostNestedFactory(host, compilation))
				{
					needed[host] = needed.TryGetValue(host, out (bool Factory, bool Preserve) existing)
						? (true, existing.Preserve)
						: (true, false);
				}
			}
		}

		foreach (TypeDataModel model in generator.GeneratedModels.Values)
		{
			if (model.Type.TypeKind is TypeKind.Error)
			{
				continue;
			}

			if (!IsObjectConverterModel(model, compilation) ||
				HasCustomConverter(model.Type, referenceSymbols) ||
				model.Type is not INamedTypeSymbol namedType)
			{
				continue;
			}

			INamedTypeSymbol host = namedType.OriginalDefinition;
			if (host.IsGenericType && CanHostNestedFactory(host, compilation))
			{
				needed[host] = needed.TryGetValue(host, out (bool Factory, bool Preserve) existing)
					? (true, existing.Preserve)
					: (true, false);
			}
		}

		foreach (INamedTypeSymbol witness in CollectWitnessTypes(compilation, referenceSymbols))
		{
			INamedTypeSymbol host = witness.OriginalDefinition;
			if (!host.IsGenericType || !CanHostNestedFactory(host, compilation))
			{
				continue;
			}

			if (CollectWitnessFactoryTypeNames(witness, referenceSymbols, generator.GeneratedModels, marshalerInterface, compilation).Count == 0)
			{
				continue;
			}

			needed[host] = needed.TryGetValue(host, out (bool Factory, bool Preserve) existing)
				? (existing.Factory, true)
				: (false, true);
		}

		foreach (KeyValuePair<INamedTypeSymbol, (bool Factory, bool Preserve)> pair in needed.OrderBy(static pair => pair.Key.ToDisplayString(), StringComparer.Ordinal))
		{
			hosts.Add((pair.Key, pair.Value.Factory, pair.Value.Preserve));
		}

		return hosts;
	}

	/// <summary>
	/// Gets the C# accessibility keyword for a generated member.
	/// </summary>
	/// <param name="accessibility">The member accessibility.</param>
	/// <returns>The accessibility keyword.</returns>
	private static string GetAccessibilityKeyword(Accessibility accessibility)
		=> accessibility switch
		{
			Accessibility.Public => "public",
			Accessibility.Internal => "internal",
			Accessibility.Private => "private",
			_ => throw new ArgumentOutOfRangeException(nameof(accessibility), accessibility, "Unsupported generated member accessibility."),
		};

	/// <summary>
	/// Returns whether a pending stub host will introduce a generated nested type on <paramref name="baseType"/>.
	/// </summary>
	/// <param name="baseType">The base type to inspect.</param>
	/// <param name="pendingStubHosts">Generic hosts that will receive stubs, if known.</param>
	/// <returns><see langword="true"/> when a stub will add an accessible nested generated type.</returns>
	private static bool HostWillReceiveGeneratedNestedType(INamedTypeSymbol baseType, IReadOnlyCollection<INamedTypeSymbol>? pendingStubHosts)
	{
		if (pendingStubHosts is null)
		{
			return false;
		}

		foreach (INamedTypeSymbol host in pendingStubHosts)
		{
			if (SymbolEqualityComparer.Default.Equals(host, baseType) ||
				SymbolEqualityComparer.Default.Equals(host, baseType.OriginalDefinition))
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Returns whether <paramref name="type"/> already declares an accessible generated nested factory or preserver.
	/// </summary>
	/// <param name="type">The base type to inspect.</param>
	/// <returns><see langword="true"/> when an accessible generated nested type is present.</returns>
	private static bool HasAccessibleGeneratedNestedType(INamedTypeSymbol type)
	{
		foreach (INamedTypeSymbol nested in type.GetTypeMembers())
		{
			if (nested.Name is not ("__MessagePackFactory" or "__MessagePackPreserve"))
			{
				continue;
			}

			if (nested.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal or Accessibility.Protected or Accessibility.ProtectedOrInternal)
			{
				return true;
			}
		}

		return false;
	}

	private static void Execute(SourceProductionContext context, Compilation compilation)
	{
		if (compilation.AssemblyName == "Nerdbank.MessagePack")
		{
			return;
		}

		if (!ReferenceSymbols.TryCreate(compilation, out ReferenceSymbols? referenceSymbols))
		{
			return;
		}

		KnownSymbols knownSymbols = new(compilation);
		INamedTypeSymbol? shapeableInterface = compilation.GetTypeByMetadataName("PolyType.IShapeable`1");
		INamedTypeSymbol? marshalerInterface = compilation.GetTypeByMetadataName("PolyType.IMarshaler`2");
		List<ITypeSymbol> shapeRoots = [];
		List<string> shapePatterns = [];
		CollectShapeRootsFromNamespace(compilation.Assembly.GlobalNamespace, shapeRoots, shapePatterns, referenceSymbols, shapeableInterface);
		CollectTypeShapeExtensionRoots(compilation.Assembly, shapeRoots);

		foreach (IAssemblySymbol referencedAssembly in compilation.SourceModule.ReferencedAssemblySymbols)
		{
			CollectTypeShapeExtensionRoots(referencedAssembly, shapeRoots);
			if (ShouldScanReferencedAssembly(referencedAssembly) && AssemblyCanDeclarePolyTypeShapes(referencedAssembly))
			{
				CollectShapeRootsFromNamespace(referencedAssembly.GlobalNamespace, shapeRoots, shapePatterns, referenceSymbols, shapeableInterface);
			}
		}

		if (shapeRoots.Count == 0 && shapePatterns.Count == 0)
		{
			return;
		}

		PolyTypeShapeSynthesis generator = new(compilation.Assembly, knownSymbols, referenceSymbols, context.CancellationToken, includeDerivedTypes: true);
		PolyTypeShapeSynthesis naturalGenerator = new(compilation.Assembly, knownSymbols, referenceSymbols, context.CancellationToken, includeDerivedTypes: true, applyWitnessKinds: false);
		foreach (ITypeSymbol shapeRoot in shapeRoots)
		{
			generator.IncludeType(shapeRoot);
			naturalGenerator.IncludeType(shapeRoot);
		}

		foreach (string pattern in shapePatterns)
		{
			if (pattern.Length == 0)
			{
				continue;
			}

			foreach (INamedTypeSymbol declaredType in GetPatternCandidateTypes(compilation))
			{
				if (declaredType is not { IsGenericType: true, IsDefinition: true } &&
					IsMatch(declaredType.ToDisplayString(QualifiedNameOnlyFormat), pattern))
				{
					generator.IncludeType(declaredType);
					naturalGenerator.IncludeType(declaredType);
				}
			}
		}

		IncludeMarshalerSurrogates(generator, marshalerInterface, compilation);
		IncludeMarshalerSurrogates(naturalGenerator, marshalerInterface, compilation);

		List<(string TypeName, string SwitchKey, FactoryEncodings Encodings, INamedTypeSymbol? Type)> types = [];
		Dictionary<ITypeSymbol, TypeDataModel> modelsByType = new(SymbolEqualityComparer.Default);
		Dictionary<ITypeSymbol, TypeDataModel> naturalModelsByType = new(SymbolEqualityComparer.Default);
		FactoryEncodings assemblyEncodings = ReadRequestedEncodings(compilation.Assembly);
		bool needsObjectFactory = false;
		foreach (TypeDataModel model in generator.GeneratedModels.Values)
		{
			modelsByType[model.Type] = model;
		}

		foreach (TypeDataModel model in naturalGenerator.GeneratedModels.Values)
		{
			naturalModelsByType[model.Type] = model;
		}

		HashSet<INamedTypeSymbol> explicitWitnessTypes = new(SymbolEqualityComparer.Default);
		Dictionary<INamedTypeSymbol, FactoryEncodings> witnessEncodings = CollectWitnessEncodings(compilation, referenceSymbols, modelsByType, marshalerInterface, explicitWitnessTypes);
		foreach (TypeDataModel model in generator.GeneratedModels.Values)
		{
			if (model.Type.TypeKind is TypeKind.Error || model.Type.ContainsGenericParameters())
			{
				continue;
			}

			if (model.Type.SpecialType == SpecialType.System_Object)
			{
				needsObjectFactory = true;
			}

			if (!IsObjectConverterModel(model, compilation))
			{
				continue;
			}

			if (HasCustomConverter(model.Type, referenceSymbols))
			{
				continue;
			}

			if (model.Type is not INamedTypeSymbol namedType)
			{
				continue;
			}

			string typeName = namedType.GetFullyQualifiedName();
			FactoryEncodings encodings = ResolveFactoryEncodings(namedType, model, referenceSymbols, assemblyEncodings, witnessEncodings, explicitWitnessTypes, modelsByType);
			if (naturalModelsByType.TryGetValue(namedType, out TypeDataModel? naturalModel) &&
				naturalModel.Kind != model.Kind &&
				!TryReadRequestedEncodings(namedType, out _) &&
				!explicitWitnessTypes.Contains(namedType))
			{
				encodings |= GetNaturalEncodings(namedType, naturalModel, referenceSymbols, naturalModelsByType);
			}

			types.Add((typeName, GetRuntimeTypeName(namedType), encodings, namedType));
		}

		if (needsObjectFactory || shapeRoots.Any(static root => root.SpecialType == SpecialType.System_Object))
		{
			types.Add(("object", "System.Object", FactoryEncodings.Map, null));
		}

		List<INamedTypeSymbol> genericFactoryHosts = CollectGenericFactoryHosts(generator.GeneratedModels, referenceSymbols, compilation);
		foreach (ITypeSymbol shapeRoot in shapeRoots)
		{
			if (shapeRoot is INamedTypeSymbol namedRoot && namedRoot.IsGenericType && namedRoot.ContainsGenericParameters())
			{
				INamedTypeSymbol host = namedRoot.OriginalDefinition;
				if (CanHostNestedFactory(host, compilation) && !genericFactoryHosts.Contains(host))
				{
					genericFactoryHosts.Add(host);
				}
			}
		}

		if (types.Count == 0 && genericFactoryHosts.Count == 0)
		{
			return;
		}

		types.Sort(static (a, b) => string.CompareOrdinal(a.TypeName, b.TypeName));
		string generatedSuffix = SanitizeIdentifier(compilation.AssemblyName ?? "AnonAssembly");
		string encodingsTypeName = "ObjectConverterEncodings_" + generatedSuffix;
		Dictionary<string, FactoryBinding> factoryBindings = BuildFactoryBindings(types, compilation, generatedSuffix);
		StringBuilder source = new();
		source.AppendLine("// <auto-generated />");
		source.AppendLine("#nullable enable");
		source.AppendLine("using System;");
		source.AppendLine("using Nerdbank.MessagePack;");
		source.AppendLine("using PolyType.Abstractions;");
		source.AppendLine();
		source.AppendLine("namespace Nerdbank.MessagePack.Generated");
		source.AppendLine("{");
		source.AppendLine("	/// <summary>");
		source.AppendLine("	/// Lightweight encoding metadata used by JIT runtimes to emulate NativeAOT encoding limits.");
		source.AppendLine("	/// </summary>");
		source.AppendLine("	/// <remarks>");
		source.AppendLine("	/// This table reports compiled encodings without referencing generated converter factories,");
		source.AppendLine("	/// so a JIT serializer can reject an unsupported encoding without instantiating those factories.");
		source.AppendLine("	/// Lookups compare runtime type identity keys so unrelated table entries are not loaded.");
		source.AppendLine("	/// </remarks>");
		source.AppendLine($"	internal static class {encodingsTypeName}");
		source.AppendLine("	{");
		source.AppendLine("		/// <summary>");
		source.AppendLine("		/// Looks up the encodings compiled for <paramref name=\"dataType\"/>.");
		source.AppendLine("		/// </summary>");
		source.AppendLine("		/// <param name=\"dataType\">The data type.</param>");
		source.AppendLine("		/// <param name=\"encodings\">Receives the compiled encodings when this assembly generated them.</param>");
		source.AppendLine("		/// <returns><see langword=\"true\"/> when this assembly compiled encodings for the type.</returns>");
		source.AppendLine("		internal static bool TryGet(Type dataType, out ObjectEncoding encodings)");
		source.AppendLine("		{");
		source.AppendLine("			if (dataType is null)");
		source.AppendLine("			{");
		source.AppendLine("				encodings = default;");
		source.AppendLine("				return false;");
		source.AppendLine("			}");
		source.AppendLine();
		for (int i = 0; i < types.Count; i++)
		{
			AppendEncodingLookup(source, types[i].Type, types[i].Encodings);
		}

		source.AppendLine("			encodings = default;");
		source.AppendLine("			return false;");
		source.AppendLine("		}");
		source.AppendLine("	}");
		source.AppendLine("}");
		source.AppendLine();

		for (int i = 0; i < types.Count; i++)
		{
			List<string> factoryDependencies = types[i].Type is INamedTypeSymbol factoryDependencyType
				? CollectClosedTypeDependencyNames(factoryDependencyType, modelsByType, generator.GeneratedModels, marshalerInterface, compilation)
				: [];
			source.AppendLine("namespace Nerdbank.MessagePack.Generated");
			source.AppendLine("{");
			source.AppendLine($"	internal sealed class {GetFactoryTypeName(generatedSuffix, i)} : IGeneratedObjectConverterFactory");
			source.AppendLine("	{");
			source.AppendLine($"		internal static readonly {GetFactoryTypeName(generatedSuffix, i)} Instance = new();");
			source.AppendLine();
			bool catalogKeyedDiscriminator = types[i].Type is INamedTypeSymbol catalogDiscriminatorType && UnionDiscriminatorRequiresArrayEncoding(catalogDiscriminatorType, compilation);
			FactoryEncodings catalogFactoryEncodings = catalogKeyedDiscriminator && types[i].Encodings == FactoryEncodings.Array ? FactoryEncodings.Both : types[i].Encodings;
			source.AppendLine($"		public global::Nerdbank.MessagePack.ObjectEncoding Encodings => global::Nerdbank.MessagePack.ObjectEncoding.{catalogFactoryEncodings};");

			source.AppendLine();

			// Preserve dependencies after Instance is assigned so a cyclic factory graph cannot observe a null singleton.
			source.AppendLine($"		static {GetFactoryTypeName(generatedSuffix, i)}()");
			source.AppendLine("		{");
			AppendFactoryPreservationCalls(source, "			", factoryDependencies, factoryBindings);
			source.AppendLine("		}");
			source.AppendLine();
			source.AppendLine("		public object? Create(object visitor, object objectShape)");
			source.AppendLine("		{");
			AppendFactoryCreateReturn(source, "			", types[i].TypeName, types[i].Encodings, qualified: false, types[i].Type is INamedTypeSymbol catalogType && HasUnionDiscriminator(catalogType, compilation), catalogKeyedDiscriminator);
			source.AppendLine("		}");
			source.AppendLine("	}");
			source.AppendLine("}");
			source.AppendLine();
		}

		context.AddSource("Nerdbank.MessagePack.ObjectConverterFactories.g.cs", SourceText.From(source.ToString(), Encoding.UTF8));

		Dictionary<INamedTypeSymbol, List<INamedTypeSymbol>> closedTypesByHost = new(SymbolEqualityComparer.Default);
		foreach ((string TypeName, string SwitchKey, FactoryEncodings Encodings, INamedTypeSymbol? Type) type in types)
		{
			if (type.Type is null)
			{
				continue;
			}

			INamedTypeSymbol factoryHost = type.Type.OriginalDefinition;
			if (!closedTypesByHost.TryGetValue(factoryHost, out List<INamedTypeSymbol>? closedTypes))
			{
				closedTypes = [];
				closedTypesByHost[factoryHost] = closedTypes;
			}

			closedTypes.Add(type.Type);
		}

		List<INamedTypeSymbol> pendingStubHosts = CollectAssociatedTypeStubHosts(compilation, referenceSymbols, shapeRoots, generator, marshalerInterface).ConvertAll(static host => host.Host);
		HashSet<INamedTypeSymbol> emittedFactoryDefinitions = new(SymbolEqualityComparer.Default);
		foreach ((string TypeName, string SwitchKey, FactoryEncodings Encodings, INamedTypeSymbol? Type) type in types)
		{
			if (type.Type is null)
			{
				continue;
			}

			INamedTypeSymbol factoryHost = type.Type.OriginalDefinition;
			if (!CanHostNestedFactory(factoryHost, compilation) || !emittedFactoryDefinitions.Add(factoryHost))
			{
				continue;
			}

			EmitNestedFactory(context, factoryHost, closedTypesByHost.TryGetValue(factoryHost, out List<INamedTypeSymbol>? closedTypes) ? closedTypes : [], types, modelsByType, generator.GeneratedModels, marshalerInterface, compilation, referenceSymbols, assemblyEncodings, witnessEncodings, explicitWitnessTypes, factoryBindings, pendingStubHosts);
		}

		foreach (INamedTypeSymbol factoryHost in genericFactoryHosts)
		{
			if (!emittedFactoryDefinitions.Add(factoryHost))
			{
				continue;
			}

			EmitNestedFactory(context, factoryHost, [], types, modelsByType, generator.GeneratedModels, marshalerInterface, compilation, referenceSymbols, assemblyEncodings, witnessEncodings, explicitWitnessTypes, factoryBindings, pendingStubHosts);
		}

		foreach (INamedTypeSymbol witness in CollectWitnessTypes(compilation, referenceSymbols))
		{
			if (!CanHostNestedFactory(witness, compilation))
			{
				continue;
			}

			List<string> preservedTypes = CollectWitnessFactoryTypeNames(witness, referenceSymbols, generator.GeneratedModels, marshalerInterface, compilation);
			if (preservedTypes.Count == 0)
			{
				continue;
			}

			context.AddSource(
				GetGeneratedHintName("Nerdbank.MessagePack.NestedPreserve.", witness),
				SourceText.From(GenerateNestedPreserve(witness, preservedTypes, factoryBindings, compilation, pendingStubHosts), Encoding.UTF8));
		}

		List<string> providerPreservedTypes = CollectAssemblyFactoryTypeNames(compilation, referenceSymbols, generator.GeneratedModels, marshalerInterface, factoryBindings);
		if (providerPreservedTypes.Count > 0)
		{
			context.AddSource(
				"Nerdbank.MessagePack.ProviderPreserve.g.cs",
				SourceText.From(GenerateProviderPreserve(compilation, providerPreservedTypes, factoryBindings), Encoding.UTF8));
		}
	}

	/// <summary>
	/// Builds factory preservation bindings keyed by generated type name.
	/// </summary>
	/// <param name="types">The generated object converter types, already sorted.</param>
	/// <param name="compilation">The current compilation.</param>
	/// <param name="generatedSuffix">The sanitized assembly name used in generated factory type names.</param>
	/// <returns>The factory bindings.</returns>
	private static Dictionary<string, FactoryBinding> BuildFactoryBindings(List<(string TypeName, string SwitchKey, FactoryEncodings Encodings, INamedTypeSymbol? Type)> types, Compilation compilation, string generatedSuffix)
	{
		Dictionary<string, FactoryBinding> bindings = new(StringComparer.Ordinal);
		for (int i = 0; i < types.Count; i++)
		{
			bool canHost = types[i].Type is INamedTypeSymbol namedType && CanHostNestedFactory(namedType.OriginalDefinition, compilation);
			bool registerClosedFactory = canHost
				&& types[i].Type is INamedTypeSymbol genericType
				&& genericType.IsGenericType
				&& !HasAssociatedFactoryStub(genericType.OriginalDefinition);
			FactoryBinding binding = new(i, canHost, generatedSuffix, registerClosedFactory);
			bindings[types[i].TypeName] = binding;
			if (types[i].TypeName == "object")
			{
				bindings["System.Object"] = binding;
				bindings["global::System.Object"] = binding;
			}
		}

		return bindings;
	}

	/// <summary>
	/// Emits preservation or registration calls for the supplied object types.
	/// </summary>
	/// <param name="source">The generated source builder.</param>
	/// <param name="indent">The indent to use for each statement.</param>
	/// <param name="typeNames">The object type names to preserve.</param>
	/// <param name="factoryBindings">Factory preservation bindings for this compilation.</param>
	private static void AppendFactoryPreservationCalls(StringBuilder source, string indent, IReadOnlyList<string> typeNames, IReadOnlyDictionary<string, FactoryBinding> factoryBindings)
	{
		foreach (string typeName in typeNames)
		{
			if (factoryBindings.TryGetValue(typeName, out FactoryBinding binding) && binding.RegisterClosedFactory)
			{
				source.AppendLine($"{indent}global::Nerdbank.MessagePack.GeneratedObjectConverterFacts.RegisterFactory<{typeName}>((global::Nerdbank.MessagePack.IGeneratedObjectConverterFactory){typeName}.__MessagePackCreateFactory());");
			}
			else if (factoryBindings.TryGetValue(typeName, out binding) && !binding.CanHostNestedFactory)
			{
				string registeredTypeName = typeName is "System.Object" or "global::System.Object" ? "object" : typeName;
				source.AppendLine($"{indent}global::Nerdbank.MessagePack.GeneratedObjectConverterFacts.RegisterFactory<{registeredTypeName}>(global::Nerdbank.MessagePack.Generated.{GetFactoryTypeName(binding.GeneratedSuffix, binding.Index)}.Instance);");
			}
			else
			{
				source.AppendLine($"{indent}global::Nerdbank.MessagePack.GeneratedObjectConverterFacts.PreserveObjectFactory<{typeName}>();");
			}
		}
	}

	/// <summary>
	/// Returns whether <paramref name="type"/> can receive a generated nested factory.
	/// </summary>
	/// <param name="type">The candidate data type.</param>
	/// <param name="compilation">The current compilation.</param>
	/// <returns><see langword="true"/> when the type is partial and declared in this compilation.</returns>
	private static bool CanHostNestedFactory(INamedTypeSymbol type, Compilation compilation)
	{
		if (!SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly))
		{
			return false;
		}

		for (INamedTypeSymbol? current = type; current is not null; current = current.ContainingType)
		{
			if (!IsPartial(current) || HasVariantTypeParameters(current))
			{
				return false;
			}
		}

		return true;
	}

	/// <summary>
	/// Returns whether <paramref name="type"/> already hosts a compile-visible factory stub.
	/// </summary>
	/// <param name="type">The generic host type.</param>
	/// <returns><see langword="true"/> when the MSBuild stub target emitted <c>__MessagePackFactory</c>.</returns>
	private static bool HasAssociatedFactoryStub(INamedTypeSymbol type)
		=> type.GetTypeMembers("__MessagePackFactory").Length > 0;

	/// <summary>
	/// Returns whether <paramref name="type"/> declares covariant or contravariant type parameters.
	/// </summary>
	/// <param name="type">The type to inspect.</param>
	/// <returns><see langword="true"/> when any type parameter is variant.</returns>
	private static bool HasVariantTypeParameters(INamedTypeSymbol type)
	{
		foreach (ITypeParameterSymbol parameter in type.TypeParameters)
		{
			if (parameter.Variance != VarianceKind.None)
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Returns whether every declaration of <paramref name="type"/> is partial.
	/// </summary>
	/// <param name="type">The type to inspect.</param>
	/// <returns><see langword="true"/> when the type is partial.</returns>
	private static bool IsPartial(INamedTypeSymbol type)
	{
		if (type.DeclaringSyntaxReferences.Length == 0)
		{
			return false;
		}

		foreach (SyntaxReference syntaxReference in type.DeclaringSyntaxReferences)
		{
			if (syntaxReference.GetSyntax() is not TypeDeclarationSyntax declaration ||
				!declaration.Modifiers.Any(SyntaxKind.PartialKeyword))
			{
				return false;
			}
		}

		return true;
	}

	/// <summary>
	/// Generates a nested converter factory on a partial data type.
	/// </summary>
	/// <param name="type">The partial data type.</param>
	/// <param name="typeName">The fully qualified type name.</param>
	/// <param name="encodings">The encodings the factory should build.</param>
	/// <param name="dependencyTypeNames">Dependent types whose nested factories must be preserved.</param>
	/// <param name="factoryBindings">Factory preservation bindings for this compilation.</param>
	/// <param name="compilation">The current compilation.</param>
	/// <param name="pendingStubHosts">Generic hosts that will receive stubs in this compilation.</param>
	/// <returns>The generated source.</returns>
	private static string GenerateNestedFactory(INamedTypeSymbol type, string typeName, FactoryEncodings encodings, IReadOnlyList<string> dependencyTypeNames, IReadOnlyDictionary<string, FactoryBinding> factoryBindings, Compilation compilation, IReadOnlyCollection<INamedTypeSymbol> pendingStubHosts)
	{
		StringBuilder source = new();
		source.AppendLine("// <auto-generated />");
		source.AppendLine("#nullable enable");
		source.AppendLine();

		string? namespaceName = type.ContainingNamespace is { IsGlobalNamespace: false } containingNamespace
			? containingNamespace.ToDisplayString()
			: null;
		if (namespaceName is not null)
		{
			source.AppendLine($"namespace {namespaceName}");
			source.AppendLine("{");
		}

		Stack<INamedTypeSymbol> containingTypes = new();
		for (INamedTypeSymbol? current = type; current is not null; current = current.ContainingType)
		{
			containingTypes.Push(current);
		}

		int indent = namespaceName is null ? 0 : 1;
		bool associatedStub = type.GetTypeMembers("__MessagePackFactory").Length > 0;
		foreach (INamedTypeSymbol containingType in containingTypes)
		{
			if (SymbolEqualityComparer.Default.Equals(containingType, type))
			{
				source.AppendLine($"{new string('\t', indent)}[global::Nerdbank.MessagePack.GeneratedMessagePackObjectEncodingAttribute(global::Nerdbank.MessagePack.ObjectEncoding.{encodings})]");
				if (!associatedStub)
				{
					source.AppendLine($"{new string('\t', indent)}[global::Nerdbank.MessagePack.GeneratedMessagePackFactoryAttribute({GetNestedGeneratedTypeOfExpression(type, "__MessagePackFactory")})]");
				}
			}

			source.AppendLine($"{new string('\t', indent)}{GetPartialTypeDeclaration(containingType)}");
			source.AppendLine($"{new string('\t', indent)}{{");
			indent++;
		}

		Accessibility createAccessibility = type.IsGenericType && !associatedStub ? Accessibility.Internal : Accessibility.Private;
		source.AppendLine($"{new string('\t', indent)}{GetAccessibilityKeyword(createAccessibility)} {GetNewModifier(type, compilation, pendingStubHosts, createAccessibility)}static object __MessagePackCreateFactory() => __MessagePackFactory.Instance;");
		source.AppendLine();
		if (associatedStub)
		{
			source.AppendLine($"{new string('\t', indent)}{GetNewModifier(type, compilation, pendingStubHosts)}partial class __MessagePackFactory : global::Nerdbank.MessagePack.IGeneratedObjectConverterFactory");
		}
		else
		{
			source.AppendLine($"{new string('\t', indent)}private sealed {GetNewModifier(type, compilation, pendingStubHosts)}class __MessagePackFactory : global::Nerdbank.MessagePack.IGeneratedObjectConverterFactory");
		}

		source.AppendLine($"{new string('\t', indent)}{{");
		source.AppendLine($"{new string('\t', indent + 1)}internal static readonly __MessagePackFactory Instance;");
		source.AppendLine();
		source.AppendLine($"{new string('\t', indent + 1)}static __MessagePackFactory()");
		source.AppendLine($"{new string('\t', indent + 1)}{{");
		source.AppendLine($"{new string('\t', indent + 2)}Instance = new __MessagePackFactory();");
		AppendFactoryPreservationCalls(source, new string('\t', indent + 2), dependencyTypeNames, factoryBindings);
		source.AppendLine($"{new string('\t', indent + 1)}}}");
		source.AppendLine();
		if (associatedStub)
		{
			source.AppendLine($"{new string('\t', indent + 1)}/// <inheritdoc/>");
		}

		bool keyedDiscriminator = UnionDiscriminatorRequiresArrayEncoding(type, compilation);
		FactoryEncodings factoryEncodings = keyedDiscriminator && encodings == FactoryEncodings.Array ? FactoryEncodings.Both : encodings;
		source.AppendLine($"{new string('\t', indent + 1)}public global::Nerdbank.MessagePack.ObjectEncoding Encodings => global::Nerdbank.MessagePack.ObjectEncoding.{factoryEncodings};");

		source.AppendLine();
		if (associatedStub)
		{
			source.AppendLine($"{new string('\t', indent + 1)}/// <inheritdoc/>");
		}

		source.AppendLine($"{new string('\t', indent + 1)}public __MessagePackFactory()");
		source.AppendLine($"{new string('\t', indent + 1)}{{");
		source.AppendLine($"{new string('\t', indent + 2)}_ = Instance;");
		source.AppendLine($"{new string('\t', indent + 1)}}}");
		source.AppendLine();
		if (associatedStub)
		{
			source.AppendLine($"{new string('\t', indent + 1)}/// <inheritdoc/>");
		}

		source.AppendLine($"{new string('\t', indent + 1)}public object? Create(object visitor, object objectShape)");
		source.AppendLine($"{new string('\t', indent + 1)}{{");
		AppendFactoryCreateReturn(source, new string('\t', indent + 2), typeName, encodings, qualified: true, HasUnionDiscriminator(type, compilation), keyedDiscriminator);
		source.AppendLine($"{new string('\t', indent + 1)}}}");
		source.AppendLine($"{new string('\t', indent)}}}");

		for (int i = 0; i < containingTypes.Count; i++)
		{
			indent--;
			source.AppendLine($"{new string('\t', indent)}}}");
		}

		if (namespaceName is not null)
		{
			source.AppendLine("}");
		}

		return source.ToString();
	}

	/// <summary>
	/// Collects partial witness types declared in the current compilation.
	/// </summary>
	/// <param name="compilation">The current compilation.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <returns>The witness types that declare generated shapes.</returns>
	private static List<INamedTypeSymbol> CollectWitnessTypes(Compilation compilation, ReferenceSymbols referenceSymbols)
	{
		List<INamedTypeSymbol> witnesses = [];
		foreach (INamedTypeSymbol declaredType in GetDeclaredTypes(compilation.Assembly.GlobalNamespace))
		{
			foreach (AttributeData attribute in declaredType.GetAttributes())
			{
				if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, referenceSymbols.GenerateShapeAttribute) ||
					SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, referenceSymbols.GenerateShapeForAttribute) ||
					(attribute.AttributeClass?.TypeArguments is [{ }] && SymbolEqualityComparer.Default.Equals(attribute.AttributeClass.ConstructUnboundGenericType(), referenceSymbols.GenerateShapeForGenericAttribute)))
				{
					witnesses.Add(declaredType);
					break;
				}
			}
		}

		return witnesses;
	}

	/// <summary>
	/// Collects object types whose nested factories must be preserved when <paramref name="witness"/> supplies a shape.
	/// </summary>
	/// <param name="witness">The witness type.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <param name="generatedModels">All generated models available to the compilation.</param>
	/// <param name="marshalerInterface">The marshaler interface used to discover surrogate types.</param>
	/// <param name="compilation">The current compilation, used to expand string shape patterns.</param>
	/// <returns>The fully qualified object type names.</returns>
	private static List<string> CollectWitnessFactoryTypeNames(INamedTypeSymbol witness, ReferenceSymbols referenceSymbols, IReadOnlyDictionary<ITypeSymbol, TypeDataModel> generatedModels, INamedTypeSymbol? marshalerInterface, Compilation compilation)
	{
		HashSet<string> names = new(StringComparer.Ordinal);
		foreach (AttributeData attribute in witness.GetAttributes())
		{
			ITypeSymbol? shapedType = null;
			if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, referenceSymbols.GenerateShapeAttribute))
			{
				shapedType = witness;
			}
			else if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, referenceSymbols.GenerateShapeForAttribute) &&
				attribute.ConstructorArguments is [{ Kind: TypedConstantKind.Type, Value: ITypeSymbol constructorType }])
			{
				shapedType = constructorType;
			}
			else if (attribute.AttributeClass?.TypeArguments is [{ } typeArg] &&
				SymbolEqualityComparer.Default.Equals(attribute.AttributeClass.ConstructUnboundGenericType(), referenceSymbols.GenerateShapeForGenericAttribute))
			{
				shapedType = typeArg;
			}
			else if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, referenceSymbols.GenerateShapeForAttribute) &&
				attribute.ConstructorArguments is [{ Kind: TypedConstantKind.Primitive, Value: string pattern }] &&
				pattern.Length > 0)
			{
				foreach (INamedTypeSymbol declaredType in GetPatternCandidateTypes(compilation))
				{
					if (declaredType is not { IsGenericType: true, IsDefinition: true } &&
						IsMatch(declaredType.ToDisplayString(QualifiedNameOnlyFormat), pattern))
					{
						CollectTypeAndMembers(declaredType, generatedModels, names, marshalerInterface, compilation);
					}
				}

				continue;
			}

			if (shapedType is not null)
			{
				CollectTypeAndMembers(shapedType, generatedModels, names, marshalerInterface, compilation);
			}
		}

		List<string> result = names.ToList();
		result.Sort(StringComparer.Ordinal);
		return result;
	}

	/// <summary>
	/// Generates a nested factory preserver on a partial witness type.
	/// </summary>
	/// <param name="type">The partial witness type.</param>
	/// <param name="factoryTypeNames">Object types whose nested factories must be preserved.</param>
	/// <param name="factoryBindings">Factory preservation bindings for this compilation.</param>
	/// <param name="compilation">The current compilation.</param>
	/// <param name="pendingStubHosts">Generic hosts that will receive stubs in this compilation.</param>
	/// <returns>The generated source.</returns>
	private static string GenerateNestedPreserve(INamedTypeSymbol type, IReadOnlyList<string> factoryTypeNames, IReadOnlyDictionary<string, FactoryBinding> factoryBindings, Compilation compilation, IReadOnlyCollection<INamedTypeSymbol> pendingStubHosts)
	{
		StringBuilder source = new();
		source.AppendLine("// <auto-generated />");
		source.AppendLine("#nullable enable");
		source.AppendLine();

		string? namespaceName = type.ContainingNamespace is { IsGlobalNamespace: false } containingNamespace
			? containingNamespace.ToDisplayString()
			: null;
		if (namespaceName is not null)
		{
			source.AppendLine($"namespace {namespaceName}");
			source.AppendLine("{");
		}

		Stack<INamedTypeSymbol> containingTypes = new();
		for (INamedTypeSymbol? current = type; current is not null; current = current.ContainingType)
		{
			containingTypes.Push(current);
		}

		int indent = namespaceName is null ? 0 : 1;
		bool associatedStub = type.GetTypeMembers("__MessagePackPreserve").Length > 0;
		foreach (INamedTypeSymbol containingType in containingTypes)
		{
			if (SymbolEqualityComparer.Default.Equals(containingType, type) && !associatedStub && !type.IsGenericType)
			{
				source.AppendLine($"{new string('\t', indent)}[global::Nerdbank.MessagePack.GeneratedMessagePackFactoryAttribute(typeof(__MessagePackPreserve))]");
			}

			source.AppendLine($"{new string('\t', indent)}{GetPartialTypeDeclaration(containingType)}");
			source.AppendLine($"{new string('\t', indent)}{{");
			indent++;
		}

		source.AppendLine($"{new string('\t', indent)}private {GetNewModifier(type, compilation, pendingStubHosts, Accessibility.Private)}static void __MessagePackCreatePreserve() => _ = new __MessagePackPreserve();");
		source.AppendLine();
		if (associatedStub)
		{
			source.AppendLine($"{new string('\t', indent)}{GetNewModifier(type, compilation, pendingStubHosts)}partial class __MessagePackPreserve");
		}
		else
		{
			source.AppendLine($"{new string('\t', indent)}private sealed {GetNewModifier(type, compilation, pendingStubHosts)}class __MessagePackPreserve");
		}

		source.AppendLine($"{new string('\t', indent)}{{");
		if (associatedStub)
		{
			source.AppendLine($"{new string('\t', indent + 1)}/// <summary>Preserves generated factories required by this witness.</summary>");
		}

		source.AppendLine($"{new string('\t', indent + 1)}public __MessagePackPreserve()");
		source.AppendLine($"{new string('\t', indent + 1)}{{");
		AppendFactoryPreservationCalls(source, new string('\t', indent + 2), factoryTypeNames, factoryBindings);

		source.AppendLine($"{new string('\t', indent + 1)}}}");
		source.AppendLine($"{new string('\t', indent)}}}");

		for (int i = 0; i < containingTypes.Count; i++)
		{
			indent--;
			source.AppendLine($"{new string('\t', indent)}}}");
		}

		if (namespaceName is not null)
		{
			source.AppendLine("}");
		}

		return source.ToString();
	}

	/// <summary>
	/// Collects object types whose factories cannot be nested on the data type and therefore
	/// must be preserved when the assembly shape provider is used.
	/// </summary>
	/// <param name="compilation">The current compilation.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <param name="generatedModels">All generated models available to the compilation.</param>
	/// <param name="marshalerInterface">The marshaler interface used to discover surrogate types.</param>
	/// <param name="factoryBindings">Factory preservation bindings for this compilation.</param>
	/// <returns>The fully qualified object type names.</returns>
	/// <remarks>
	/// Hostable types keep their nested factories through <c>PreserveObjectFactory&lt;T&gt;</c>.
	/// Including them here would root every generated converter whenever application code uses
	/// the assembly shape provider.
	/// </remarks>
	private static List<string> CollectAssemblyFactoryTypeNames(Compilation compilation, ReferenceSymbols referenceSymbols, IReadOnlyDictionary<ITypeSymbol, TypeDataModel> generatedModels, INamedTypeSymbol? marshalerInterface, IReadOnlyDictionary<string, FactoryBinding> factoryBindings)
	{
		HashSet<string> names = new(StringComparer.Ordinal);
		foreach (INamedTypeSymbol witness in CollectWitnessTypes(compilation, referenceSymbols))
		{
			foreach (string typeName in CollectWitnessFactoryTypeNames(witness, referenceSymbols, generatedModels, marshalerInterface, compilation))
			{
				if (factoryBindings.TryGetValue(typeName, out FactoryBinding binding) && !binding.CanHostNestedFactory)
				{
					names.Add(typeName);
				}
			}
		}

		List<string> result = names.ToList();
		result.Sort(StringComparer.Ordinal);
		return result;
	}

	/// <summary>
	/// Emits a factory preserver on PolyType's assembly shape provider.
	/// </summary>
	/// <param name="compilation">The current compilation.</param>
	/// <param name="factoryTypeNames">Object types whose factories must be preserved.</param>
	/// <param name="factoryBindings">Factory preservation bindings for this compilation.</param>
	/// <returns>The generated source.</returns>
	/// <remarks>
	/// PolyType exposes shapes through a separate <c>TypeShapeProvider_*</c> type rather than a nested
	/// provider on the witness. Shape-taking entry points therefore activate the preserver on that
	/// provider type. A DynamicDependency on the provider's static constructor keeps the private
	/// preserve method when application code uses the provider, without running preservation until
	/// serialization asks for it.
	/// </remarks>
	private static string GenerateProviderPreserve(Compilation compilation, IReadOnlyList<string> factoryTypeNames, IReadOnlyDictionary<string, FactoryBinding> factoryBindings)
	{
		string providerName = GetPolyTypeShapeProviderName(compilation.AssemblyName);
		bool emitTrimAttributes = compilation.GetTypeByMetadataName("System.Diagnostics.CodeAnalysis.DynamicDependencyAttribute") is { DeclaredAccessibility: Accessibility.Public };
		StringBuilder source = new();
		source.AppendLine("// <auto-generated />");
		source.AppendLine("#nullable enable");
		source.AppendLine();
		source.AppendLine("namespace PolyType.SourceGenerator");
		source.AppendLine("{");
		source.AppendLine($"	[global::Nerdbank.MessagePack.GeneratedMessagePackFactoryAttribute(typeof({providerName}.__MessagePackPreserve))]");
		source.AppendLine($"	internal sealed partial class {providerName}");
		source.AppendLine("	{");
		if (emitTrimAttributes)
		{
			source.AppendLine("		[global::System.Diagnostics.CodeAnalysis.DynamicDependency(\"__MessagePackCreatePreserve()\", typeof(" + providerName + "))]");
			source.AppendLine($"		static {providerName}()");
			source.AppendLine("		{");
			source.AppendLine("		}");
			source.AppendLine();
			source.AppendLine("		[global::System.Diagnostics.CodeAnalysis.DynamicDependency(global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.PublicConstructors | global::System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.NonPublicConstructors, typeof(__MessagePackPreserve))]");
		}

		source.AppendLine("		private static void __MessagePackCreatePreserve() => _ = new __MessagePackPreserve();");
		source.AppendLine();
		source.AppendLine("		private sealed class __MessagePackPreserve");
		source.AppendLine("		{");
		source.AppendLine("			public __MessagePackPreserve()");
		source.AppendLine("			{");
		AppendFactoryPreservationCalls(source, "				", factoryTypeNames, factoryBindings);
		source.AppendLine("			}");
		source.AppendLine("		}");
		source.AppendLine("	}");
		source.AppendLine("}");
		return source.ToString();
	}

	/// <summary>
	/// Collects dependent object types for a closed generated factory.
	/// </summary>
	/// <param name="closedType">The closed object type whose converter is being generated.</param>
	/// <param name="modelsByType">Generated models keyed by type symbol.</param>
	/// <param name="generatedModels">All generated models available to the compilation.</param>
	/// <param name="marshalerInterface">The marshaler interface used to discover surrogate types.</param>
	/// <param name="compilation">The current compilation.</param>
	/// <returns>The fully qualified dependent type names.</returns>
	private static List<string> CollectClosedTypeDependencyNames(
		INamedTypeSymbol closedType,
		Dictionary<ITypeSymbol, TypeDataModel> modelsByType,
		IReadOnlyDictionary<ITypeSymbol, TypeDataModel> generatedModels,
		INamedTypeSymbol? marshalerInterface,
		Compilation compilation)
	{
		HashSet<string> names = new(StringComparer.Ordinal);
		if (modelsByType.TryGetValue(closedType, out TypeDataModel? closedModel))
		{
			CollectDependencyTypeNames(closedModel, generatedModels, names, marshalerInterface, compilation);
		}

		List<string> result = names.ToList();
		result.Sort(StringComparer.Ordinal);
		return result;
	}

	/// <summary>
	/// Collects fully qualified names of dependent types whose nested factories must be preserved
	/// before this type's converter is built.
	/// </summary>
	/// <param name="factoryHost">The type that hosts the nested factory.</param>
	/// <param name="closedTypes">The closed instantiations of <paramref name="factoryHost"/> seen in this compilation.</param>
	/// <param name="modelsByType">Generated models keyed by type symbol.</param>
	/// <param name="generatedModels">All generated models available to the compilation.</param>
	/// <param name="marshalerInterface">The marshaler interface used to discover surrogate types.</param>
	/// <param name="compilation">The current compilation.</param>
	/// <returns>The fully qualified dependent type names.</returns>
	/// <remarks>
	/// Open type parameters are omitted. A generated factory cannot pass an unannotated type parameter
	/// to <c>PreserveObjectFactory&lt;T&gt;</c>, and annotating the user's type parameters would force
	/// every generic consumer of that type to repeat the annotation. Closed instantiations contribute
	/// concrete dependency names instead.
	/// </remarks>
	private static List<string> CollectDependencyTypeNames(
		INamedTypeSymbol factoryHost,
		IReadOnlyList<INamedTypeSymbol> closedTypes,
		Dictionary<ITypeSymbol, TypeDataModel> modelsByType,
		IReadOnlyDictionary<ITypeSymbol, TypeDataModel> generatedModels,
		INamedTypeSymbol? marshalerInterface,
		Compilation compilation)
	{
		HashSet<string> names = new(StringComparer.Ordinal);
		foreach (INamedTypeSymbol closedType in closedTypes)
		{
			if (modelsByType.TryGetValue(closedType, out TypeDataModel? closedModel))
			{
				CollectDependencyTypeNames(closedModel, generatedModels, names, marshalerInterface, compilation);
			}
		}

		if (modelsByType.TryGetValue(factoryHost, out TypeDataModel? hostModel))
		{
			CollectDependencyTypeNames(hostModel, generatedModels, names, marshalerInterface, compilation);
		}

		List<string> result = names.ToList();
		result.Sort(StringComparer.Ordinal);
		return result;
	}

	/// <summary>
	/// Adds dependent generated object types reachable from <paramref name="model"/>.
	/// </summary>
	/// <param name="model">The model whose members and derived types are inspected.</param>
	/// <param name="generatedModels">All generated models available to the compilation.</param>
	/// <param name="names">The set that receives dependent type names.</param>
	/// <param name="marshalerInterface">The marshaler interface used to discover surrogate types.</param>
	/// <param name="compilation">The current compilation.</param>
	private static void CollectDependencyTypeNames(TypeDataModel model, IReadOnlyDictionary<ITypeSymbol, TypeDataModel> generatedModels, HashSet<string> names, INamedTypeSymbol? marshalerInterface, Compilation compilation)
	{
		foreach (DerivedTypeModel derivedType in model.DerivedTypes)
		{
			CollectTypeAndMembers(derivedType.Type, generatedModels, names, marshalerInterface, compilation);
		}

		CollectFSharpUnionCaseFactories(model.Type, generatedModels, names, marshalerInterface, compilation);

		if (model is ObjectDataModel objectModel)
		{
			foreach (PropertyDataModel property in objectModel.Properties)
			{
				CollectTypeAndMembers(property.PropertyType, generatedModels, names, marshalerInterface, compilation);
			}

			foreach (ConstructorDataModel constructor in objectModel.Constructors)
			{
				foreach (ParameterDataModel parameter in constructor.Parameters)
				{
					CollectTypeAndMembers(parameter.Parameter.Type, generatedModels, names, marshalerInterface, compilation);
				}
			}
		}
		else if (model is TupleDataModel tupleModel)
		{
			foreach (PropertyDataModel property in tupleModel.Elements)
			{
				CollectTypeAndMembers(property.PropertyType, generatedModels, names, marshalerInterface, compilation);
			}
		}
		else if (model is CSharpUnionDataModel unionModel)
		{
			foreach (UnionCaseDataModel unionCase in unionModel.UnionCases)
			{
				CollectTypeAndMembers(unionCase.Type, generatedModels, names, marshalerInterface, compilation);
			}
		}

		if (marshalerInterface is not null && TryGetMarshalerSurrogateType(model.Type, marshalerInterface, compilation) is ITypeSymbol surrogate)
		{
			CollectTypeAndMembers(surrogate, generatedModels, names, marshalerInterface, compilation);
		}
	}

	/// <summary>
	/// Adds generated object types reachable from <paramref name="type"/>, including array elements and generic arguments.
	/// </summary>
	/// <param name="type">The type to inspect.</param>
	/// <param name="generatedModels">All generated models available to the compilation.</param>
	/// <param name="names">The set that receives dependent type names.</param>
	/// <param name="marshalerInterface">The marshaler interface used to discover surrogate types.</param>
	/// <param name="compilation">The current compilation.</param>
	/// <param name="walkObjectMembers">Whether to walk object, tuple, and union members so encoding requests reach nested types.</param>
	private static void CollectTypeAndMembers(ITypeSymbol type, IReadOnlyDictionary<ITypeSymbol, TypeDataModel> generatedModels, HashSet<string> names, INamedTypeSymbol? marshalerInterface, Compilation compilation, bool walkObjectMembers = false)
		=> CollectTypeAndMembers(type, generatedModels, names, marshalerInterface, compilation, new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default), walkObjectMembers);

	/// <summary>
	/// Adds object converter factories for the cases of an F# union.
	/// </summary>
	/// <param name="type">The type that may be an F# union.</param>
	/// <param name="generatedModels">All generated models available to the compilation.</param>
	/// <param name="names">The set that receives dependent type names.</param>
	/// <param name="marshalerInterface">The marshaler interface used to discover surrogate types.</param>
	/// <param name="compilation">The current compilation.</param>
	private static void CollectFSharpUnionCaseFactories(ITypeSymbol type, IReadOnlyDictionary<ITypeSymbol, TypeDataModel> generatedModels, HashSet<string> names, INamedTypeSymbol? marshalerInterface, Compilation compilation)
	{
		if (type is not INamedTypeSymbol unionType || !PolyTypeShapeSynthesis.IsFSharpUnion(unionType))
		{
			return;
		}

		foreach (INamedTypeSymbol caseType in PolyTypeShapeSynthesis.GetFSharpUnionCaseTypes(unionType))
		{
			CollectTypeAndMembers(caseType, generatedModels, names, marshalerInterface, compilation);
		}
	}

	/// <summary>
	/// Adds generated object types reachable from <paramref name="type"/>, including array elements and generic arguments.
	/// </summary>
	/// <param name="type">The type to inspect.</param>
	/// <param name="generatedModels">All generated models available to the compilation.</param>
	/// <param name="names">The set that receives dependent type names.</param>
	/// <param name="marshalerInterface">The marshaler interface used to discover surrogate types.</param>
	/// <param name="compilation">The current compilation.</param>
	/// <param name="visited">Types already inspected, used to break collection cycles.</param>
	/// <param name="walkObjectMembers">Whether to walk object, tuple, and union members. Encoding collection needs this so a witness opt-in reaches nested types; factory preservation leaves nested hostable types to each factory's dependency list so unused graphs stay trimmed.</param>
	private static void CollectTypeAndMembers(ITypeSymbol type, IReadOnlyDictionary<ITypeSymbol, TypeDataModel> generatedModels, HashSet<string> names, INamedTypeSymbol? marshalerInterface, Compilation compilation, HashSet<ITypeSymbol> visited, bool walkObjectMembers)
	{
		if (!visited.Add(type))
		{
			return;
		}

		if (type is IArrayTypeSymbol arrayType)
		{
			CollectTypeAndMembers(arrayType.ElementType, generatedModels, names, marshalerInterface, compilation, visited, walkObjectMembers);
			return;
		}

		if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [ITypeSymbol underlying] })
		{
			CollectTypeAndMembers(underlying, generatedModels, names, marshalerInterface, compilation, visited, walkObjectMembers);
			return;
		}

		if (type is INamedTypeSymbol namedType)
		{
			if (namedType.IsGenericType)
			{
				foreach (ITypeSymbol argument in namedType.TypeArguments)
				{
					CollectTypeAndMembers(argument, generatedModels, names, marshalerInterface, compilation, visited, walkObjectMembers);
				}
			}

			if (namedType.SpecialType == SpecialType.System_Object)
			{
				names.Add("object");
			}

			if (PolyTypeShapeSynthesis.IsFSharpUnion(namedType))
			{
				foreach (INamedTypeSymbol caseType in PolyTypeShapeSynthesis.GetFSharpUnionCaseTypes(namedType))
				{
					if (!SymbolEqualityComparer.Default.Equals(caseType, namedType))
					{
						CollectTypeAndMembers(caseType, generatedModels, names, marshalerInterface, compilation, visited, walkObjectMembers);
					}
				}
			}

			if (generatedModels.TryGetValue(namedType, out TypeDataModel? model))
			{
				if (IsObjectConverterModel(model, compilation) && !namedType.ContainsGenericParameters())
				{
					names.Add(namedType.GetFullyQualifiedName());
				}

				if (walkObjectMembers)
				{
					if (model is ObjectDataModel objectModel)
					{
						foreach (PropertyDataModel property in objectModel.Properties)
						{
							CollectTypeAndMembers(property.PropertyType, generatedModels, names, marshalerInterface, compilation, visited, walkObjectMembers);
						}

						foreach (ConstructorDataModel constructor in objectModel.Constructors)
						{
							foreach (ParameterDataModel parameter in constructor.Parameters)
							{
								CollectTypeAndMembers(parameter.Parameter.Type, generatedModels, names, marshalerInterface, compilation, visited, walkObjectMembers);
							}
						}
					}
					else if (model is TupleDataModel tupleModel)
					{
						foreach (PropertyDataModel element in tupleModel.Elements)
						{
							CollectTypeAndMembers(element.PropertyType, generatedModels, names, marshalerInterface, compilation, visited, walkObjectMembers);
						}
					}
					else if (model is CSharpUnionDataModel unionModel)
					{
						foreach (UnionCaseDataModel unionCase in unionModel.UnionCases)
						{
							CollectTypeAndMembers(unionCase.Type, generatedModels, names, marshalerInterface, compilation, visited, walkObjectMembers);
						}
					}
				}

				if (model is EnumerableDataModel enumerableModel)
				{
					CollectTypeAndMembers(enumerableModel.ElementType, generatedModels, names, marshalerInterface, compilation, visited, walkObjectMembers);
				}
				else if (model is DictionaryDataModel dictionaryModel)
				{
					CollectTypeAndMembers(dictionaryModel.KeyType, generatedModels, names, marshalerInterface, compilation, visited, walkObjectMembers);
					CollectTypeAndMembers(dictionaryModel.ValueType, generatedModels, names, marshalerInterface, compilation, visited, walkObjectMembers);
				}
				else if (model is OptionalDataModel optionalModel)
				{
					CollectTypeAndMembers(optionalModel.ElementType, generatedModels, names, marshalerInterface, compilation, visited, walkObjectMembers);
				}

				foreach (DerivedTypeModel derivedType in model.DerivedTypes)
				{
					CollectTypeAndMembers(derivedType.Type, generatedModels, names, marshalerInterface, compilation, visited, walkObjectMembers);
				}
			}

			if (marshalerInterface is not null && TryGetMarshalerSurrogateType(namedType, marshalerInterface, compilation) is ITypeSymbol surrogate)
			{
				CollectTypeAndMembers(surrogate, generatedModels, names, marshalerInterface, compilation, visited, walkObjectMembers);
			}
		}
	}

	/// <summary>
	/// Gets the partial type declaration used to extend <paramref name="type"/>, including generic parameters.
	/// </summary>
	/// <param name="type">The type being extended.</param>
	/// <returns>The partial declaration text.</returns>
	private static string CreatePartialTypeDeclaration(INamedTypeSymbol type)
	{
		string declaration = $"partial {GetTypeKindKeyword(type)} {EscapeIdentifierCore(type.Name)}";
		if (type.TypeParameters.Length > 0)
		{
			declaration += "<" + string.Join(", ", type.TypeParameters.Select(GetTypeParameterDeclaration)) + ">";
		}

		return declaration;
	}

	/// <summary>
	/// Gets a type-parameter declaration, including variance and identifier escaping.
	/// </summary>
	/// <param name="parameter">The type parameter to declare.</param>
	/// <returns>The type-parameter text.</returns>
	private static string GetTypeParameterDeclaration(ITypeParameterSymbol parameter)
	{
		string variance = parameter.Variance switch
		{
			VarianceKind.Out => "out ",
			VarianceKind.In => "in ",
			_ => string.Empty,
		};
		return variance + EscapeIdentifierCore(parameter.Name);
	}

	/// <summary>
	/// Escapes a symbol name when it is a C# keyword.
	/// </summary>
	/// <param name="name">The unescaped symbol name.</param>
	/// <returns>The identifier text that can appear in generated source.</returns>
	private static string EscapeIdentifierCore(string name)
		=> SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None && SyntaxFacts.GetContextualKeywordKind(name) == SyntaxKind.None
			? name
			: "@" + name;

	/// <summary>
	/// Gets the C# keyword used to extend <paramref name="type"/> with a partial declaration.
	/// </summary>
	/// <param name="type">The type being extended.</param>
	/// <returns>The partial declaration keyword.</returns>
	private static string GetTypeKindKeyword(INamedTypeSymbol type)
	{
		foreach (SyntaxReference syntaxReference in type.DeclaringSyntaxReferences)
		{
			SyntaxNode syntax = syntaxReference.GetSyntax();
			if (syntax is TypeDeclarationSyntax declaration && declaration.Keyword.Text == "union")
			{
				return "union";
			}

			if (syntax.Kind().ToString().Contains("Union", StringComparison.Ordinal))
			{
				return "union";
			}
		}

		if (type.TypeKind == TypeKind.Interface)
		{
			return "interface";
		}

		if (type.TypeKind == TypeKind.Struct)
		{
			return type.IsRecord ? "record struct" : "struct";
		}

		if (type.IsRecord)
		{
			return "record";
		}

		return "class";
	}

	/// <summary>
	/// Builds the string returned by <see cref="Type.ToString"/> for <paramref name="type"/>.
	/// </summary>
	/// <param name="type">The type symbol.</param>
	/// <returns>The runtime type name.</returns>
	private static string GetRuntimeTypeName(ITypeSymbol type)
	{
		if (type is IArrayTypeSymbol arrayType)
		{
			return GetRuntimeTypeName(arrayType.ElementType) + "[" + new string(',', arrayType.Rank - 1) + "]";
		}

		if (type is not INamedTypeSymbol namedType)
		{
			return type.ToDisplayString();
		}

		string name = namedType.ContainingType is not null
			? GetRuntimeTypeName(namedType.ContainingType) + "+" + namedType.MetadataName
			: namedType.ContainingNamespace is { IsGlobalNamespace: false } containingNamespace
				? containingNamespace.ToDisplayString() + "." + namedType.MetadataName
				: namedType.MetadataName;

		if (namedType.IsGenericType && !namedType.IsUnboundGenericType && namedType.TypeArguments.Length > 0 && !namedType.TypeArguments.Any(static argument => argument.TypeKind == TypeKind.TypeParameter))
		{
			name += "[" + string.Join(",", namedType.TypeArguments.Select(GetRuntimeTypeName)) + "]";
		}

		return name;
	}

	private static bool HasCustomConverter(ISymbol symbol, ReferenceSymbols referenceSymbols)
		=> TryGetCustomConverterType(symbol, referenceSymbols) is not null;

	/// <summary>
	/// Gets the custom converter type declared on <paramref name="symbol"/>, if any.
	/// </summary>
	/// <param name="symbol">The type or member to inspect.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <returns>The converter type, or <see langword="null"/>.</returns>
	private static INamedTypeSymbol? TryGetCustomConverterType(ISymbol symbol, ReferenceSymbols referenceSymbols)
	{
		foreach (AttributeData attribute in symbol.GetAttributes())
		{
			if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, referenceSymbols.MessagePackConverterAttribute) &&
				attribute.ConstructorArguments is [{ Kind: TypedConstantKind.Type, Value: INamedTypeSymbol converterType }])
			{
				return converterType;
			}
		}

		return null;
	}

	/// <summary>
	/// Returns whether a custom converter on <paramref name="property"/> can deserialize into an existing collection.
	/// </summary>
	/// <param name="property">The getter-only collection property.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <returns><see langword="true"/> when the converter implements <c>IDeserializeInto&lt;T&gt;</c>.</returns>
	private static bool CustomConverterSupportsInPlaceDeserialization(PropertyDataModel property, ReferenceSymbols referenceSymbols)
	{
		INamedTypeSymbol? converterType = TryGetCustomConverterType(property.PropertySymbol, referenceSymbols) ?? TryGetCustomConverterType(property.PropertyType, referenceSymbols);
		if (converterType is null)
		{
			return false;
		}

		INamedTypeSymbol? deserializeInto = property.PropertySymbol.ContainingAssembly?.GetTypeByMetadataName("Nerdbank.MessagePack.IDeserializeInto`1")
			?? converterType.ContainingAssembly?.GetTypeByMetadataName("Nerdbank.MessagePack.IDeserializeInto`1");
		if (deserializeInto is null)
		{
			foreach (INamedTypeSymbol iface in converterType.AllInterfaces)
			{
				if (iface.Name == "IDeserializeInto" && iface.TypeArguments.Length == 1)
				{
					return true;
				}
			}

			return false;
		}

		foreach (INamedTypeSymbol iface in converterType.AllInterfaces)
		{
			if (SymbolEqualityComparer.Default.Equals(iface.OriginalDefinition, deserializeInto))
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Gets the natural encodings for an object model, emitting both encodings when a keyed getter-only collection can be excluded by a runtime converter.
	/// </summary>
	/// <param name="model">The generated model.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <param name="modelsByType">Generated models keyed by type symbol.</param>
	/// <returns>The natural map, array, or both encodings.</returns>
	private static FactoryEncodings GetObjectNaturalEncodings(TypeDataModel model, ReferenceSymbols referenceSymbols, IReadOnlyDictionary<ITypeSymbol, TypeDataModel> modelsByType)
	{
		if (model is TupleDataModel || IsSystemTupleType(model.Type))
		{
			return FactoryEncodings.Array;
		}

		if (model is not ObjectDataModel objectModel)
		{
			return FactoryEncodings.Map;
		}

		bool stableArray = false;
		bool runtimeDependentArray = false;
		foreach (PropertyDataModel property in objectModel.Properties)
		{
			bool discriminator = HasUnionDiscriminatorAttribute(property.PropertySymbol, referenceSymbols) ||
				(property.BaseSymbol is not null && HasUnionDiscriminatorAttribute(property.BaseSymbol, referenceSymbols));
			if (!discriminator && !IsSerializableObjectMember(property, objectModel, modelsByType, referenceSymbols))
			{
				continue;
			}

			if (!HasKeyAttribute(property.PropertySymbol, referenceSymbols) &&
				(property.BaseSymbol is null || !HasKeyAttribute(property.BaseSymbol, referenceSymbols)))
			{
				continue;
			}

			if (IsRuntimeDependentCollectionMember(property, objectModel, modelsByType, referenceSymbols))
			{
				runtimeDependentArray = true;
			}
			else
			{
				stableArray = true;
			}
		}

		if (stableArray)
		{
			return FactoryEncodings.Array;
		}

		return runtimeDependentArray ? FactoryEncodings.Both : FactoryEncodings.Map;
	}

	private static bool HasKeyAttribute(ISymbol symbol, ReferenceSymbols referenceSymbols)
	{
		foreach (AttributeData attribute in symbol.GetAttributes())
		{
			if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, referenceSymbols.KeyAttribute))
			{
				return true;
			}
		}

		return false;
	}

	private static void CollectShapeRootsFromNamespace(
		INamespaceSymbol namespaceSymbol,
		ICollection<ITypeSymbol> shapeRoots,
		ICollection<string> shapePatterns,
		ReferenceSymbols referenceSymbols,
		INamedTypeSymbol? shapeableInterface)
	{
		foreach (INamedTypeSymbol declaredType in GetDeclaredTypes(namespaceSymbol))
		{
			CollectShapeRoots(declaredType, shapeRoots, shapePatterns, referenceSymbols);
			if (shapeableInterface is not null &&
				declaredType is not { IsGenericType: true, IsDefinition: true } &&
				ImplementsShapeable(declaredType, shapeableInterface))
			{
				shapeRoots.Add(declaredType);
			}
		}
	}

	private static bool ShouldScanReferencedAssembly(IAssemblySymbol assembly)
	{
		string name = assembly.Identity.Name;
		return name is not ("Nerdbank.MessagePack" or "PolyType" or "mscorlib" or "netstandard");
	}

	/// <summary>
	/// Returns whether <paramref name="assembly"/> can declare PolyType shape attributes or implement <c>IShapeable</c>.
	/// </summary>
	/// <param name="assembly">The referenced assembly to inspect.</param>
	/// <returns><see langword="true"/> when the assembly references PolyType.</returns>
	private static bool AssemblyCanDeclarePolyTypeShapes(IAssemblySymbol assembly)
	{
		foreach (IModuleSymbol module in assembly.Modules)
		{
			foreach (AssemblyIdentity identity in module.ReferencedAssemblies)
			{
				if (identity.Name is "PolyType")
				{
					return true;
				}
			}
		}

		return false;
	}

	private static bool ImplementsShapeable(INamedTypeSymbol type, INamedTypeSymbol shapeableInterface)
	{
		foreach (INamedTypeSymbol iface in type.AllInterfaces)
		{
			if (SymbolEqualityComparer.Default.Equals(iface.OriginalDefinition, shapeableInterface))
			{
				return true;
			}
		}

		return false;
	}

	private static void IncludeMarshalerSurrogates(PolyTypeShapeSynthesis generator, INamedTypeSymbol? marshalerInterface, Compilation compilation)
	{
		if (marshalerInterface is null)
		{
			return;
		}

		HashSet<ITypeSymbol> included = new(SymbolEqualityComparer.Default);
		bool added;
		do
		{
			added = false;
			foreach (ITypeSymbol type in generator.GeneratedModels.Keys.ToArray())
			{
				if (TryGetMarshalerSurrogateType(type, marshalerInterface, compilation) is ITypeSymbol surrogate && included.Add(surrogate))
				{
					generator.IncludeType(surrogate);
					added = true;
				}
			}
		}
		while (added);
	}

	private static ITypeSymbol? TryGetMarshalerSurrogateType(ITypeSymbol type, INamedTypeSymbol marshalerInterface, Compilation compilation)
	{
		if (TryGetMarshalerSurrogateTypeFromAttributes(type, type.GetAttributes(), marshalerInterface) is ITypeSymbol typeSurrogate)
		{
			return typeSurrogate;
		}

		foreach (AttributeData attribute in EnumerateWitnessShapeAttributes(compilation))
		{
			if (!WitnessAttributeShapesType(attribute, type))
			{
				continue;
			}

			if (TryGetMarshalerSurrogateTypeFromAttributes(type, [attribute], marshalerInterface) is ITypeSymbol witnessSurrogate)
			{
				return witnessSurrogate;
			}
		}

		foreach (AttributeData attribute in EnumerateTypeShapeExtensionAttributes(compilation))
		{
			if (attribute.ConstructorArguments is not [{ Kind: TypedConstantKind.Type, Value: ITypeSymbol targetType }])
			{
				continue;
			}

			bool matchesTarget = SymbolEqualityComparer.Default.Equals(targetType, type) ||
				(targetType is INamedTypeSymbol { IsGenericType: true, IsDefinition: true } openTarget &&
					type is INamedTypeSymbol namedType &&
					SymbolEqualityComparer.Default.Equals(namedType.OriginalDefinition, openTarget));
			if (!matchesTarget)
			{
				continue;
			}

			if (TryGetMarshalerSurrogateTypeFromAttributes(type, [attribute], marshalerInterface) is ITypeSymbol extensionSurrogate)
			{
				return extensionSurrogate;
			}
		}

		return null;
	}

	/// <summary>
	/// Reads a marshaler surrogate from the supplied attributes.
	/// </summary>
	/// <param name="type">The marshaled data type.</param>
	/// <param name="attributes">The attributes to inspect.</param>
	/// <param name="marshalerInterface">The marshaler interface.</param>
	/// <returns>The surrogate type, or <see langword="null"/>.</returns>
	private static ITypeSymbol? TryGetMarshalerSurrogateTypeFromAttributes(ITypeSymbol type, IEnumerable<AttributeData> attributes, INamedTypeSymbol marshalerInterface)
	{
		foreach (AttributeData attribute in attributes)
		{
			foreach (KeyValuePair<string, TypedConstant> namedArgument in attribute.NamedArguments)
			{
				if (namedArgument.Key != "Marshaler" || namedArgument.Value.Value is not INamedTypeSymbol marshalerType)
				{
					continue;
				}

				INamedTypeSymbol closedMarshaler = CloseMarshalerType(marshalerType, type);

				foreach (INamedTypeSymbol iface in closedMarshaler.AllInterfaces)
				{
					if (SymbolEqualityComparer.Default.Equals(iface.OriginalDefinition, marshalerInterface) && iface.TypeArguments.Length == 2)
					{
						ITypeSymbol surrogate = iface.TypeArguments[1];
						if (surrogate is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, TypeArguments: [ITypeSymbol underlying] })
						{
							return underlying;
						}

						return surrogate;
					}
				}
			}
		}

		return null;
	}

	/// <summary>
	/// Adds types shaped through assembly-level <c>TypeShapeExtension</c> attributes.
	/// </summary>
	/// <param name="assembly">The assembly to inspect.</param>
	/// <param name="shapeRoots">The collection that receives extension target types.</param>
	private static void CollectTypeShapeExtensionRoots(IAssemblySymbol assembly, ICollection<ITypeSymbol> shapeRoots)
	{
		foreach (AttributeData attribute in assembly.GetAttributes())
		{
			if (attribute.AttributeClass?.Name != "TypeShapeExtensionAttribute" ||
				attribute.AttributeClass.ContainingNamespace?.ToDisplayString() != "PolyType" ||
				attribute.ConstructorArguments is not [{ Kind: TypedConstantKind.Type, Value: ITypeSymbol targetType }])
			{
				continue;
			}

			shapeRoots.Add(targetType);
		}
	}

	/// <summary>
	/// Enumerates assembly-level <c>TypeShapeExtension</c> attributes visible to <paramref name="compilation"/>.
	/// </summary>
	/// <param name="compilation">The current compilation.</param>
	/// <returns>The matching attributes.</returns>
	private static IEnumerable<AttributeData> EnumerateTypeShapeExtensionAttributes(Compilation compilation)
	{
		foreach (AttributeData attribute in compilation.Assembly.GetAttributes())
		{
			if (attribute.AttributeClass?.Name == "TypeShapeExtensionAttribute" &&
				attribute.AttributeClass.ContainingNamespace?.ToDisplayString() == "PolyType")
			{
				yield return attribute;
			}
		}

		foreach (IAssemblySymbol referencedAssembly in compilation.SourceModule.ReferencedAssemblySymbols)
		{
			foreach (AttributeData attribute in referencedAssembly.GetAttributes())
			{
				if (attribute.AttributeClass?.Name == "TypeShapeExtensionAttribute" &&
					attribute.AttributeClass.ContainingNamespace?.ToDisplayString() == "PolyType")
				{
					yield return attribute;
				}
			}
		}
	}

	private static INamedTypeSymbol CloseMarshalerType(INamedTypeSymbol marshalerType, ITypeSymbol targetType)
	{
		if (targetType is INamedTypeSymbol namedTarget && namedTarget.IsGenericType && !namedTarget.IsDefinition)
		{
			if (marshalerType.ContainingType is INamedTypeSymbol containingType &&
				SymbolEqualityComparer.Default.Equals(containingType.OriginalDefinition, namedTarget.OriginalDefinition))
			{
				foreach (INamedTypeSymbol nestedType in namedTarget.GetTypeMembers(marshalerType.Name))
				{
					return nestedType;
				}
			}

			if (marshalerType.IsGenericType && marshalerType.TypeArguments.Any(static argument => argument.TypeKind == TypeKind.TypeParameter))
			{
				try
				{
					return marshalerType.Construct(namedTarget.TypeArguments.ToArray());
				}
				catch (ArgumentException)
				{
				}
			}
		}

		return marshalerType;
	}

	private static bool IsSystemTupleType(ITypeSymbol type)
	{
		if (type is not INamedTypeSymbol { IsGenericType: true } namedType)
		{
			return false;
		}

		INamedTypeSymbol definition = namedType.OriginalDefinition;
		return definition.Name is "Tuple" or "ValueTuple" &&
			definition.ContainingNamespace is { Name: "System", ContainingNamespace.IsGlobalNamespace: true };
	}

	private static void CollectShapeRoots(
		INamedTypeSymbol typeSymbol,
		ICollection<ITypeSymbol> shapeRoots,
		ICollection<string> shapePatterns,
		ReferenceSymbols referenceSymbols)
	{
		foreach (AttributeData attribute in typeSymbol.GetAttributes())
		{
			if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, referenceSymbols.GenerateShapeForAttribute))
			{
				if (attribute.ConstructorArguments is [{ Kind: TypedConstantKind.Type, Value: ITypeSymbol shapedType }])
				{
					shapeRoots.Add(shapedType);
				}
				else if (attribute.ConstructorArguments is [{ Kind: TypedConstantKind.Primitive, Value: string pattern }])
				{
					shapePatterns.Add(pattern);
				}

				continue;
			}

			if (attribute.AttributeClass?.TypeArguments is [{ } typeArg] && SymbolEqualityComparer.Default.Equals(attribute.AttributeClass.ConstructUnboundGenericType(), referenceSymbols.GenerateShapeForGenericAttribute))
			{
				shapeRoots.Add(typeArg);
				continue;
			}

			if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, referenceSymbols.GenerateShapeAttribute))
			{
				shapeRoots.Add(typeSymbol);
			}
		}
	}

	/// <summary>
	/// Enumerates types that a <c>GenerateShapeFor</c> pattern can match, including accessible referenced assemblies.
	/// </summary>
	/// <param name="compilation">The current compilation.</param>
	/// <returns>The candidate types.</returns>
	private static IEnumerable<INamedTypeSymbol> GetPatternCandidateTypes(Compilation compilation)
	{
		foreach (INamedTypeSymbol declaredType in GetDeclaredTypes(compilation.Assembly.GlobalNamespace))
		{
			yield return declaredType;
		}

		foreach (IAssemblySymbol referencedAssembly in compilation.SourceModule.ReferencedAssemblySymbols)
		{
			if (!ShouldScanReferencedAssembly(referencedAssembly))
			{
				continue;
			}

			foreach (INamedTypeSymbol declaredType in GetDeclaredTypes(referencedAssembly.GlobalNamespace))
			{
				if (compilation.IsSymbolAccessibleWithin(declaredType, compilation.Assembly))
				{
					yield return declaredType;
				}
			}
		}
	}

	/// <summary>
	/// Gets a <c>typeof</c> expression for a nested generated type that is valid on generic hosts.
	/// </summary>
	/// <param name="type">The host type.</param>
	/// <param name="nestedTypeName">The nested generated type name.</param>
	/// <returns>The <c>typeof</c> expression text.</returns>
	/// <remarks>
	/// Attribute arguments cannot use type parameters, so generic hosts must name the unbound nested type.
	/// </remarks>
	private static string GetNestedGeneratedTypeOfExpression(INamedTypeSymbol type, string nestedTypeName)
	{
		for (INamedTypeSymbol? current = type; current is not null; current = current.ContainingType)
		{
			if (current.IsGenericType)
			{
				return $"typeof({GetUnboundNestedTypeName(type, nestedTypeName)})";
			}
		}

		return $"typeof({nestedTypeName})";
	}

	/// <summary>
	/// Builds an unbound nested type name such as <c>global::Sample.Box&lt;&gt;.__MessagePackFactory</c>.
	/// </summary>
	/// <param name="type">The host type.</param>
	/// <param name="nestedTypeName">The nested generated type name.</param>
	/// <returns>The fully qualified unbound nested type name.</returns>
	private static string GetUnboundNestedTypeName(INamedTypeSymbol type, string nestedTypeName)
	{
		Stack<string> names = new();
		for (INamedTypeSymbol? current = type; current is not null; current = current.ContainingType)
		{
			string name = EscapeIdentifierCore(current.Name);
			if (current.TypeParameters.Length > 0)
			{
				name += "<" + new string(',', current.TypeParameters.Length - 1) + ">";
			}

			names.Push(name);
		}

		string qualified = string.Join(".", names);
		if (type.ContainingNamespace is { IsGlobalNamespace: false } containingNamespace)
		{
			qualified = containingNamespace.ToDisplayString() + "." + qualified;
		}

		return "global::" + qualified + "." + nestedTypeName;
	}

	private static IEnumerable<INamedTypeSymbol> GetDeclaredTypes(INamespaceOrTypeSymbol container)
	{
		foreach (INamedTypeSymbol type in container.GetTypeMembers())
		{
			yield return type;

			foreach (INamedTypeSymbol nestedType in GetDeclaredTypes(type))
			{
				yield return nestedType;
			}
		}

		if (container is INamespaceSymbol namespaceSymbol)
		{
			foreach (INamespaceSymbol childNamespace in namespaceSymbol.GetNamespaceMembers())
			{
				foreach (INamedTypeSymbol type in GetDeclaredTypes(childNamespace))
				{
					yield return type;
				}
			}
		}
	}

	private static bool IsMatch(string value, string pattern)
	{
		int valueIndex = 0;
		int patternIndex = 0;
		int wildcardIndex = -1;
		int wildcardValueIndex = -1;

		while (valueIndex < value.Length)
		{
			if (patternIndex < pattern.Length && pattern[patternIndex] == '*')
			{
				wildcardIndex = patternIndex++;
				wildcardValueIndex = valueIndex;
			}
			else if (patternIndex < pattern.Length && (pattern[patternIndex] == '?' || pattern[patternIndex] == value[valueIndex]))
			{
				valueIndex++;
				patternIndex++;
			}
			else if (wildcardIndex >= 0)
			{
				patternIndex = wildcardIndex + 1;
				valueIndex = ++wildcardValueIndex;
			}
			else
			{
				return false;
			}
		}

		while (patternIndex < pattern.Length && pattern[patternIndex] == '*')
		{
			patternIndex++;
		}

		return patternIndex == pattern.Length;
	}

	/// <summary>
	/// Emits the converter construction call for a generated factory.
	/// </summary>
	/// <param name="source">The generated source builder.</param>
	/// <param name="indent">The indent to use.</param>
	/// <param name="typeName">The fully qualified data type name.</param>
	/// <param name="encodings">The encodings this factory builds.</param>
	/// <param name="qualified">Whether to emit fully qualified type names.</param>
	/// <param name="unionDiscriminator">Whether the type declares <c>UnionDiscriminatorAttribute</c> and needs a discriminator converter.</param>
	/// <param name="keyedDiscriminator">Whether a keyed union discriminator requires the array builder.</param>
	private static void AppendFactoryCreateReturn(StringBuilder source, string indent, string typeName, FactoryEncodings encodings, bool qualified, bool unionDiscriminator, bool keyedDiscriminator = false)
	{
		string contextType = qualified ? "global::Nerdbank.MessagePack.IGeneratedObjectConverterContext" : "IGeneratedObjectConverterContext";
		string shapeType = qualified ? $"global::PolyType.Abstractions.IObjectTypeShape<{typeName}>" : $"IObjectTypeShape<{typeName}>";
		string discriminatorType = qualified ? "global::Nerdbank.MessagePack.GeneratedUnionDiscriminatorConverters" : "GeneratedUnionDiscriminatorConverters";
		if (unionDiscriminator)
		{
			if (keyedDiscriminator)
			{
				// A keyed discriminator cannot use the map layout. The array builder is used even when the runtime asks for a map,
				// unless the type explicitly requested map-only encoding, in which case the map builder throws.
				string keyedBuilder = encodings == FactoryEncodings.Map ? "BuildMap" : "BuildArray";
				source.AppendLine($"{indent}return {discriminatorType}.{keyedBuilder}<{typeName}>(visitor, ({shapeType})objectShape);");
				return;
			}

			if (encodings == FactoryEncodings.Both)
			{
				source.AppendLine($"{indent}{contextType} context = ({contextType})visitor;");
				source.AppendLine($"{indent}{shapeType} shape = ({shapeType})objectShape;");
				source.AppendLine($"{indent}return context.UseArrayEncoding(shape) ? {discriminatorType}.BuildArray(visitor, shape) : {discriminatorType}.BuildMap(visitor, shape);");
				return;
			}

			string discriminatorBuilder = encodings == FactoryEncodings.Array ? "BuildArray" : "BuildMap";
			source.AppendLine($"{indent}return {discriminatorType}.{discriminatorBuilder}<{typeName}>(visitor, ({shapeType})objectShape);");
			return;
		}

		string mapBuilder = "BuildMapObjectConverter";
		string arrayBuilder = "BuildArrayObjectConverter";
		if (encodings == FactoryEncodings.Both)
		{
			source.AppendLine($"{indent}{contextType} context = ({contextType})visitor;");
			source.AppendLine($"{indent}{shapeType} shape = ({shapeType})objectShape;");
			source.AppendLine($"{indent}return context.UseArrayEncoding(shape) ? context.{arrayBuilder}(shape) : context.{mapBuilder}(shape);");
			return;
		}

		string builder = encodings == FactoryEncodings.Array ? arrayBuilder : mapBuilder;
		source.AppendLine($"{indent}return (({contextType})visitor).{builder}<{typeName}>(({shapeType})objectShape);");
	}

	/// <summary>
	/// Returns whether <paramref name="type"/> or one of its members declares a union discriminator.
	/// </summary>
	/// <param name="type">The data type.</param>
	/// <param name="compilation">The compilation that references the attribute.</param>
	/// <returns><see langword="true"/> when the generated factory must build a discriminator converter.</returns>
	/// <remarks>
	/// Inherited properties are included because the object shape serializes them.
	/// A type-level attribute is not inherited, matching <see cref="System.AttributeUsageAttribute.Inherited"/>.
	/// </remarks>
	private static bool HasUnionDiscriminator(INamedTypeSymbol type, Compilation compilation)
	{
		INamedTypeSymbol? attribute = compilation.GetTypeByMetadataName("Nerdbank.MessagePack.UnionDiscriminatorAttribute");
		if (attribute is null)
		{
			return false;
		}

		if (HasAttribute(type, attribute))
		{
			return true;
		}

		for (INamedTypeSymbol? current = type; current is not null; current = current.BaseType)
		{
			foreach (ISymbol member in current.GetMembers())
			{
				if (member is IPropertySymbol or IFieldSymbol && HasAttribute(member, attribute))
				{
					return true;
				}
			}
		}

		return false;

		static bool HasAttribute(ISymbol symbol, INamedTypeSymbol attribute)
		{
			foreach (AttributeData data in symbol.GetAttributes())
			{
				if (SymbolEqualityComparer.Default.Equals(data.AttributeClass, attribute))
				{
					return true;
				}
			}

			return false;
		}
	}

	/// <summary>
	/// Resolves the encodings to generate for <paramref name="type"/>.
	/// </summary>
	/// <param name="type">The data type.</param>
	/// <param name="model">The generated model for <paramref name="type"/>.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <param name="assemblyEncodings">The assembly-level encoding request, or <see cref="FactoryEncodings.Default"/>.</param>
	/// <param name="witnessEncodings">Witness-level encoding requests keyed by shaped type.</param>
	/// <param name="explicitWitnessTypes">Types whose witnesses declared an explicit encoding attribute.</param>
	/// <param name="modelsByType">Generated models keyed by type symbol.</param>
	/// <returns>The map, array, or both encodings to emit.</returns>
	private static FactoryEncodings ResolveFactoryEncodings(
		INamedTypeSymbol type,
		TypeDataModel model,
		ReferenceSymbols referenceSymbols,
		FactoryEncodings assemblyEncodings,
		IReadOnlyDictionary<INamedTypeSymbol, FactoryEncodings> witnessEncodings,
		HashSet<INamedTypeSymbol> explicitWitnessTypes,
		IReadOnlyDictionary<ITypeSymbol, TypeDataModel> modelsByType)
	{
		if (model is TupleDataModel || IsSystemTupleType(type))
		{
			return FactoryEncodings.Array;
		}

		if (!HasSerializableObjectMembers(model, referenceSymbols, modelsByType))
		{
			return FactoryEncodings.Map;
		}

		if (TryReadRequestedEncodings(type, out FactoryEncodings typeEncodings))
		{
			return typeEncodings == FactoryEncodings.Default
				? GetNaturalEncodings(type, model, referenceSymbols, modelsByType)
				: typeEncodings;
		}

		if (witnessEncodings.TryGetValue(type, out FactoryEncodings witnessRequested) &&
			(assemblyEncodings == FactoryEncodings.Default || explicitWitnessTypes.Contains(type)))
		{
			return witnessRequested;
		}

		if (assemblyEncodings != FactoryEncodings.Default)
		{
			return assemblyEncodings;
		}

		return GetNaturalEncodings(type, model, referenceSymbols, modelsByType);
	}

	/// <summary>
	/// Returns whether <paramref name="model"/> has members that participate in object serialization.
	/// </summary>
	/// <param name="model">The generated model.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <param name="modelsByType">Generated models keyed by type symbol.</param>
	/// <returns><see langword="true"/> when the type has at least one serializable member.</returns>
	private static bool HasSerializableObjectMembers(TypeDataModel model, ReferenceSymbols referenceSymbols, IReadOnlyDictionary<ITypeSymbol, TypeDataModel> modelsByType)
	{
		if (model is TupleDataModel or CSharpUnionDataModel)
		{
			return true;
		}

		if (model is not ObjectDataModel objectModel)
		{
			return false;
		}

		if (HasUnionDiscriminatorAttribute(objectModel.Type, referenceSymbols))
		{
			return true;
		}

		foreach (PropertyDataModel property in objectModel.Properties)
		{
			if (IsSerializableObjectMember(property, objectModel, modelsByType, referenceSymbols) ||
				HasUnionDiscriminatorAttribute(property.PropertySymbol, referenceSymbols) ||
				(property.BaseSymbol is not null && HasUnionDiscriminatorAttribute(property.BaseSymbol, referenceSymbols)))
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Returns whether <paramref name="type"/> declares a keyed union discriminator that requires array encoding.
	/// </summary>
	/// <param name="type">The data type.</param>
	/// <param name="compilation">The compilation that references the attributes.</param>
	/// <returns><see langword="true"/> when a generated factory must report that array encoding is required.</returns>
	private static bool UnionDiscriminatorRequiresArrayEncoding(INamedTypeSymbol type, Compilation compilation)
	{
		INamedTypeSymbol? discriminatorAttribute = compilation.GetTypeByMetadataName("Nerdbank.MessagePack.UnionDiscriminatorAttribute");
		INamedTypeSymbol? keyAttribute = compilation.GetTypeByMetadataName("Nerdbank.MessagePack.KeyAttribute");
		if (discriminatorAttribute is null || keyAttribute is null)
		{
			return false;
		}

		for (INamedTypeSymbol? current = type; current is not null; current = current.BaseType)
		{
			foreach (ISymbol member in current.GetMembers())
			{
				if (member is not (IPropertySymbol or IFieldSymbol))
				{
					continue;
				}

				bool discriminator = false;
				bool keyed = false;
				foreach (AttributeData attribute in member.GetAttributes())
				{
					if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, discriminatorAttribute))
					{
						discriminator = true;
					}
					else if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, keyAttribute))
					{
						keyed = true;
					}
				}

				if (discriminator && keyed)
				{
					return true;
				}
			}
		}

		return false;
	}

	/// <summary>
	/// Returns whether <paramref name="symbol"/> declares <c>UnionDiscriminatorAttribute</c>.
	/// </summary>
	/// <param name="symbol">The type or member to inspect.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <returns><see langword="true"/> when the symbol declares a union discriminator.</returns>
	/// <remarks>
	/// A discriminator member is written even when it is a get-only scalar, so it participates in encoding selection.
	/// </remarks>
	private static bool HasUnionDiscriminatorAttribute(ISymbol symbol, ReferenceSymbols referenceSymbols)
	{
		foreach (AttributeData attribute in symbol.GetAttributes())
		{
			if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, referenceSymbols.UnionDiscriminatorAttribute))
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Returns whether <paramref name="property"/> participates in object serialization.
	/// </summary>
	/// <param name="property">The property to inspect.</param>
	/// <param name="model">The declaring object model.</param>
	/// <param name="modelsByType">Generated models keyed by type symbol.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <returns><see langword="true"/> when the member would be serialized or deserialized.</returns>
	private static bool IsSerializableObjectMember(
		PropertyDataModel property,
		ObjectDataModel model,
		IReadOnlyDictionary<ITypeSymbol, TypeDataModel> modelsByType,
		ReferenceSymbols referenceSymbols)
	{
		if (SymbolEqualityComparer.Default.Equals(property.PropertyType, referenceSymbols.UnusedDataPacket))
		{
			return false;
		}

		if (property.IncludeSetter || ConstructorInitializes(model, property))
		{
			return true;
		}

		return property.IncludeGetter && SupportsInPlaceCollectionDeserialization(property, modelsByType, referenceSymbols);
	}

	/// <summary>
	/// Returns whether a getter-only collection can be deserialized into an existing instance.
	/// </summary>
	/// <param name="property">The collection property.</param>
	/// <param name="modelsByType">Generated models keyed by type symbol.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <returns><see langword="true"/> when the collection supports in-place deserialization.</returns>
	private static bool SupportsInPlaceCollectionDeserialization(PropertyDataModel property, IReadOnlyDictionary<ITypeSymbol, TypeDataModel> modelsByType, ReferenceSymbols referenceSymbols)
	{
		if (HasCustomConverter(property.PropertySymbol, referenceSymbols) || HasCustomConverter(property.PropertyType, referenceSymbols))
		{
			return CustomConverterSupportsInPlaceDeserialization(property, referenceSymbols);
		}

		if (!modelsByType.TryGetValue(property.PropertyType, out TypeDataModel? propertyModel))
		{
			return false;
		}

		return propertyModel switch
		{
			EnumerableDataModel enumerable => enumerable.AppendMethod is not null && enumerable.InsertionMode != EnumerableInsertionMode.None,
			DictionaryDataModel dictionary => dictionary.AvailableInsertionModes != DictionaryInsertionMode.None,
			_ => false,
		};
	}

	/// <summary>
	/// Returns whether a getter-only collection is included only because the default converter supports in-place deserialization.
	/// </summary>
	/// <param name="property">The property to inspect.</param>
	/// <param name="model">The declaring object model.</param>
	/// <param name="modelsByType">Generated models keyed by type symbol.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <returns><see langword="true"/> when a runtime converter registration can exclude the member.</returns>
	private static bool IsRuntimeDependentCollectionMember(
		PropertyDataModel property,
		ObjectDataModel model,
		IReadOnlyDictionary<ITypeSymbol, TypeDataModel> modelsByType,
		ReferenceSymbols referenceSymbols)
	{
		if (property.IncludeSetter || ConstructorInitializes(model, property) || !property.IncludeGetter)
		{
			return false;
		}

		if (HasCustomConverter(property.PropertySymbol, referenceSymbols) || HasCustomConverter(property.PropertyType, referenceSymbols))
		{
			return false;
		}

		return SupportsInPlaceCollectionDeserialization(property, modelsByType, referenceSymbols);
	}

	/// <summary>
	/// Returns whether a constructor parameter initializes <paramref name="property"/>.
	/// </summary>
	/// <param name="model">The declaring object model.</param>
	/// <param name="property">The property to inspect.</param>
	/// <returns><see langword="true"/> when a constructor argument maps to the property.</returns>
	private static bool ConstructorInitializes(ObjectDataModel model, PropertyDataModel property)
	{
		foreach (ConstructorDataModel constructor in model.Constructors)
		{
			foreach (ParameterDataModel parameter in constructor.Parameters)
			{
				if (ParameterMatchesProperty(constructor, parameter, property, model))
				{
					return true;
				}
			}
		}

		return false;
	}

	/// <summary>
	/// Gets the type's natural map or array encoding.
	/// </summary>
	/// <param name="type">The data type.</param>
	/// <param name="model">The generated model for <paramref name="type"/>.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <param name="modelsByType">Generated models keyed by type symbol.</param>
	/// <returns>The natural encoding.</returns>
	private static FactoryEncodings GetNaturalEncodings(INamedTypeSymbol type, TypeDataModel model, ReferenceSymbols referenceSymbols, IReadOnlyDictionary<ITypeSymbol, TypeDataModel> modelsByType)
	{
		return model is TupleDataModel || IsSystemTupleType(type)
			? FactoryEncodings.Array
			: GetObjectNaturalEncodings(model, referenceSymbols, modelsByType);
	}

	/// <summary>
	/// Returns whether an explicit map, array, or both encoding was requested for a shared factory.
	/// </summary>
	/// <param name="factoryHost">The type that hosts the nested factory.</param>
	/// <param name="closedTypes">The closed instantiations that share the factory.</param>
	/// <param name="assemblyEncodings">The assembly-level encoding request, or <see cref="FactoryEncodings.Default"/>.</param>
	/// <param name="explicitWitnessTypes">Types whose witnesses declared an explicit encoding attribute.</param>
	/// <returns><see langword="true"/> when an explicit encoding request should be preserved.</returns>
	private static bool HasExplicitEncodingRequest(
		INamedTypeSymbol factoryHost,
		IReadOnlyList<INamedTypeSymbol> closedTypes,
		FactoryEncodings assemblyEncodings,
		HashSet<INamedTypeSymbol> explicitWitnessTypes)
	{
		if (assemblyEncodings != FactoryEncodings.Default)
		{
			return true;
		}

		if (TryReadRequestedEncodings(factoryHost, out FactoryEncodings hostEncodings) && hostEncodings != FactoryEncodings.Default)
		{
			return true;
		}

		if (explicitWitnessTypes.Contains(factoryHost))
		{
			return true;
		}

		foreach (INamedTypeSymbol closedType in closedTypes)
		{
			if ((TryReadRequestedEncodings(closedType, out FactoryEncodings closedEncodings) && closedEncodings != FactoryEncodings.Default) ||
				explicitWitnessTypes.Contains(closedType))
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Returns whether a keyed getter-only member of an open generic host is included only for some type arguments.
	/// </summary>
	/// <param name="factoryHost">The open generic type that hosts the shared factory.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <returns><see langword="true"/> when member inclusion, and therefore the natural encoding, depends on the type arguments.</returns>
	/// <remarks>
	/// A getter-only member whose type is a type parameter is excluded for non-collection arguments such as <see cref="int"/>
	/// and included for collection arguments such as <see cref="List{T}"/>. A factory compiled from only one of those
	/// instantiations would otherwise reject the other encoding at run time.
	/// </remarks>
	private static bool OpenHostMemberInclusionDependsOnTypeArguments(INamedTypeSymbol factoryHost, ReferenceSymbols referenceSymbols)
	{
		for (INamedTypeSymbol? current = factoryHost; current is not null && current.SpecialType != SpecialType.System_Object; current = current.BaseType)
		{
			foreach (ISymbol member in current.GetMembers())
			{
				if (member is not IPropertySymbol property ||
					property.IsStatic ||
					property.GetMethod is null ||
					property.SetMethod is not null ||
					property.Type.TypeKind != TypeKind.TypeParameter)
				{
					continue;
				}

				if (!HasKeyAttribute(property, referenceSymbols) &&
					(property.OverriddenProperty is null || !HasKeyAttribute(property.OverriddenProperty, referenceSymbols)))
				{
					continue;
				}

				if (ConstructorInitializesOpenProperty(factoryHost, property))
				{
					continue;
				}

				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Returns whether a constructor of <paramref name="factoryHost"/> initializes <paramref name="property"/>.
	/// </summary>
	/// <param name="factoryHost">The type that declares the constructors.</param>
	/// <param name="property">The getter-only property to match.</param>
	/// <returns><see langword="true"/> when a constructor parameter maps to the property.</returns>
	private static bool ConstructorInitializesOpenProperty(INamedTypeSymbol factoryHost, IPropertySymbol property)
	{
		string propertyName = ConstructorParameterMapper.GetMemberShapeName(property);
		foreach (IMethodSymbol constructor in factoryHost.InstanceConstructors)
		{
			if (constructor.DeclaredAccessibility != Accessibility.Public || constructor.Parameters.Length == 0)
			{
				continue;
			}

			foreach (IParameterSymbol parameter in constructor.Parameters)
			{
				string parameterName = ConstructorParameterMapper.GetShapeName(parameter);
				if (string.Equals(parameterName, propertyName, StringComparison.OrdinalIgnoreCase) ||
					string.Equals(parameter.Name, property.Name, StringComparison.OrdinalIgnoreCase) ||
					string.Equals(parameter.Name, propertyName, StringComparison.OrdinalIgnoreCase))
				{
					return true;
				}
			}
		}

		return false;
	}

	/// <summary>
	/// Unions the encodings compiled for every closed instantiation of a shared generic factory.
	/// </summary>
	/// <param name="closedTypes">The closed instantiations that share the factory.</param>
	/// <param name="types">The generated object converter types.</param>
	/// <returns>The combined encodings, or <see cref="FactoryEncodings.Default"/> when none were recorded.</returns>
	private static FactoryEncodings UnionClosedTypeEncodings(
		IReadOnlyList<INamedTypeSymbol> closedTypes,
		List<(string TypeName, string SwitchKey, FactoryEncodings Encodings, INamedTypeSymbol? Type)> types)
	{
		FactoryEncodings encodings = FactoryEncodings.Default;
		foreach (INamedTypeSymbol closedType in closedTypes)
		{
			foreach ((string TypeName, string SwitchKey, FactoryEncodings Encodings, INamedTypeSymbol? Type) type in types)
			{
				if (SymbolEqualityComparer.Default.Equals(type.Type, closedType))
				{
					encodings |= type.Encodings;
					break;
				}
			}
		}

		return encodings;
	}

	/// <summary>
	/// Collects witness-level encoding requests for shaped types.
	/// </summary>
	/// <param name="compilation">The current compilation.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <param name="modelsByType">Generated models keyed by type symbol.</param>
	/// <param name="marshalerInterface">The marshaler interface used to discover surrogate types.</param>
	/// <param name="explicitWitnessTypes">Receives types whose witnesses declared an explicit encoding attribute.</param>
	/// <returns>The requested encodings keyed by shaped type.</returns>
	private static Dictionary<INamedTypeSymbol, FactoryEncodings> CollectWitnessEncodings(
		Compilation compilation,
		ReferenceSymbols referenceSymbols,
		IReadOnlyDictionary<ITypeSymbol, TypeDataModel> modelsByType,
		INamedTypeSymbol? marshalerInterface,
		HashSet<INamedTypeSymbol> explicitWitnessTypes)
	{
		Dictionary<INamedTypeSymbol, FactoryEncodings> encodings = new(SymbolEqualityComparer.Default);
		foreach (INamedTypeSymbol witness in CollectWitnessTypes(compilation, referenceSymbols))
		{
			bool witnessHasEncoding = TryReadRequestedEncodings(witness, out FactoryEncodings witnessEncodings);
			if (!witnessHasEncoding)
			{
				witnessEncodings = FactoryEncodings.Default;
			}

			foreach (AttributeData attribute in witness.GetAttributes())
			{
				if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, referenceSymbols.GenerateShapeAttribute))
				{
					continue;
				}

				if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, referenceSymbols.GenerateShapeForAttribute) &&
					attribute.ConstructorArguments is [{ Kind: TypedConstantKind.Primitive, Value: string pattern }] &&
					pattern.Length > 0)
				{
					foreach (INamedTypeSymbol declaredType in GetPatternCandidateTypes(compilation))
					{
						if (declaredType is not { IsGenericType: true, IsDefinition: true } &&
							IsMatch(declaredType.ToDisplayString(QualifiedNameOnlyFormat), pattern))
						{
							RecordWitnessEncodingsForShape(encodings, declaredType, witnessEncodings, witnessHasEncoding, modelsByType, referenceSymbols, marshalerInterface, compilation, explicitWitnessTypes);
						}
					}

					continue;
				}

				ITypeSymbol? shapedType = GetShapedType(attribute, witness, referenceSymbols);
				if (shapedType is null || shapedType.ContainsGenericParameters())
				{
					continue;
				}

				RecordWitnessEncodingsForShape(encodings, shapedType, witnessEncodings, witnessHasEncoding, modelsByType, referenceSymbols, marshalerInterface, compilation, explicitWitnessTypes);
			}
		}

		return encodings;
	}

	/// <summary>
	/// Applies a witness encoding request to every reachable object type of a shaped root.
	/// </summary>
	/// <param name="encodings">The encoding map to update.</param>
	/// <param name="shapedType">The witness shape root, which may be an array or other wrapper.</param>
	/// <param name="requested">The witness encoding request, including <see cref="FactoryEncodings.Default"/>.</param>
	/// <param name="witnessHasEncoding">Whether the witness declared an explicit encoding attribute.</param>
	/// <param name="modelsByType">Generated models keyed by type symbol.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <param name="marshalerInterface">The marshaler interface used to discover surrogate types.</param>
	/// <param name="compilation">The current compilation.</param>
	/// <param name="explicitWitnessTypes">Receives types whose witnesses declared an explicit encoding attribute.</param>
	private static void RecordWitnessEncodingsForShape(
		Dictionary<INamedTypeSymbol, FactoryEncodings> encodings,
		ITypeSymbol shapedType,
		FactoryEncodings requested,
		bool witnessHasEncoding,
		IReadOnlyDictionary<ITypeSymbol, TypeDataModel> modelsByType,
		ReferenceSymbols referenceSymbols,
		INamedTypeSymbol? marshalerInterface,
		Compilation compilation,
		HashSet<INamedTypeSymbol> explicitWitnessTypes)
	{
		HashSet<string> names = new(StringComparer.Ordinal);
		CollectTypeAndMembers(shapedType, modelsByType, names, marshalerInterface, compilation, walkObjectMembers: true);
		foreach (KeyValuePair<ITypeSymbol, TypeDataModel> pair in modelsByType)
		{
			if (pair.Key is not INamedTypeSymbol namedType || namedType.ContainsGenericParameters())
			{
				continue;
			}

			if (!IsObjectConverterModel(pair.Value, compilation))
			{
				continue;
			}

			string typeName = namedType.GetFullyQualifiedName();
			if (!names.Contains(typeName) && !(namedType.SpecialType == SpecialType.System_Object && names.Contains("object")))
			{
				continue;
			}

			FactoryEncodings effective = requested == FactoryEncodings.Default
				? ResolveNaturalOrForcedEncodings(namedType, pair.Value, referenceSymbols, modelsByType)
				: requested;
			RecordWitnessEncoding(encodings, namedType, effective);
			if (witnessHasEncoding)
			{
				explicitWitnessTypes.Add(namedType);
			}
		}
	}

	/// <summary>
	/// Resolves the encoding a type uses when no map or array opt-in applies.
	/// </summary>
	/// <param name="type">The data type.</param>
	/// <param name="model">The generated model for <paramref name="type"/>.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <param name="modelsByType">Generated models keyed by type symbol.</param>
	/// <returns>The forced or natural encoding.</returns>
	private static FactoryEncodings ResolveNaturalOrForcedEncodings(INamedTypeSymbol type, TypeDataModel model, ReferenceSymbols referenceSymbols, IReadOnlyDictionary<ITypeSymbol, TypeDataModel> modelsByType)
	{
		if (model is TupleDataModel || IsSystemTupleType(type))
		{
			return FactoryEncodings.Array;
		}

		if (!HasSerializableObjectMembers(model, referenceSymbols, modelsByType))
		{
			return FactoryEncodings.Map;
		}

		return GetNaturalEncodings(type, model, referenceSymbols, modelsByType);
	}

	/// <summary>
	/// Records a witness encoding request, combining it with any earlier request for the same type.
	/// </summary>
	/// <param name="encodings">The encoding map to update.</param>
	/// <param name="namedType">The shaped type.</param>
	/// <param name="requested">The witness encoding request.</param>
	private static void RecordWitnessEncoding(Dictionary<INamedTypeSymbol, FactoryEncodings> encodings, INamedTypeSymbol namedType, FactoryEncodings requested)
	{
		if (encodings.TryGetValue(namedType, out FactoryEncodings existing))
		{
			encodings[namedType] = existing | requested;
		}
		else
		{
			encodings[namedType] = requested;
		}
	}

	/// <summary>
	/// Gets the type shaped by a generate-shape attribute.
	/// </summary>
	/// <param name="attribute">The attribute to inspect.</param>
	/// <param name="witness">The type that declares the attribute.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <returns>The shaped type, or <see langword="null"/>.</returns>
	private static ITypeSymbol? GetShapedType(AttributeData attribute, INamedTypeSymbol witness, ReferenceSymbols referenceSymbols)
	{
		if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, referenceSymbols.GenerateShapeAttribute))
		{
			return witness;
		}

		if (SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, referenceSymbols.GenerateShapeForAttribute) &&
			attribute.ConstructorArguments is [{ Kind: TypedConstantKind.Type, Value: ITypeSymbol constructorType }])
		{
			return constructorType;
		}

		if (attribute.AttributeClass?.TypeArguments is [{ } typeArg] &&
			SymbolEqualityComparer.Default.Equals(attribute.AttributeClass.ConstructUnboundGenericType(), referenceSymbols.GenerateShapeForGenericAttribute))
		{
			return typeArg;
		}

		return null;
	}

	/// <summary>
	/// Reads a non-default <c>MessagePackObjectEncoding</c> request from <paramref name="symbol"/>.
	/// </summary>
	/// <param name="symbol">The assembly or type to inspect.</param>
	/// <returns>The requested encodings, or <see cref="FactoryEncodings.Default"/>.</returns>
	private static FactoryEncodings ReadRequestedEncodings(ISymbol symbol)
		=> TryReadRequestedEncodings(symbol, out FactoryEncodings encodings) ? encodings : FactoryEncodings.Default;

	/// <summary>
	/// Reads a <c>MessagePackObjectEncoding</c> request from <paramref name="symbol"/>, including an explicit <see cref="FactoryEncodings.Default"/>.
	/// </summary>
	/// <param name="symbol">The assembly or type to inspect.</param>
	/// <param name="encodings">Receives the requested encodings when the attribute is present.</param>
	/// <returns><see langword="true"/> when the attribute is present.</returns>
	private static bool TryReadRequestedEncodings(ISymbol symbol, out FactoryEncodings encodings)
	{
		foreach (AttributeData attribute in symbol.GetAttributes())
		{
			if (attribute.AttributeClass?.Name != "MessagePackObjectEncodingAttribute" ||
				attribute.AttributeClass.ContainingNamespace?.ToDisplayString() != "Nerdbank.MessagePack")
			{
				continue;
			}

			if (attribute.ConstructorArguments is [{ Value: int value }])
			{
				encodings = (FactoryEncodings)value;
				return true;
			}
		}

		encodings = FactoryEncodings.Default;
		return false;
	}

	/// <summary>
	/// Gets an assembly-specific generated factory type name.
	/// </summary>
	/// <param name="generatedSuffix">The sanitized assembly name.</param>
	/// <param name="index">The factory index.</param>
	/// <returns>The generated factory type name.</returns>
	private static string GetFactoryTypeName(string generatedSuffix, int index)
		=> "Factory_" + generatedSuffix + "_" + index;

	/// <summary>
	/// Gets a collision-resistant generated hint name for <paramref name="type"/>.
	/// </summary>
	/// <param name="prefix">The hint-name prefix.</param>
	/// <param name="type">The type that owns the generated file.</param>
	/// <returns>The hint name.</returns>
	private static string GetGeneratedHintName(string prefix, INamedTypeSymbol type)
	{
		string display = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
		return prefix + SanitizeIdentifier(display) + "_" + GetStableHash(display) + ".g.cs";
	}

	/// <summary>
	/// Computes a stable hash for generated hint names.
	/// </summary>
	/// <param name="value">The value to hash.</param>
	/// <returns>The hexadecimal hash.</returns>
	private static string GetStableHash(string value)
	{
		unchecked
		{
			uint hash = 2166136261;
			foreach (char c in value)
			{
				hash ^= c;
				hash *= 16777619;
			}

			return hash.ToString("x8");
		}
	}

	private static string SanitizeIdentifier(string value)
	{
		StringBuilder builder = new(value.Length);
		foreach (char c in value)
		{
			builder.Append(char.IsLetterOrDigit(c) ? c : '_');
		}

		return builder.ToString();
	}

	/// <summary>
	/// Gets the PolyType assembly shape provider name for <paramref name="assemblyName"/>.
	/// </summary>
	/// <param name="assemblyName">The compilation assembly name.</param>
	/// <returns>The provider type name PolyType emits for that assembly.</returns>
	/// <remarks>
	/// PolyType collapses each run of non-word characters to a single underscore and falls back to
	/// <c>AnonAssembly</c> when the assembly name is missing or whitespace.
	/// </remarks>
	private static string GetPolyTypeShapeProviderName(string? assemblyName)
	{
		if (string.IsNullOrWhiteSpace(assemblyName))
		{
			return "TypeShapeProvider_AnonAssembly";
		}

		StringBuilder builder = new(assemblyName!.Length);
		bool pendingSeparator = false;
		foreach (char c in assemblyName)
		{
			if (char.IsLetterOrDigit(c) || c == '_')
			{
				if (pendingSeparator)
				{
					builder.Append('_');
				}

				builder.Append(c);
				pendingSeparator = false;
			}
			else
			{
				pendingSeparator = true;
			}
		}

		if (pendingSeparator)
		{
			builder.Append('_');
		}

		return "TypeShapeProvider_" + builder;
	}

	/// <summary>
	/// Returns whether a constructor parameter matches a property using PolyType and runtime name precedence.
	/// </summary>
	/// <param name="constructor">The constructor that declares <paramref name="parameter"/>.</param>
	/// <param name="parameter">The constructor parameter.</param>
	/// <param name="property">The candidate property.</param>
	/// <param name="model">The declaring object model.</param>
	/// <returns><see langword="true"/> when the parameter can initialize the property.</returns>
	private static bool ParameterMatchesProperty(ConstructorDataModel constructor, ParameterDataModel parameter, PropertyDataModel property, ObjectDataModel model)
	{
		List<(PropertyDataModel Property, string ShapeName)> properties = [];
		foreach (PropertyDataModel candidate in model.Properties)
		{
			properties.Add((candidate, candidate.LogicalName ?? candidate.Name));
		}

		PropertyDataModel matched = ConstructorParameterMapper.FindProperty(constructor.Constructor, parameter.Parameter, properties);
		return matched.PropertySymbol is not null && string.Equals(matched.Name, property.Name, StringComparison.Ordinal) && SymbolEqualityComparer.Default.Equals(matched.PropertyType, property.PropertyType);
	}

	/// <summary>
	/// Enumerates witness shape attributes declared in <paramref name="compilation"/>.
	/// </summary>
	/// <param name="compilation">The current compilation.</param>
	/// <returns>The generate-shape attributes that may carry marshalers.</returns>
	private static IEnumerable<AttributeData> EnumerateWitnessShapeAttributes(Compilation compilation)
	{
		foreach (INamedTypeSymbol declaredType in GetDeclaredTypes(compilation.Assembly.GlobalNamespace))
		{
			foreach (AttributeData attribute in declaredType.GetAttributes())
			{
				if (attribute.AttributeClass?.Name is "GenerateShapeForAttribute")
				{
					yield return attribute;
				}
			}
		}
	}

	/// <summary>
	/// Returns whether <paramref name="attribute"/> shapes <paramref name="type"/>.
	/// </summary>
	/// <param name="attribute">The witness or type shape attribute.</param>
	/// <param name="type">The candidate data type.</param>
	/// <returns><see langword="true"/> when the attribute applies to the type.</returns>
	private static bool WitnessAttributeShapesType(AttributeData attribute, ITypeSymbol type)
	{
		if (attribute.AttributeClass?.TypeArguments is [{ } typeArgument])
		{
			return SymbolEqualityComparer.Default.Equals(typeArgument, type) ||
				(type is INamedTypeSymbol namedType && SymbolEqualityComparer.Default.Equals(namedType.OriginalDefinition, typeArgument));
		}

		if (attribute.ConstructorArguments is [{ Kind: TypedConstantKind.Type, Value: ITypeSymbol targetType }])
		{
			return SymbolEqualityComparer.Default.Equals(targetType, type) ||
				(targetType is INamedTypeSymbol { IsGenericType: true, IsDefinition: true } openTarget &&
					type is INamedTypeSymbol namedType &&
					SymbolEqualityComparer.Default.Equals(namedType.OriginalDefinition, openTarget));
		}

		return false;
	}

	/// <summary>
	/// Returns whether <paramref name="model"/> needs a generated object converter factory.
	/// </summary>
	/// <param name="model">The generated type model.</param>
	/// <param name="compilation">The compilation that produced <paramref name="model"/>.</param>
	/// <returns><see langword="true"/> for objects, tuples, unions, and explicit <c>Kind = None</c> shapes.</returns>
	private static bool IsObjectConverterModel(TypeDataModel model, Compilation compilation) =>
		model is ObjectDataModel or TupleDataModel or CSharpUnionDataModel || IsExplicitNoneObjectShape(model, compilation);

	/// <summary>
	/// Returns whether <paramref name="model"/> is an empty object shape produced by <c>Kind = None</c>.
	/// </summary>
	/// <param name="model">The generated type model.</param>
	/// <param name="compilation">The compilation that produced <paramref name="model"/>.</param>
	/// <returns><see langword="true"/> when PolyType emitted an empty object shape for a user type.</returns>
	private static bool IsExplicitNoneObjectShape(TypeDataModel model, Compilation compilation)
	{
		if (model.GetType() != typeof(TypeDataModel) || model.Type is not INamedTypeSymbol namedType)
		{
			return false;
		}

		if (namedType.TypeKind is not (TypeKind.Class or TypeKind.Struct or TypeKind.Interface) ||
			namedType.SpecialType != SpecialType.None)
		{
			return false;
		}

		if (namedType is { Name: "UnusedDataPacket", ContainingNamespace: { } ns } && ns.ToDisplayString() == "Nerdbank.MessagePack")
		{
			return false;
		}

		KnownSymbols knownSymbols = new(compilation);
		if (knownSymbols.IsScalarType(namedType) ||
			knownSymbols.ExceptionType?.IsAssignableFrom(namedType) is true ||
			knownSymbols.TaskType?.IsAssignableFrom(namedType) is true ||
			knownSymbols.MemberInfoType?.IsAssignableFrom(namedType) is true)
		{
			return false;
		}

		return true;
	}

	/// <summary>
	/// Collects open generic hosts that need a nested factory even when no closed instantiation is a shape root.
	/// </summary>
	/// <param name="generatedModels">All generated models available to the compilation.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <param name="compilation">The current compilation.</param>
	/// <returns>The generic factory hosts declared in this compilation.</returns>
	private static List<INamedTypeSymbol> CollectGenericFactoryHosts(IReadOnlyDictionary<ITypeSymbol, TypeDataModel> generatedModels, ReferenceSymbols referenceSymbols, Compilation compilation)
	{
		HashSet<INamedTypeSymbol> hosts = new(SymbolEqualityComparer.Default);
		foreach (TypeDataModel model in generatedModels.Values)
		{
			if (!IsObjectConverterModel(model, compilation) ||
				HasCustomConverter(model.Type, referenceSymbols) ||
				model.Type is not INamedTypeSymbol namedType)
			{
				continue;
			}

			INamedTypeSymbol host = namedType.OriginalDefinition;
			if (host.IsGenericType && host.ContainingAssembly is not null &&
				SymbolEqualityComparer.Default.Equals(host.ContainingAssembly, compilation.Assembly) &&
				CanHostNestedFactory(host, compilation))
			{
				hosts.Add(host);
			}
		}

		List<INamedTypeSymbol> result = [.. hosts];
		result.Sort(static (left, right) => string.CompareOrdinal(left.ToDisplayString(), right.ToDisplayString()));
		return result;
	}

	/// <summary>
	/// Emits the nested factory for one host type.
	/// </summary>
	private static void EmitNestedFactory(
		SourceProductionContext context,
		INamedTypeSymbol factoryHost,
		IReadOnlyList<INamedTypeSymbol> closedTypes,
		List<(string TypeName, string SwitchKey, FactoryEncodings Encodings, INamedTypeSymbol? Type)> types,
		Dictionary<ITypeSymbol, TypeDataModel> modelsByType,
		IReadOnlyDictionary<ITypeSymbol, TypeDataModel> generatedModels,
		INamedTypeSymbol? marshalerInterface,
		Compilation compilation,
		ReferenceSymbols referenceSymbols,
		FactoryEncodings assemblyEncodings,
		IReadOnlyDictionary<INamedTypeSymbol, FactoryEncodings> witnessEncodings,
		HashSet<INamedTypeSymbol> explicitWitnessTypes,
		IReadOnlyDictionary<string, FactoryBinding> factoryBindings,
		IReadOnlyCollection<INamedTypeSymbol> pendingStubHosts)
	{
		string factoryTypeName = factoryHost.GetFullyQualifiedName();
		FactoryEncodings hostEncodings = UnionClosedTypeEncodings(closedTypes, types);
		if (hostEncodings == FactoryEncodings.Default && modelsByType.TryGetValue(factoryHost, out TypeDataModel? hostModel))
		{
			hostEncodings = ResolveFactoryEncodings(factoryHost, hostModel, referenceSymbols, assemblyEncodings, witnessEncodings, explicitWitnessTypes, modelsByType);
		}

		if (hostEncodings == FactoryEncodings.Default)
		{
			if (TryReadRequestedEncodings(factoryHost, out FactoryEncodings typeEncodings) && typeEncodings != FactoryEncodings.Default)
			{
				hostEncodings = typeEncodings;
			}
			else if (assemblyEncodings != FactoryEncodings.Default)
			{
				hostEncodings = assemblyEncodings;
			}
			else
			{
				hostEncodings = factoryHost.ContainsGenericParameters() ? FactoryEncodings.Both : FactoryEncodings.Map;
			}
		}

		if (factoryHost.ContainsGenericParameters() &&
			!HasExplicitEncodingRequest(factoryHost, closedTypes, assemblyEncodings, explicitWitnessTypes) &&
			OpenHostMemberInclusionDependsOnTypeArguments(factoryHost, referenceSymbols))
		{
			hostEncodings = FactoryEncodings.Both;
		}

		context.AddSource(
			GetGeneratedHintName("Nerdbank.MessagePack.NestedFactory.", factoryHost),
			SourceText.From(GenerateNestedFactory(factoryHost, factoryTypeName, hostEncodings, CollectDependencyTypeNames(factoryHost, closedTypes, modelsByType, generatedModels, marshalerInterface, compilation), factoryBindings, compilation, pendingStubHosts), Encoding.UTF8));
	}

	/// <summary>
	/// Appends an encoding-table lookup that does not evaluate <c>typeof</c> for unrelated entries.
	/// </summary>
	/// <param name="source">The generated source builder.</param>
	/// <param name="type">The closed data type, or <see langword="null"/> for <see cref="object"/>.</param>
	/// <param name="encodings">The compiled encodings.</param>
	private static void AppendEncodingLookup(StringBuilder source, INamedTypeSymbol? type, FactoryEncodings encodings)
	{
		source.Append("			if (");
		AppendTypeIdentityMatch(source, "dataType", type);
		source.AppendLine(")");
		source.AppendLine("			{");
		source.AppendLine($"				encodings = ObjectEncoding.{encodings};");
		source.AppendLine("				return true;");
		source.AppendLine("			}");
		source.AppendLine();
	}

	/// <summary>
	/// Appends a runtime type-identity comparison for <paramref name="type"/>.
	/// </summary>
	/// <param name="source">The generated source builder.</param>
	/// <param name="expression">The runtime <see cref="Type"/> expression.</param>
	/// <param name="type">The type to match, or <see langword="null"/> for <see cref="object"/>.</param>
	private static void AppendTypeIdentityMatch(StringBuilder source, string expression, ITypeSymbol? type)
	{
		if (type is null || type.SpecialType == SpecialType.System_Object)
		{
			source.Append(expression);
			source.Append(".FullName == \"System.Object\"");
			return;
		}

		if (type is IArrayTypeSymbol arrayType)
		{
			source.Append(expression);
			source.Append(".IsArray && ");
			source.Append(expression);
			source.Append(".GetArrayRank() == ");
			source.Append(arrayType.Rank);
			source.Append(" && ");
			AppendTypeIdentityMatch(source, expression + ".GetElementType()!", arrayType.ElementType);
			return;
		}

		if (type is INamedTypeSymbol namedType)
		{
			List<ITypeSymbol> genericArguments = [];
			CollectRuntimeGenericArguments(namedType, genericArguments);
			if (genericArguments.Count > 0 && !genericArguments.Exists(static argument => argument.TypeKind == TypeKind.TypeParameter))
			{
				source.Append(expression);
				source.Append(".IsGenericType && !");
				source.Append(expression);
				source.Append(".IsGenericTypeDefinition && ");
				AppendGenericDefinitionMatch(source, expression, namedType);
				source.Append(" && ");
				AppendAssemblyIdentityMatch(source, expression, namedType);
				for (int i = 0; i < genericArguments.Count; i++)
				{
					source.Append(" && ");
					AppendTypeIdentityMatch(source, expression + ".GenericTypeArguments[" + i + "]", genericArguments[i]);
				}

				return;
			}
		}

		source.Append(expression);
		source.Append(".FullName == \"");
		source.Append(GetRuntimeTypeName(type).Replace("\"", "\\\""));
		source.Append('"');
		if (type.ContainingAssembly is not null)
		{
			source.Append(" && ");
			AppendAssemblyIdentityMatch(source, expression, type);
		}
	}

	/// <summary>
	/// Collects generic arguments outermost-first, including arguments declared only on enclosing types.
	/// </summary>
	/// <param name="type">The type whose runtime generic arguments should be collected.</param>
	/// <param name="arguments">The list that receives the arguments.</param>
	private static void CollectRuntimeGenericArguments(INamedTypeSymbol type, List<ITypeSymbol> arguments)
	{
		if (type.ContainingType is not null)
		{
			CollectRuntimeGenericArguments(type.ContainingType, arguments);
		}

		arguments.AddRange(type.TypeArguments);
	}

	/// <summary>
	/// Appends a generic-definition identity comparison.
	/// </summary>
	/// <param name="source">The generated source builder.</param>
	/// <param name="expression">The runtime <see cref="Type"/> expression.</param>
	/// <param name="type">The closed generic type.</param>
	private static void AppendGenericDefinitionMatch(StringBuilder source, string expression, INamedTypeSymbol type)
	{
		if (IsFrameworkType(type))
		{
			source.Append(expression);
			source.Append(".GetGenericTypeDefinition() == typeof(");
			source.Append(GetUnboundFrameworkTypeName(type));
			source.Append(')');
			return;
		}

		source.Append(expression);
		source.Append(".GetGenericTypeDefinition().FullName == \"");
		source.Append(GetRuntimeDefinitionName(type));
		source.Append('"');
	}

	/// <summary>
	/// Appends an assembly identity comparison that uses the runtime assembly for framework types.
	/// </summary>
	/// <param name="source">The generated source builder.</param>
	/// <param name="expression">The runtime <see cref="Type"/> expression.</param>
	/// <param name="type">The type whose assembly should match.</param>
	private static void AppendAssemblyIdentityMatch(StringBuilder source, string expression, ITypeSymbol type)
	{
		if (IsFrameworkType(type))
		{
			source.Append(expression);
			source.Append(".Assembly == typeof(");
			source.Append(GetFrameworkTypeOfExpression(type));
			source.Append(").Assembly");
			return;
		}

		source.Append(expression);
		source.Append(".Assembly.GetName().Name == \"");
		source.Append(type.ContainingAssembly!.Identity.Name);
		source.Append('"');
	}

	/// <summary>
	/// Returns whether <paramref name="type"/> is defined by the runtime or a framework reference assembly.
	/// </summary>
	/// <param name="type">The type to inspect.</param>
	/// <returns><see langword="true"/> when <c>typeof</c> can name the type without loading a user assembly.</returns>
	private static bool IsFrameworkType(ITypeSymbol type)
	{
		if (type.SpecialType != SpecialType.None)
		{
			return true;
		}

		string? assemblyName = type.ContainingAssembly?.Identity.Name;
		return assemblyName is "System.Private.CoreLib" or "System.Runtime" or "netstandard" or "mscorlib" or "System"
			|| assemblyName?.StartsWith("System.", StringComparison.Ordinal) is true;
	}

	/// <summary>
	/// Gets a <c>typeof</c> operand for a framework type, using the unbound definition for generic types.
	/// </summary>
	/// <param name="type">The framework type.</param>
	/// <returns>The typeof operand.</returns>
	private static string GetFrameworkTypeOfExpression(ITypeSymbol type)
	{
		if (type is INamedTypeSymbol namedType && CollectRuntimeGenericArgumentCount(namedType) > 0)
		{
			return GetUnboundFrameworkTypeName(namedType);
		}

		return type.GetFullyQualifiedName();
	}

	/// <summary>
	/// Counts runtime generic arguments, including those declared on enclosing types.
	/// </summary>
	/// <param name="type">The type to inspect.</param>
	/// <returns>The number of runtime generic arguments.</returns>
	private static int CollectRuntimeGenericArgumentCount(INamedTypeSymbol type)
	{
		List<ITypeSymbol> arguments = [];
		CollectRuntimeGenericArguments(type, arguments);
		return arguments.Count;
	}

	/// <summary>
	/// Builds an unbound framework type name such as <c>global::System.ValueTuple&lt;,&gt;</c>.
	/// </summary>
	/// <param name="type">The generic framework type.</param>
	/// <returns>The unbound typeof operand.</returns>
	private static string GetUnboundFrameworkTypeName(INamedTypeSymbol type)
	{
		Stack<string> names = new();
		for (INamedTypeSymbol? current = type.OriginalDefinition; current is not null; current = current.ContainingType)
		{
			string name = EscapeIdentifierCore(current.Name);
			if (current.TypeParameters.Length > 0)
			{
				name += "<" + new string(',', current.TypeParameters.Length - 1) + ">";
			}

			names.Push(name);
		}

		string prefix = type.ContainingNamespace is { IsGlobalNamespace: false } containingNamespace
			? "global::" + containingNamespace.ToDisplayString() + "."
			: "global::";
		return prefix + string.Join(".", names);
	}

	/// <summary>
	/// Gets the runtime full name of a generic type definition, including nested types.
	/// </summary>
	/// <param name="type">The generic type.</param>
	/// <returns>The runtime definition name.</returns>
	private static string GetRuntimeDefinitionName(INamedTypeSymbol type)
	{
		string name = type.ContainingType is not null
			? GetRuntimeDefinitionName(type.ContainingType) + "+" + type.MetadataName
			: type.ContainingNamespace is { IsGlobalNamespace: false } containingNamespace
				? containingNamespace.ToDisplayString() + "." + type.MetadataName
				: type.MetadataName;
		return name;
	}

	/// <summary>
	/// Records how a generated factory should be preserved for one object type.
	/// </summary>
	/// <param name="Index">The factory index generated for the type.</param>
	/// <param name="CanHostNestedFactory">Whether the type can host a nested factory in this compilation.</param>
	/// <param name="GeneratedSuffix">The sanitized assembly name used in generated factory type names.</param>
	/// <param name="RegisterClosedFactory">Whether a closed generic factory should be registered directly because no associated stub exists.</param>
	private readonly record struct FactoryBinding(int Index, bool CanHostNestedFactory, string GeneratedSuffix, bool RegisterClosedFactory);
}
