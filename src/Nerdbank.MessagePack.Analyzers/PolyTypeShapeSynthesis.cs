// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using PolyType;
using PolyType.Roslyn;

namespace Nerdbank.MessagePack.Analyzers;

internal class PolyTypeShapeSynthesis : TypeDataModelGenerator
{
	private readonly ReferenceSymbols referenceSymbols;
	private readonly bool includeDerivedTypes;
	private readonly bool applyWitnessKinds;
	private Dictionary<ITypeSymbol, TypeDataKind>? requestedKinds;

	public PolyTypeShapeSynthesis(ISymbol generationScope, KnownSymbols knownSymbols, ReferenceSymbols referenceSymbols, CancellationToken cancellationToken, bool includeDerivedTypes = false, bool applyWitnessKinds = true)
		: base(generationScope, knownSymbols, cancellationToken)
	{
		this.referenceSymbols = referenceSymbols;
		this.includeDerivedTypes = includeDerivedTypes;
		this.applyWitnessKinds = applyWitnessKinds;
	}

	/// <summary>
	/// Returns whether <paramref name="type"/> is an F# union whose cases are serialized as objects.
	/// </summary>
	/// <param name="type">The type to inspect.</param>
	/// <returns><see langword="true"/> for F# unions other than option, value option, and list.</returns>
	/// <remarks>
	/// PolyType models option and list as optional and enumerable shapes, so those unions do not need object converter factories for their cases.
	/// </remarks>
	internal static bool IsFSharpUnion(ITypeSymbol type)
	{
		if (type is not INamedTypeSymbol namedType)
		{
			return false;
		}

		INamedTypeSymbol definition = namedType.OriginalDefinition;
		string? namespaceName = definition.ContainingNamespace?.ToDisplayString();
		if (namespaceName == "Microsoft.FSharp.Core" && definition.Name is "FSharpOption" or "FSharpValueOption")
		{
			return false;
		}

		if (namespaceName == "Microsoft.FSharp.Collections" && definition.Name == "FSharpList")
		{
			return false;
		}

		const int sourceConstructKindMask = 0x1F;
		const int sumType = 1;
		foreach (AttributeData attribute in definition.GetAttributes())
		{
			if (attribute.AttributeClass?.ToDisplayString() == "Microsoft.FSharp.Core.CompilationMappingAttribute" &&
				attribute.ConstructorArguments is [{ Value: int flags }, ..] &&
				(flags & sourceConstructKindMask) == sumType)
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Gets the CLR types that represent cases of an F# union.
	/// </summary>
	/// <param name="unionType">The F# union type.</param>
	/// <returns>The union type itself, which represents nullary cases, followed by nested case types.</returns>
	internal static List<INamedTypeSymbol> GetFSharpUnionCaseTypes(INamedTypeSymbol unionType)
	{
		List<INamedTypeSymbol> cases = [unionType];
		INamedTypeSymbol definition = unionType.OriginalDefinition;
		foreach (INamedTypeSymbol nestedType in definition.GetTypeMembers())
		{
			if (nestedType.BaseType is not INamedTypeSymbol baseType ||
				!SymbolEqualityComparer.Default.Equals(baseType.OriginalDefinition, definition))
			{
				continue;
			}

			INamedTypeSymbol caseType = nestedType;
			if (unionType.TypeArguments.Length > 0 && nestedType.OriginalDefinition.Arity == unionType.TypeArguments.Length)
			{
				caseType = nestedType.OriginalDefinition.Construct([.. unionType.TypeArguments]);
			}

			cases.Add(caseType);
		}

		return cases;
	}

	/// <summary>
	/// Maps a type, honoring an explicit <c>TypeShape.Kind</c> from the type, a witness, or a type-shape extension.
	/// </summary>
	/// <param name="type">The type for which to generate a data model.</param>
	/// <param name="requestedKind">The target kind as specified in configuration.</param>
	/// <param name="methodBindingFlags">The binding flags used to resolve method shapes.</param>
	/// <param name="associatedTypes">Associated types for this shape.</param>
	/// <param name="ctx">The context token holding state for the current type graph traversal.</param>
	/// <param name="requirements">The detail to include in the shape.</param>
	/// <param name="model">The model that the current symbol is being mapped to.</param>
	/// <returns>The model generation status for the given type.</returns>
	protected override TypeDataModelGenerationStatus MapType(
		ITypeSymbol type,
		TypeDataKind? requestedKind,
		BindingFlags? methodBindingFlags,
		ImmutableArray<AssociatedTypeModel> associatedTypes,
		ref TypeDataModelGenerationContext ctx,
		TypeShapeRequirements requirements,
		out TypeDataModel? model)
	{
		requestedKind ??= this.GetRequestedDataKind(type);
		TypeDataModelGenerationStatus status = base.MapType(type, requestedKind, methodBindingFlags, associatedTypes, ref ctx, requirements, out model);
		if (status == TypeDataModelGenerationStatus.Success && type is INamedTypeSymbol namedType && IsFSharpUnion(namedType))
		{
			foreach (INamedTypeSymbol caseType in GetFSharpUnionCaseTypes(namedType))
			{
				if (SymbolEqualityComparer.Default.Equals(caseType, namedType))
				{
					continue;
				}

				if (this.IncludeNestedType(caseType, ref ctx, requirements) != TypeDataModelGenerationStatus.Success)
				{
					model = null;
					return TypeDataModelGenerationStatus.UnsupportedType;
				}
			}
		}

		return status;
	}

	/// <summary>
	/// Resolves derived type shape registrations when derived types must receive generated converter factories.
	/// </summary>
	/// <param name="type">The base type whose derived types should be resolved.</param>
	/// <returns>The derived types declared on <paramref name="type"/>.</returns>
	protected override IEnumerable<DerivedTypeModel> ResolveDerivedTypes(ITypeSymbol type)
	{
		if (!this.includeDerivedTypes)
		{
			yield break;
		}

		int index = 0;
		foreach (AttributeData attribute in type.GetAttributes())
		{
			if (!SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, this.referenceSymbols.DerivedTypeShapeAttribute))
			{
				continue;
			}

			if (attribute.ConstructorArguments is not [{ Kind: TypedConstantKind.Type, Value: ITypeSymbol derivedType }])
			{
				continue;
			}

			if (!TryCloseDerivedType(this.KnownSymbols.Compilation, type, derivedType, out ITypeSymbol? closedDerivedType))
			{
				continue;
			}

			derivedType = closedDerivedType;
			string name = derivedType.Name;
			int tag = index;
			bool isTagSpecified = false;
			foreach (KeyValuePair<string, TypedConstant> namedArgument in attribute.NamedArguments)
			{
				if (namedArgument.Key == "Name" && namedArgument.Value.Value is string specifiedName)
				{
					name = specifiedName;
				}
				else if (namedArgument.Key == "Tag" && namedArgument.Value.Value is int specifiedTag && specifiedTag >= 0)
				{
					tag = specifiedTag;
					isTagSpecified = true;
				}
			}

			yield return new DerivedTypeModel
			{
				Type = derivedType,
				Name = name,
				Tag = tag,
				IsTagSpecified = isTagSpecified,
				Index = index,
				IsBaseType = SymbolEqualityComparer.Default.Equals(derivedType, type),
			};
			index++;
		}
	}

	/// <summary>
	/// Selects the constructor PolyType would use for the generated shape.
	/// </summary>
	/// <param name="type">The type whose constructors should be resolved.</param>
	/// <param name="properties">The properties included in the object shape.</param>
	/// <returns>The selected constructor, if any.</returns>
	protected override IEnumerable<IMethodSymbol> ResolveConstructors(ITypeSymbol type, ImmutableArray<PropertyDataModel> properties)
	{
		if (type.IsAbstract || type.TypeKind is TypeKind.Interface)
		{
			return [];
		}

		IMethodSymbol[] constructors = [
			.. type.GetMembers()
				.OfType<IMethodSymbol>()
				.Where(ctor => ctor is { IsStatic: false, MethodKind: MethodKind.Constructor } &&
					ctor.FindAttributes(this.referenceSymbols.ConstructorShapeAttribute).Any()),
		];

		if (constructors.Length == 0)
		{
			constructors = [
				.. base.ResolveConstructors(type, properties)
					.Where(ctor => ctor.DeclaredAccessibility is Accessibility.Public),
			];
		}

		if (constructors.Length <= 1)
		{
			return constructors;
		}

		return [SelectConstructor(constructors, properties)];
	}

	protected override bool IncludeField(IFieldSymbol field, out string? customName, out int order, out bool includeGetter, out bool includeSetter)
	{
		AttributeData? attribute = field.FindAttributes(this.referenceSymbols.PropertyShapeAttribute).FirstOrDefault();
		if (attribute is not null)
		{
			customName = attribute.NamedArguments.FirstOrDefault(a => a.Key == Constants.PropertyShapeAttribute.NameProperty).Value.Value as string;
			order = 0;
			includeGetter = true;
			includeSetter = !field.IsReadOnly;
			return !IsIgnored(attribute);
		}

		if (TryIncludeDataContractMember(field, out customName, out order, out includeGetter, out includeSetter, out bool included))
		{
			return included;
		}

		if (AnalyzerUtilities.HasSerializationAttribute(field, "IgnoreDataMemberAttribute"))
		{
			customName = null;
			order = 0;
			includeGetter = includeSetter = false;
			return false;
		}

		return base.IncludeField(field, out customName, out order, out includeGetter, out includeSetter);
	}

	protected override bool IncludeProperty(IPropertySymbol property, out string? customName, out int order, out bool includeGetter, out bool includeSetter)
	{
		AttributeData? attribute = property.FindAttributes(this.referenceSymbols.PropertyShapeAttribute).FirstOrDefault();
		if (attribute is not null)
		{
			customName = attribute.NamedArguments.FirstOrDefault(a => a.Key == Constants.PropertyShapeAttribute.NameProperty).Value.Value as string;
			order = 0;
			includeGetter = property.GetMethod is not null;
			includeSetter = property.SetMethod is not null;
			return !IsIgnored(attribute);
		}

		if (TryIncludeDataContractMember(property, out customName, out order, out includeGetter, out includeSetter, out bool included))
		{
			return included;
		}

		if (AnalyzerUtilities.HasSerializationAttribute(property, "IgnoreDataMemberAttribute"))
		{
			customName = null;
			order = 0;
			includeGetter = includeSetter = false;
			return false;
		}

		return base.IncludeProperty(property, out customName, out order, out includeGetter, out includeSetter);
	}

	private static bool IsIgnored(AttributeData attribute) =>
		attribute.NamedArguments.FirstOrDefault(a => a.Key == Constants.PropertyShapeAttribute.IgnoreProperty).Value.Value as bool? is true;

	/// <summary>
	/// Applies PolyType constructor selection when more than one candidate remains.
	/// </summary>
	/// <param name="constructors">The candidate constructors.</param>
	/// <param name="properties">The properties included in the object shape.</param>
	/// <returns>The constructor PolyType would select.</returns>
	private static IMethodSymbol SelectConstructor(IMethodSymbol[] constructors, ImmutableArray<PropertyDataModel> properties)
	{
		Dictionary<(ITypeSymbol Type, string Name), bool> readableProperties = new(ConstructorParameterComparer.Instance);
		foreach (PropertyDataModel property in properties)
		{
			if (!property.IncludeGetter)
			{
				continue;
			}

			(ITypeSymbol Type, string Name) key = (property.PropertyType, property.Name);
			bool isReadOnly = !property.IncludeSetter;
			if (readableProperties.TryGetValue(key, out bool existingReadOnly))
			{
				readableProperties[key] = existingReadOnly && isReadOnly;
			}
			else
			{
				readableProperties[key] = isReadOnly;
			}
		}

		return constructors
			.OrderByDescending(ctor =>
			{
				int matchingReadOnlyMemberParamCount = 0;
				int unmatchedRequiredParamCount = 0;
				foreach (IParameterSymbol parameter in ctor.Parameters)
				{
					if (readableProperties.TryGetValue((parameter.Type, parameter.Name), out bool isReadOnly))
					{
						if (isReadOnly)
						{
							matchingReadOnlyMemberParamCount++;
						}
					}
					else if (!parameter.IsOptional)
					{
						unmatchedRequiredParamCount++;
					}
				}

				return (-unmatchedRequiredParamCount, matchingReadOnlyMemberParamCount, -ctor.Parameters.Length);
			})
			.First();
	}

	/// <summary>
	/// Includes a data-contract member when the declaring type uses <c>DataContract</c>.
	/// </summary>
	/// <param name="member">The field or property to inspect.</param>
	/// <param name="customName">Receives the data-member name, if any.</param>
	/// <param name="order">Receives the data-member order.</param>
	/// <param name="includeGetter">Receives whether the getter is included.</param>
	/// <param name="includeSetter">Receives whether the setter is included.</param>
	/// <param name="included">Receives whether the member is part of the shape.</param>
	/// <returns><see langword="true"/> when the declaring type is a data contract.</returns>
	private static bool TryIncludeDataContractMember(ISymbol member, out string? customName, out int order, out bool includeGetter, out bool includeSetter, out bool included)
	{
		customName = null;
		order = 0;
		includeGetter = includeSetter = false;
		included = false;
		if (!AnalyzerUtilities.HasDataContract(member.ContainingType))
		{
			return false;
		}

		AttributeData? dataMember = member.GetAttributes().FirstOrDefault(attribute =>
			attribute.AttributeClass is { Name: "DataMemberAttribute" } attributeClass &&
			AnalyzerUtilities.IsInNamespace(attributeClass, new[] { "System", "Runtime", "Serialization" }.AsSpan()));
		if (dataMember is null || member.IsStatic)
		{
			return true;
		}

		customName = dataMember.NamedArguments.FirstOrDefault(argument => argument.Key == "Name").Value.Value as string;
		order = dataMember.NamedArguments.FirstOrDefault(argument => argument.Key == "Order").Value.Value as int? ?? 0;
		includeGetter = member switch
		{
			IFieldSymbol => true,
			IPropertySymbol property => property.GetMethod is not null,
			_ => false,
		};
		includeSetter = member switch
		{
			IFieldSymbol field => !field.IsReadOnly,
			IPropertySymbol property => property.SetMethod is not null,
			_ => false,
		};
		included = true;
		return true;
	}

	/// <summary>
	/// Closes an open generic derived type against a closed generic base, matching PolyType's parser.
	/// </summary>
	/// <param name="compilation">The compilation used for constraint checks.</param>
	/// <param name="baseType">The union base type.</param>
	/// <param name="derivedType">The derived type declared on <paramref name="baseType"/>.</param>
	/// <param name="closedDerivedType">Receives the closed derived type when resolution succeeds.</param>
	/// <returns><see langword="true"/> when the derived type can be used for this base.</returns>
	private static bool TryCloseDerivedType(Compilation compilation, ITypeSymbol baseType, ITypeSymbol derivedType, out ITypeSymbol closedDerivedType)
	{
		if (derivedType is INamedTypeSymbol { IsUnboundGenericType: true } unboundDerived)
		{
			if (OpenGenericDerivedTypeResolver.TryResolve(compilation, unboundDerived, baseType, out INamedTypeSymbol? resolvedType))
			{
				closedDerivedType = resolvedType;
				return true;
			}

			closedDerivedType = derivedType;
			return false;
		}

		closedDerivedType = derivedType;
		return true;
	}

	/// <summary>
	/// Returns whether <paramref name="assembly"/> can declare PolyType shape attributes.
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

	/// <summary>
	/// Collects explicit shape kinds declared on types in <paramref name="namespaceSymbol"/>.
	/// </summary>
	/// <param name="namespaceSymbol">The namespace to inspect.</param>
	/// <param name="kinds">The collection that receives requested kinds.</param>
	/// <param name="applyWitnessKinds">Whether <c>GenerateShapeFor</c> kind overrides should be recorded.</param>
	private static void CollectRequestedKindsFromNamespace(INamespaceSymbol namespaceSymbol, Dictionary<ITypeSymbol, TypeDataKind> kinds, bool applyWitnessKinds)
	{
		foreach (INamedTypeSymbol type in namespaceSymbol.GetTypeMembers())
		{
			CollectRequestedKindsFromTypeAndNestedTypes(type, kinds, applyWitnessKinds);
		}

		foreach (INamespaceSymbol nestedNamespace in namespaceSymbol.GetNamespaceMembers())
		{
			CollectRequestedKindsFromNamespace(nestedNamespace, kinds, applyWitnessKinds);
		}
	}

	/// <summary>
	/// Collects explicit shape kinds declared on <paramref name="type"/> and its nested types.
	/// </summary>
	/// <param name="type">The type to inspect.</param>
	/// <param name="kinds">The collection that receives requested kinds.</param>
	/// <param name="applyWitnessKinds">Whether <c>GenerateShapeFor</c> kind overrides should be recorded.</param>
	private static void CollectRequestedKindsFromTypeAndNestedTypes(INamedTypeSymbol type, Dictionary<ITypeSymbol, TypeDataKind> kinds, bool applyWitnessKinds)
	{
		CollectRequestedKindsFromType(type, kinds, applyWitnessKinds);
		foreach (INamedTypeSymbol nestedType in type.GetTypeMembers())
		{
			CollectRequestedKindsFromTypeAndNestedTypes(nestedType, kinds, applyWitnessKinds);
		}
	}

	/// <summary>
	/// Collects explicit shape kinds declared on <paramref name="type"/> or its generate-shape witnesses.
	/// </summary>
	/// <param name="type">The type to inspect.</param>
	/// <param name="kinds">The collection that receives requested kinds.</param>
	/// <param name="applyWitnessKinds">Whether <c>GenerateShapeFor</c> kind overrides should be recorded.</param>
	private static void CollectRequestedKindsFromType(INamedTypeSymbol type, Dictionary<ITypeSymbol, TypeDataKind> kinds, bool applyWitnessKinds)
	{
		foreach (AttributeData attribute in type.GetAttributes())
		{
			if (TryReadRequestedDataKind(attribute, out TypeDataKind kind) &&
				IsShapeConfigurationAttribute(attribute))
			{
				RecordRequestedKind(kinds, type, kind);
			}

			if (applyWitnessKinds &&
				attribute.AttributeClass?.Name is "GenerateShapeForAttribute" or "GenerateShapeForAttribute`1" &&
				attribute.AttributeClass.ContainingNamespace?.ToDisplayString() == "PolyType" &&
				TryReadRequestedDataKind(attribute, out kind))
			{
				ITypeSymbol? shapedType = null;
				if (attribute.AttributeClass.IsGenericType && attribute.AttributeClass.TypeArguments is [ITypeSymbol genericArgument])
				{
					shapedType = genericArgument;
				}
				else if (attribute.ConstructorArguments is [{ Kind: TypedConstantKind.Type, Value: ITypeSymbol constructorType }])
				{
					shapedType = constructorType;
				}

				if (shapedType is not null)
				{
					RecordRequestedKind(kinds, shapedType, kind);
				}
			}
		}
	}

	/// <summary>
	/// Collects explicit shape kinds from assembly-level type-shape extensions.
	/// </summary>
	/// <param name="assembly">The assembly to inspect.</param>
	/// <param name="kinds">The collection that receives requested kinds.</param>
	private static void CollectRequestedKindsFromAssemblyExtensions(IAssemblySymbol assembly, Dictionary<ITypeSymbol, TypeDataKind> kinds)
	{
		foreach (AttributeData attribute in assembly.GetAttributes())
		{
			if (attribute.AttributeClass?.Name != "TypeShapeExtensionAttribute" ||
				attribute.AttributeClass.ContainingNamespace?.ToDisplayString() != "PolyType" ||
				attribute.ConstructorArguments is not [{ Kind: TypedConstantKind.Type, Value: ITypeSymbol targetType }] ||
				!TryReadRequestedDataKind(attribute, out TypeDataKind kind))
			{
				continue;
			}

			RecordRequestedKind(kinds, targetType, kind);
		}
	}

	/// <summary>
	/// Records a requested kind, preferring the first explicit configuration.
	/// </summary>
	/// <param name="kinds">The collection that receives requested kinds.</param>
	/// <param name="type">The configured type.</param>
	/// <param name="kind">The requested kind.</param>
	private static void RecordRequestedKind(Dictionary<ITypeSymbol, TypeDataKind> kinds, ITypeSymbol type, TypeDataKind kind)
	{
		if (!kinds.ContainsKey(type))
		{
			kinds[type] = kind;
		}
	}

	/// <summary>
	/// Returns whether <paramref name="attribute"/> configures the annotated type's own shape.
	/// </summary>
	/// <param name="attribute">The attribute to inspect.</param>
	/// <returns><see langword="true"/> for <c>TypeShape</c> and <c>GenerateShape</c> attributes.</returns>
	private static bool IsShapeConfigurationAttribute(AttributeData attribute) =>
		attribute.AttributeClass?.ContainingNamespace?.ToDisplayString() == "PolyType" &&
		attribute.AttributeClass.Name is "TypeShapeAttribute" or "GenerateShapeAttribute";

	/// <summary>
	/// Reads an explicit <c>Kind</c> named argument and maps it to a PolyType data kind.
	/// </summary>
	/// <param name="attribute">The attribute to inspect.</param>
	/// <param name="kind">Receives the mapped data kind.</param>
	/// <returns><see langword="true"/> when the attribute specifies a kind.</returns>
	private static bool TryReadRequestedDataKind(AttributeData attribute, out TypeDataKind kind)
	{
		kind = default;
		foreach (KeyValuePair<string, TypedConstant> namedArgument in attribute.NamedArguments)
		{
			if (namedArgument.Key != "Kind" || namedArgument.Value.Value is not int rawKind)
			{
				continue;
			}

			kind = rawKind switch
			{
				0 => TypeDataKind.None,
				1 => TypeDataKind.Object,
				2 => TypeDataKind.Enum,
				3 => TypeDataKind.Optional,
				4 => TypeDataKind.Enumerable,
				5 => TypeDataKind.Dictionary,
				7 => TypeDataKind.CSharpUnion,
				8 => TypeDataKind.Delegate,
				_ => TypeDataKind.None,
			};

			return rawKind is 0 or 1 or 2 or 3 or 4 or 5 or 7 or 8;
		}

		return false;
	}

	/// <summary>
	/// Gets the explicitly requested shape kind for <paramref name="type"/>, if any.
	/// </summary>
	/// <param name="type">The type being mapped.</param>
	/// <returns>The requested data kind, or <see langword="null"/> when configuration leaves the kind unspecified.</returns>
	private TypeDataKind? GetRequestedDataKind(ITypeSymbol type)
	{
		this.requestedKinds ??= this.CollectRequestedKinds();
		if (this.requestedKinds.TryGetValue(type, out TypeDataKind kind))
		{
			return kind;
		}

		if (type is INamedTypeSymbol { IsGenericType: true, IsDefinition: false } namedType &&
			this.requestedKinds.TryGetValue(namedType.OriginalDefinition, out kind))
		{
			return kind;
		}

		return null;
	}

	/// <summary>
	/// Collects explicit shape kinds from type attributes, witnesses, and assembly extensions.
	/// </summary>
	/// <returns>The requested kinds keyed by target type.</returns>
	private Dictionary<ITypeSymbol, TypeDataKind> CollectRequestedKinds()
	{
		Dictionary<ITypeSymbol, TypeDataKind> kinds = new(SymbolEqualityComparer.Default);
		Compilation compilation = this.KnownSymbols.Compilation;
		CollectRequestedKindsFromNamespace(compilation.Assembly.GlobalNamespace, kinds, this.applyWitnessKinds);
		CollectRequestedKindsFromAssemblyExtensions(compilation.Assembly, kinds);
		foreach (IAssemblySymbol referencedAssembly in compilation.SourceModule.ReferencedAssemblySymbols)
		{
			if (!AssemblyCanDeclarePolyTypeShapes(referencedAssembly))
			{
				continue;
			}

			// PolyType applies GenerateShape(For) configuration only from the current compilation.
			// Referenced assemblies still contribute TypeShape and TypeShapeExtension kinds.
			CollectRequestedKindsFromNamespace(referencedAssembly.GlobalNamespace, kinds, applyWitnessKinds: false);
			CollectRequestedKindsFromAssemblyExtensions(referencedAssembly, kinds);
		}

		return kinds;
	}

	/// <summary>
	/// Compares constructor parameter and property keys using symbol equality for types and PolyType's camel-case names.
	/// </summary>
	private sealed class ConstructorParameterComparer : IEqualityComparer<(ITypeSymbol Type, string Name)>
	{
		/// <summary>
		/// Gets the shared comparer instance.
		/// </summary>
		internal static ConstructorParameterComparer Instance { get; } = new();

		/// <inheritdoc/>
		public bool Equals((ITypeSymbol Type, string Name) x, (ITypeSymbol Type, string Name) y) =>
			SymbolEqualityComparer.Default.Equals(x.Type, y.Type) && CommonHelpers.CamelCaseInvariantComparer.Instance.Equals(x.Name, y.Name);

		/// <inheritdoc/>
		public int GetHashCode((ITypeSymbol Type, string Name) obj) =>
			unchecked((SymbolEqualityComparer.Default.GetHashCode(obj.Type) * 397) ^ CommonHelpers.CamelCaseInvariantComparer.Instance.GetHashCode(obj.Name));
	}
}
