// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Nerdbank.MessagePack.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class KeyAttributeUseAnalyzer : DiagnosticAnalyzer
{
	public const string InconsistentUseDiagnosticId = "NBMsgPack001";
	public const string KeyOnNonSerializedMemberDiagnosticId = "NBMsgPack002";
	public const string NonUniqueKeysDiagnosticId = "NBMsgPack003";

	public static readonly DiagnosticDescriptor InconsistentUseDescriptor = new(
		id: InconsistentUseDiagnosticId,
		title: Strings.NBMsgPack001_Title,
		messageFormat: Strings.NBMsgPack001_MessageFormat,
		category: "Usage",
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true,
		helpLinkUri: AnalyzerUtilities.GetHelpLink(InconsistentUseDiagnosticId));

	public static readonly DiagnosticDescriptor KeyOnNonSerializedMemberDescriptor = new(
		id: KeyOnNonSerializedMemberDiagnosticId,
		title: Strings.NBMsgPack002_Title,
		messageFormat: Strings.NBMsgPack002_MessageFormat,
		category: "Usage",
		defaultSeverity: DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		helpLinkUri: AnalyzerUtilities.GetHelpLink(KeyOnNonSerializedMemberDiagnosticId));

	public static readonly DiagnosticDescriptor NonUniqueKeysDescriptor = new(
		id: NonUniqueKeysDiagnosticId,
		title: Strings.NBMsgPack003_Title,
		messageFormat: Strings.NBMsgPack003_MessageFormat,
		category: "Usage",
		defaultSeverity: DiagnosticSeverity.Error,
		isEnabledByDefault: true,
		helpLinkUri: AnalyzerUtilities.GetHelpLink(NonUniqueKeysDiagnosticId));

	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [
		InconsistentUseDescriptor,
		KeyOnNonSerializedMemberDescriptor,
		NonUniqueKeysDescriptor,
	];

	public override void Initialize(AnalysisContext context)
	{
		context.EnableConcurrentExecution();
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);

		context.RegisterCompilationStartAction(context =>
		{
			if (!ReferenceSymbols.TryCreate(context.Compilation, out ReferenceSymbols? referenceSymbols))
			{
				return;
			}

			context.RegisterSymbolAction(
				context =>
				{
					this.SearchForInconsistentKeyUsage(context, referenceSymbols);
				},
				SymbolKind.NamedType);
		});
	}

	/// <summary>
	/// Determines whether the given type is likely to be a mutable collection that would support IDeserializeInto{T}.
	/// This is a heuristic to match the behavior of StandardVisitor without having to replicate all its complex logic.
	/// </summary>
	/// <param name="type">The type to check.</param>
	/// <returns>True if the type is likely to support IDeserializeInto{T}; otherwise, false.</returns>
	internal static bool IsLikelyMutableCollectionType(ITypeSymbol type)
	{
		if (type is not INamedTypeSymbol namedType)
		{
			return false;
		}

		// Check for well-known mutable collection types in System.Collections.Generic
		if (AnalyzerUtilities.IsInNamespace(type, ["System", "Collections", "Generic"]))
		{
			return namedType.Name switch
			{
				"List" when namedType.TypeArguments.Length == 1 => true,
				"HashSet" when namedType.TypeArguments.Length == 1 => true,
				"SortedSet" when namedType.TypeArguments.Length == 1 => true,
				"LinkedList" when namedType.TypeArguments.Length == 1 => true,
				"Queue" when namedType.TypeArguments.Length == 1 => true,
				"Stack" when namedType.TypeArguments.Length == 1 => true,
				"Dictionary" when namedType.TypeArguments.Length == 2 => true,
				"SortedDictionary" when namedType.TypeArguments.Length == 2 => true,
				"SortedList" when namedType.TypeArguments.Length == 2 => true,
				_ => false,
			};
		}

		// Check for well-known mutable collection types in System.Collections.Concurrent
		if (AnalyzerUtilities.IsInNamespace(type, ["System", "Collections", "Concurrent"]))
		{
			return namedType.Name switch
			{
				"ConcurrentQueue" when namedType.TypeArguments.Length == 1 => true,
				"ConcurrentStack" when namedType.TypeArguments.Length == 1 => true,
				"ConcurrentBag" when namedType.TypeArguments.Length == 1 => true,
				"ConcurrentDictionary" when namedType.TypeArguments.Length == 2 => true,
				_ => false,
			};
		}

		// Check for well-known mutable collection types in System.Collections
		if (AnalyzerUtilities.IsInNamespace(type, ["System", "Collections"]))
		{
			return namedType.Name switch
			{
				"ArrayList" => true,
				"Hashtable" => true,
				_ => false,
			};
		}

		return false;
	}

	private void SearchForInconsistentKeyUsage(SymbolAnalysisContext context, ReferenceSymbols referenceSymbols)
	{
		ITypeSymbol typeSymbol = (ITypeSymbol)context.Symbol;
		IMethodSymbol? deserializingConstructor = this.GetDeserializingConstructor(typeSymbol as INamedTypeSymbol, referenceSymbols);
		ImmutableHashSet<string> ctorParameterNames = this.GetConstructorParameterNames(deserializingConstructor);

		bool? keyAttributeApplied = null;
		Dictionary<int, ISymbol>? keysAssigned = null;
		INamedTypeSymbol? declaringType = null;
		bool declaringTypeHasDataContract = false;
		foreach (ISymbol memberSymbol in typeSymbol.GetAllMembers())
		{
			switch (memberSymbol)
			{
				case IPropertySymbol:
				case IFieldSymbol:
					if (!SymbolEqualityComparer.Default.Equals(declaringType, memberSymbol.ContainingType))
					{
						declaringType = memberSymbol.ContainingType;
						declaringTypeHasDataContract = AnalyzerUtilities.HasDataContract(declaringType);
					}

					AttributeData? keyAttribute = memberSymbol.FindAttributes(referenceSymbols.KeyAttribute).FirstOrDefault();
					if (!this.IsMemberSerialized(memberSymbol, ctorParameterNames, referenceSymbols, declaringTypeHasDataContract))
					{
						if (keyAttribute is not null)
						{
							Location? location = keyAttribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation()
								?? memberSymbol.Locations.FirstOrDefault();
							context.ReportDiagnostic(Diagnostic.Create(KeyOnNonSerializedMemberDescriptor, location));
						}

						continue;
					}

					if (AnalyzerUtilities.IsUnusedDataPacketMember(memberSymbol, referenceSymbols))
					{
						// Another analyzer scans this special member.
						continue;
					}

					if (keyAttributeApplied is null)
					{
						keyAttributeApplied = keyAttribute is not null;
					}
					else if (keyAttributeApplied != keyAttribute is not null)
					{
						Location? location = memberSymbol.Locations.FirstOrDefault(l => l.SourceTree is not null) ??
							typeSymbol.Locations.FirstOrDefault(l => l.SourceTree is not null);
						context.ReportDiagnostic(
							Diagnostic.Create(
								InconsistentUseDescriptor,
								location,
								$"{typeSymbol.Name}.{memberSymbol.Name}"));
					}

					if (keyAttribute is not null)
					{
						keysAssigned ??= new();
						if (keyAttribute.ConstructorArguments is [{ Value: int index }])
						{
							if (keysAssigned.TryGetValue(index, out ISymbol? priorUser))
							{
								Location? location = keyAttribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation() ?? memberSymbol.Locations.First();
								Location[]? addlLocations = null;
								if (priorUser.DeclaringSyntaxReferences is [SyntaxReference priorLocation, ..])
								{
									addlLocations = [priorLocation.GetSyntax(context.CancellationToken).GetLocation()];
								}

								context.ReportDiagnostic(Diagnostic.Create(
									NonUniqueKeysDescriptor,
									location,
									addlLocations,
									$"{priorUser.ContainingSymbol.Name}.{priorUser.Name}"));
							}
							else
							{
								keysAssigned.Add(index, memberSymbol);
							}
						}
					}

					break;
			}
		}
	}

	private bool IsMemberSerialized(ISymbol member, ImmutableHashSet<string> ctorParameterNames, ReferenceSymbols referenceSymbols, bool containingTypeHasDataContract)
	{
		bool isReadOnly = !this.ConstructorInitializesMember(member, ctorParameterNames) && member switch
		{
			IPropertySymbol p => p.IsReadOnly,
			IFieldSymbol f => f.IsReadOnly,
			_ => false,
		};

		// Read-only properties and fields can still be serialized if they are collection types that support IDeserializeInto<T>
		if (isReadOnly)
		{
			ITypeSymbol? memberType = member switch
			{
				IPropertySymbol property => property.Type,
				IFieldSymbol field => field.Type,
				_ => null,
			};

			INamedTypeSymbol? converterType = this.TryGetCustomConverterType(member, referenceSymbols);
			if (converterType is null && memberType is not null)
			{
				converterType = this.TryGetCustomConverterType(memberType, referenceSymbols);
			}

			if (converterType is not null)
			{
				isReadOnly = !this.ConverterImplementsDeserializeInto(converterType, referenceSymbols);
			}
			else if (memberType is not null)
			{
				isReadOnly = !IsLikelyMutableCollectionType(memberType);
			}
		}

		return AnalyzerUtilities.HasPropertyShape(member, referenceSymbols, containingTypeHasDataContract) && !isReadOnly;
	}

	private IMethodSymbol? GetDeserializingConstructor(INamedTypeSymbol? typeSymbol, ReferenceSymbols referenceSymbols)
	{
		if (typeSymbol is null)
		{
			return null;
		}

		// Find the constructor with the appropriate attribute.
		if (typeSymbol.InstanceConstructors.FirstOrDefault(ctor => ctor.FindAttributes(referenceSymbols.ConstructorShapeAttribute).Any()) is IMethodSymbol ctor)
		{
			return ctor;
		}

		// Fallback to the one acceptable constructor, if there is exactly one.
		// For structs, filter out the implicit parameterless constructor.
		static bool IsImplicitStructConstructor(IMethodSymbol ctor) =>
			ctor.ContainingType.TypeKind == TypeKind.Struct && ctor.Parameters.IsEmpty && ctor.IsImplicitlyDeclared;
		IMethodSymbol[] publicConstructors = [
			.. typeSymbol.InstanceConstructors
			.Where(ctor => ctor.DeclaredAccessibility == Accessibility.Public && !IsImplicitStructConstructor(ctor)),
		];

		if (publicConstructors is [{ } candidate])
		{
			return candidate;
		}

		// There is not exactly one chosen constructor, so bail out.
		return null;
	}

	/// <summary>
	/// Collects constructor parameter names used for property matching, honoring <c>ParameterShape.Name</c>.
	/// </summary>
	/// <param name="constructor">The deserializing constructor, if any.</param>
	/// <returns>The effective parameter names.</returns>
	private ImmutableHashSet<string> GetConstructorParameterNames(IMethodSymbol? constructor)
	{
		if (constructor is null)
		{
			return ImmutableHashSet<string>.Empty;
		}

		ImmutableHashSet<string>.Builder names = ImmutableHashSet.CreateBuilder<string>(StringComparer.OrdinalIgnoreCase);
		foreach (IParameterSymbol parameter in constructor.Parameters)
		{
			names.Add(parameter.Name);
			names.Add(this.GetEffectiveParameterName(parameter));
		}

		return names.ToImmutable();
	}

	/// <summary>
	/// Returns whether a constructor parameter initializes <paramref name="member"/>.
	/// </summary>
	/// <param name="member">The member to inspect.</param>
	/// <param name="ctorParameterNames">The constructor parameter names, including CLR and <c>ParameterShape</c> names.</param>
	/// <returns><see langword="true"/> when a constructor argument maps to the member.</returns>
	private bool ConstructorInitializesMember(ISymbol member, ImmutableHashSet<string> ctorParameterNames)
	{
		if (ctorParameterNames.Contains(member.Name))
		{
			return true;
		}

		foreach (AttributeData attribute in member.GetAttributes())
		{
			if (attribute.AttributeClass?.Name is not "PropertyShapeAttribute")
			{
				continue;
			}

			foreach (KeyValuePair<string, TypedConstant> namedArgument in attribute.NamedArguments)
			{
				if (namedArgument.Key == "Name" && namedArgument.Value.Value is string name && name.Length > 0 && ctorParameterNames.Contains(name))
				{
					return true;
				}
			}
		}

		return false;
	}

	/// <summary>
	/// Gets the constructor parameter name used for property matching.
	/// </summary>
	/// <param name="parameter">The constructor parameter.</param>
	/// <returns>The <c>ParameterShape</c> name when one is declared; otherwise the CLR parameter name.</returns>
	private string GetEffectiveParameterName(IParameterSymbol parameter)
	{
		foreach (AttributeData attribute in parameter.GetAttributes())
		{
			if (attribute.AttributeClass?.Name is not "ParameterShapeAttribute")
			{
				continue;
			}

			foreach (KeyValuePair<string, TypedConstant> namedArgument in attribute.NamedArguments)
			{
				if (namedArgument.Key == "Name" && namedArgument.Value.Value is string name && name.Length > 0)
				{
					return name;
				}
			}
		}

		return parameter.Name;
	}

	/// <summary>
	/// Gets the custom converter type declared on <paramref name="symbol"/>, if any.
	/// </summary>
	/// <param name="symbol">The type or member to inspect.</param>
	/// <param name="referenceSymbols">Known serialization attributes.</param>
	/// <returns>The converter type, or <see langword="null"/>.</returns>
	private INamedTypeSymbol? TryGetCustomConverterType(ISymbol symbol, ReferenceSymbols referenceSymbols)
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
	/// Returns whether <paramref name="converterType"/> implements <c>IDeserializeInto&lt;T&gt;</c>.
	/// </summary>
	/// <param name="converterType">The custom converter type.</param>
	/// <param name="referenceSymbols">Known serialization symbols.</param>
	/// <returns><see langword="true"/> when the converter can deserialize into an existing instance.</returns>
	private bool ConverterImplementsDeserializeInto(INamedTypeSymbol converterType, ReferenceSymbols referenceSymbols)
	{
		INamedTypeSymbol? deserializeInto = referenceSymbols.MessagePackSerializer.ContainingAssembly.GetTypeByMetadataName("Nerdbank.MessagePack.IDeserializeInto`1");
		foreach (INamedTypeSymbol iface in converterType.AllInterfaces)
		{
			if (deserializeInto is not null && SymbolEqualityComparer.Default.Equals(iface.OriginalDefinition, deserializeInto))
			{
				return true;
			}

			if (iface.Name == "IDeserializeInto" && iface.TypeArguments.Length == 1)
			{
				return true;
			}
		}

		return false;
	}
}
