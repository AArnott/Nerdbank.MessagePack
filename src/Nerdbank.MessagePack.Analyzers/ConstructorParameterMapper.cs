// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using PolyType.Roslyn;

namespace Nerdbank.MessagePack.Analyzers;

/// <summary>
/// Maps constructor parameters to properties using the same name precedence as the runtime serializer.
/// </summary>
internal static class ConstructorParameterMapper
{
	private enum NameState
	{
		NotStarted,
		UppercaseLetter,
		LowercaseLetterOrDigit,
		Space,
	}

	/// <summary>
	/// Finds the single property initialized by <paramref name="parameter"/>.
	/// </summary>
	/// <param name="constructor">The constructor that declares <paramref name="parameter"/>.</param>
	/// <param name="parameter">The constructor parameter.</param>
	/// <param name="properties">The candidate properties and their shape names.</param>
	/// <typeparam name="TProperty">The property representation.</typeparam>
	/// <returns>The matched property, or the default value when no unique match exists.</returns>
	internal static TProperty FindProperty<TProperty>(IMethodSymbol constructor, IParameterSymbol parameter, IReadOnlyList<(TProperty Property, string ShapeName)> properties)
	{
		string shapeName = GetShapeName(parameter);
		string clrName = parameter.Name;
		bool duplicateShapeName = false;
		foreach (IParameterSymbol candidate in constructor.Parameters)
		{
			if (!SymbolEqualityComparer.Default.Equals(candidate, parameter) &&
				string.Equals(GetShapeName(candidate), shapeName, StringComparison.Ordinal))
			{
				duplicateShapeName = true;
				break;
			}
		}

		if (duplicateShapeName)
		{
			if (TryFindMatch(properties, clrName, exact: true, out TProperty duplicateMatch) ||
				TryFindMatch(properties, shapeName, exact: true, out duplicateMatch) ||
				TryFindMatch(properties, clrName, exact: false, out duplicateMatch) ||
				TryFindMatch(properties, shapeName, exact: false, out duplicateMatch))
			{
				return duplicateMatch;
			}

			return default!;
		}

		if (TryFindMatch(properties, shapeName, exact: true, out TProperty match) ||
			TryFindMatch(properties, clrName, exact: true, out match) ||
			TryFindMatch(properties, shapeName, exact: false, out match) ||
			TryFindMatch(properties, clrName, exact: false, out match))
		{
			return match;
		}

		return default!;
	}

