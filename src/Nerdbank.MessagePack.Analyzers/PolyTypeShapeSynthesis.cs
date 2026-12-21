// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using PolyType.Roslyn;

namespace Nerdbank.MessagePack.Analyzers;

internal class PolyTypeShapeSynthesis : TypeDataModelGenerator
{
	private readonly ReferenceSymbols referenceSymbols;
	private readonly bool includeDerivedTypes;

	public PolyTypeShapeSynthesis(ISymbol generationScope, KnownSymbols knownSymbols, ReferenceSymbols referenceSymbols, CancellationToken cancellationToken, bool includeDerivedTypes = false)
		: base(generationScope, knownSymbols, cancellationToken)
	{
		this.referenceSymbols = referenceSymbols;
		this.includeDerivedTypes = includeDerivedTypes;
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

	protected override bool IncludeField(IFieldSymbol field, out string? customName, out int order, out bool includeGetter, out bool includeSetter)
	{
		AttributeData? attribute = field.FindAttributes(this.referenceSymbols.PropertyShapeAttribute).FirstOrDefault();
		if (attribute is null)
		{
			return base.IncludeField(field, out customName, out order, out includeGetter, out includeSetter);
		}

		customName = attribute.NamedArguments.FirstOrDefault(a => a.Key == Constants.PropertyShapeAttribute.NameProperty).Value.Value as string;
		order = 0;
		includeGetter = true;
		includeSetter = !field.IsReadOnly;
		return !IsIgnored(attribute);
	}

	protected override bool IncludeProperty(IPropertySymbol property, out string? customName, out int order, out bool includeGetter, out bool includeSetter)
	{
		AttributeData? attribute = property.FindAttributes(this.referenceSymbols.PropertyShapeAttribute).FirstOrDefault();
		if (attribute is null)
		{
			return base.IncludeProperty(property, out customName, out order, out includeGetter, out includeSetter);
		}

		customName = attribute.NamedArguments.FirstOrDefault(a => a.Key == Constants.PropertyShapeAttribute.NameProperty).Value.Value as string;
		order = 0;
		includeGetter = property.GetMethod is not null;
		includeSetter = property.SetMethod is not null;
		return !IsIgnored(attribute);
	}

	private static bool IsIgnored(AttributeData attribute) =>
		attribute.NamedArguments.FirstOrDefault(a => a.Key == Constants.PropertyShapeAttribute.IgnoreProperty).Value.Value as bool? is true;
}