	/// <summary>
	/// Returns whether any constructor parameter uniquely maps to <paramref name="property"/>.
	/// </summary>
	/// <typeparam name="TProperty">The property representation.</typeparam>
	/// <param name="constructor">The constructor to inspect.</param>
	/// <param name="property">The candidate property.</param>
	/// <param name="properties">The candidate properties and their shape names.</param>
	/// <param name="comparer">The property comparer.</param>
	/// <returns><see langword="true"/> when a parameter maps to the property.</returns>
	internal static bool ConstructorInitializes<TProperty>(IMethodSymbol constructor, TProperty property, IReadOnlyList<(TProperty Property, string ShapeName)> properties, IEqualityComparer<TProperty> comparer)
	{
		foreach (IParameterSymbol parameter in constructor.Parameters)
		{
			TProperty matched = FindProperty(constructor, parameter, properties);
			if (matched is not null && comparer.Equals(matched, property))
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Gets the shape name of a constructor parameter.
	/// </summary>
	/// <param name="parameter">The constructor parameter.</param>
	/// <returns>The <c>ParameterShape</c> name when one is declared; otherwise the CLR parameter name.</returns>
	internal static string GetShapeName(IParameterSymbol parameter)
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
	/// Gets the shape name of a property or field.
	/// </summary>
	/// <param name="member">The member to inspect.</param>
	/// <returns>The <c>PropertyShape</c> name when one is declared; otherwise the data-contract member name when one applies; otherwise the CLR member name.</returns>
	internal static string GetMemberShapeName(ISymbol member)
	{
		bool hasPropertyShape = false;
		foreach (AttributeData attribute in member.GetAttributes())
		{
			if (attribute.AttributeClass?.Name is not "PropertyShapeAttribute")
			{
				continue;
			}

			hasPropertyShape = true;
			foreach (KeyValuePair<string, TypedConstant> namedArgument in attribute.NamedArguments)
			{
				if (namedArgument.Key == "Name" && namedArgument.Value.Value is string name && name.Length > 0)
				{
					return name;
				}
			}
		}

		if (!hasPropertyShape &&
			member.ContainingType is INamedTypeSymbol containingType &&
			AnalyzerUtilities.HasDataContract(containingType) &&
			TryGetDataMemberName(member, out string? dataMemberName))
		{
			return dataMemberName;
		}

		return member.Name;
	}

	/// <summary>
	/// Reads <c>DataMember.Name</c> when the member declares a non-empty data-contract name.
	/// </summary>
	/// <param name="member">The member to inspect.</param>
	/// <param name="name">Receives the data-member name.</param>
	/// <returns><see langword="true"/> when a custom data-member name is present.</returns>
	private static bool TryGetDataMemberName(ISymbol member, [NotNullWhen(true)] out string? name)
	{
		name = null;
		foreach (AttributeData attribute in member.GetAttributes())
		{
			if (attribute.AttributeClass is not { Name: "DataMemberAttribute" } attributeClass ||
				!AnalyzerUtilities.IsInNamespace(attributeClass, new[] { "System", "Runtime", "Serialization" }.AsSpan()))
			{
				continue;
			}

			foreach (KeyValuePair<string, TypedConstant> namedArgument in attribute.NamedArguments)
			{
				if (namedArgument.Key == "Name" && namedArgument.Value.Value is string dataMemberName && dataMemberName.Length > 0)
				{
					name = dataMemberName;
					return true;
				}
			}
		}

		return false;
	}

	private static bool TryFindMatch<TProperty>(IReadOnlyList<(TProperty Property, string ShapeName)> properties, string name, bool exact, out TProperty match)
	{
		match = default!;
		bool found = false;
		foreach ((TProperty property, string shapeName) in properties)
		{
			bool matches = exact
				? string.Equals(name, shapeName, StringComparison.Ordinal)
				: CamelCaseEquals(name, shapeName);
			if (!matches)
			{
				continue;
			}

			if (found)
			{
				match = default!;
				return false;
			}

			match = property;
			found = true;
		}

		return found;
	}

	private static bool CamelCaseEquals(string left, string right)
		=> string.Equals(NormalizeCamelCase(left), NormalizeCamelCase(right), StringComparison.Ordinal);

	private static string NormalizeCamelCase(string value)
	{
		StringBuilder normalized = new(value.Length);
		NameState state = NameState.NotStarted;
		for (int position = 0; position < value.Length; position++)
		{
			char character = value[position];
			switch (char.GetUnicodeCategory(character))
			{
				case UnicodeCategory.UppercaseLetter:
					bool startsWord = state is NameState.LowercaseLetterOrDigit or NameState.Space ||
						(state is NameState.UppercaseLetter && position + 1 < value.Length && char.IsLower(value[position + 1]));
					normalized.Append(startsWord ? character : char.ToLowerInvariant(character));
					state = NameState.UppercaseLetter;
					break;
				case UnicodeCategory.LowercaseLetter:
					normalized.Append(state is NameState.Space ? char.ToUpperInvariant(character) : character);
					state = NameState.LowercaseLetterOrDigit;
					break;
				case UnicodeCategory.DecimalDigitNumber:
					normalized.Append(character);
					state = NameState.LowercaseLetterOrDigit;
					break;
				case UnicodeCategory.SpaceSeparator:
					normalized.Append(character);
					if (state is not NameState.NotStarted)
					{
						state = NameState.Space;
					}

					break;
				default:
					normalized.Append(character);
					state = NameState.NotStarted;
					break;
			}
		}

		return normalized.ToString();
	}
}
