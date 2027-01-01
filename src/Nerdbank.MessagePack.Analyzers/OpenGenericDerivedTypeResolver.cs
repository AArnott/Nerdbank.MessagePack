// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using PolyType.Roslyn.Helpers;

namespace Nerdbank.MessagePack.Analyzers;

/// <summary>
/// Closes open generic derived types against a constructed base using PolyType's unification rules.
/// </summary>
internal static class OpenGenericDerivedTypeResolver
{
	/// <summary>
	/// Attempts to close <paramref name="unboundDerived"/> against <paramref name="baseType"/>.
	/// </summary>
	/// <param name="compilation">The compilation used for constraint checks.</param>
	/// <param name="unboundDerived">The unbound generic derived type.</param>
	/// <param name="baseType">The constructed base type.</param>
	/// <param name="resolvedType">Receives the closed derived type when resolution succeeds.</param>
	/// <returns><see langword="true"/> when a unique closed derived type was produced.</returns>
	internal static bool TryResolve(Compilation compilation, INamedTypeSymbol unboundDerived, ITypeSymbol baseType, [NotNullWhen(true)] out INamedTypeSymbol? resolvedType)
	{
		resolvedType = null;
		if (baseType is not INamedTypeSymbol { IsGenericType: true } constructedBase)
		{
			return false;
		}

		INamedTypeSymbol derivedDefinition = unboundDerived.OriginalDefinition;
		INamedTypeSymbol baseDefinition = constructedBase.OriginalDefinition;
		List<INamedTypeSymbol> matchingBases = [.. derivedDefinition.GetCompatibleGenericBaseTypes(baseDefinition)];
		if (matchingBases.Count == 0)
		{
			return false;
		}

		List<ITypeParameterSymbol> requiredParams = GetAllTypeParameters(derivedDefinition);
		HashSet<ITypeParameterSymbol> referencedParams = new(SymbolEqualityComparer.Default);
		foreach (INamedTypeSymbol matchingBase in matchingBases)
		{
			foreach (ITypeSymbol argument in matchingBase.TypeArguments)
			{
				CollectReferencedParameters(argument, referencedParams);
			}
		}

		foreach (ITypeParameterSymbol required in requiredParams)
		{
			if (!referencedParams.Contains(required))
			{
				return false;
			}
		}

		Dictionary<ITypeParameterSymbol, ITypeSymbol>? successfulSubstitution = null;
		int successCount = 0;
		foreach (INamedTypeSymbol matchingBase in matchingBases)
		{
			Dictionary<ITypeParameterSymbol, ITypeSymbol> substitution = new(SymbolEqualityComparer.Default);
			bool unified = true;
			for (int i = 0; i < matchingBase.TypeArguments.Length; i++)
			{
				if (!TryUnifyWith(matchingBase.TypeArguments[i], constructedBase.TypeArguments[i], substitution))
				{
					unified = false;
					break;
				}
			}

			if (!unified)
			{
				continue;
			}

			bool allBound = true;
			foreach (ITypeParameterSymbol parameter in requiredParams)
			{
				if (!substitution.ContainsKey(parameter))
				{
					allBound = false;
					break;
				}
			}

			if (!allBound)
			{
				continue;
			}

			successCount++;
			if (successCount == 1)
			{
				successfulSubstitution = substitution;
			}
			else
			{
				return false;
			}
		}

		if (successCount == 0 || successfulSubstitution is null || !TryValidateGenericConstraints(compilation, requiredParams, successfulSubstitution))
		{
			return false;
		}

		ITypeSymbol[] closedArgs = new ITypeSymbol[requiredParams.Count];
		for (int i = 0; i < requiredParams.Count; i++)
		{
			closedArgs[i] = successfulSubstitution[requiredParams[i]];
		}

		resolvedType = ConstructWithEnclosingTypeArguments(derivedDefinition, closedArgs);
		return true;
	}

	private static List<ITypeParameterSymbol> GetAllTypeParameters(INamedTypeSymbol typeDef)
	{
		List<ITypeParameterSymbol> result = [];
		AppendEnclosing(typeDef.ContainingType, result);
		result.AddRange(typeDef.TypeParameters);
		return result;

		static void AppendEnclosing(INamedTypeSymbol? enclosing, List<ITypeParameterSymbol> list)
		{
			if (enclosing is null)
			{
				return;
			}

			AppendEnclosing(enclosing.ContainingType, list);
			list.AddRange(enclosing.TypeParameters);
		}
	}

	private static bool TryUnifyWith(ITypeSymbol pattern, ITypeSymbol target, Dictionary<ITypeParameterSymbol, ITypeSymbol> substitution)
	{
		if (pattern is ITypeParameterSymbol patternParam)
		{
			if (substitution.TryGetValue(patternParam, out ITypeSymbol? existing))
			{
				return SymbolEqualityComparer.Default.Equals(existing, target);
			}

			substitution[patternParam] = target;
			return true;
		}

		if (pattern is IArrayTypeSymbol patternArray)
		{
			return target is IArrayTypeSymbol targetArray
				&& patternArray.Rank == targetArray.Rank
				&& TryUnifyWith(patternArray.ElementType, targetArray.ElementType, substitution);
		}

		if (pattern is IPointerTypeSymbol patternPointer)
		{
			return target is IPointerTypeSymbol targetPointer
				&& TryUnifyWith(patternPointer.PointedAtType, targetPointer.PointedAtType, substitution);
		}

		if (pattern is INamedTypeSymbol { IsGenericType: true } patternNamed)
		{
			if (target is not INamedTypeSymbol { IsGenericType: true } targetNamed ||
				!SymbolEqualityComparer.Default.Equals(patternNamed.OriginalDefinition, targetNamed.OriginalDefinition))
			{
				return false;
			}

			if (patternNamed.ContainingType is { } patternContaining &&
				targetNamed.ContainingType is { } targetContaining &&
				!TryUnifyWith(patternContaining, targetContaining, substitution))
			{
				return false;
			}

			if (patternNamed.TypeArguments.Length != targetNamed.TypeArguments.Length)
			{
				return false;
			}

			for (int i = 0; i < patternNamed.TypeArguments.Length; i++)
			{
				if (!TryUnifyWith(patternNamed.TypeArguments[i], targetNamed.TypeArguments[i], substitution))
				{
					return false;
				}
			}

			return true;
		}

		return SymbolEqualityComparer.Default.Equals(pattern, target);
	}

	private static bool TryValidateGenericConstraints(Compilation compilation, IReadOnlyList<ITypeParameterSymbol> parameters, IReadOnlyDictionary<ITypeParameterSymbol, ITypeSymbol> substitution)
	{
		foreach (ITypeParameterSymbol parameter in parameters)
		{
			if (!substitution.TryGetValue(parameter, out ITypeSymbol? argument))
			{
				return false;
			}

			if (parameter.HasReferenceTypeConstraint && !argument.IsReferenceType)
			{
				return false;
			}

			if (parameter.HasValueTypeConstraint && (!argument.IsValueType || argument is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T }))
			{
				return false;
			}

			if (parameter.HasUnmanagedTypeConstraint && !argument.IsUnmanagedType)
			{
				return false;
			}

			if (parameter.HasConstructorConstraint && !SatisfiesNewConstraint(argument))
			{
				return false;
			}

			foreach (ITypeSymbol constraintType in parameter.ConstraintTypes)
			{
				ITypeSymbol substituted = SubstituteTypeParameters(compilation, constraintType, substitution);
				if (!SatisfiesTypeConstraint(compilation, argument, substituted))
				{
					return false;
				}
			}
		}

		return true;
	}

	/// <summary>
	/// Returns whether <paramref name="argument"/> satisfies a type constraint the way C# generic constraints do.
	/// </summary>
	/// <param name="compilation">The compilation used to classify conversions.</param>
	/// <param name="argument">The type argument being checked.</param>
	/// <param name="constraint">The substituted constraint type.</param>
	/// <returns><see langword="true"/> when the argument is the constraint type, or converts by implicit reference or boxing.</returns>
	/// <remarks>
	/// Numeric and user-defined conversions are implicit in C# but do not satisfy generic constraints.
	/// </remarks>
	private static bool SatisfiesTypeConstraint(Compilation compilation, ITypeSymbol argument, ITypeSymbol constraint)
	{
		if (SymbolEqualityComparer.Default.Equals(argument, constraint))
		{
			return true;
		}

		Conversion conversion = compilation.ClassifyConversion(argument, constraint);
		return conversion.IsImplicit && (conversion.IsReference || conversion.IsBoxing);
	}

	private static bool SatisfiesNewConstraint(ITypeSymbol argument)
	{
		if (argument.IsValueType)
		{
			return true;
		}

		if (argument is not INamedTypeSymbol named || named.IsAbstract || named.IsStatic)
		{
			return false;
		}

		foreach (IMethodSymbol constructor in named.InstanceConstructors)
		{
			if (constructor.Parameters.Length == 0 && constructor.DeclaredAccessibility == Accessibility.Public)
			{
				return true;
			}
		}

		return false;
	}

	private static ITypeSymbol SubstituteTypeParameters(Compilation compilation, ITypeSymbol type, IReadOnlyDictionary<ITypeParameterSymbol, ITypeSymbol> substitution)
	{
		if (type is ITypeParameterSymbol parameter)
		{
			return substitution.TryGetValue(parameter, out ITypeSymbol? mapped) ? mapped : type;
		}

		if (type is INamedTypeSymbol { IsGenericType: true } named)
		{
			INamedTypeSymbol? substitutedContaining = null;
			bool containingChanged = false;
			if (named.ContainingType is { IsGenericType: true } containingType)
			{
				substitutedContaining = (INamedTypeSymbol)SubstituteTypeParameters(compilation, containingType, substitution);
				containingChanged = !SymbolEqualityComparer.Default.Equals(substitutedContaining, containingType);
			}

			ITypeSymbol[]? newArgs = null;
			for (int i = 0; i < named.TypeArguments.Length; i++)
			{
				ITypeSymbol substituted = SubstituteTypeParameters(compilation, named.TypeArguments[i], substitution);
				if (!SymbolEqualityComparer.Default.Equals(substituted, named.TypeArguments[i]))
				{
					newArgs ??= named.TypeArguments.ToArray();
					newArgs[i] = substituted;
				}
			}

			if (newArgs is null && !containingChanged)
			{
				return type;
			}

			ITypeSymbol[] leafArgs = newArgs ?? named.TypeArguments.ToArray();
			if (substitutedContaining is null)
			{
				return named.OriginalDefinition.Construct(leafArgs);
			}

			INamedTypeSymbol nestedDef = substitutedContaining
				.GetTypeMembers(named.Name, leafArgs.Length)
				.Single(candidate => SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, named.OriginalDefinition));
			return leafArgs.Length == 0 ? nestedDef : nestedDef.Construct(leafArgs);
		}

		if (type is IArrayTypeSymbol array)
		{
			ITypeSymbol substituted = SubstituteTypeParameters(compilation, array.ElementType, substitution);
			return SymbolEqualityComparer.Default.Equals(substituted, array.ElementType)
				? type
				: compilation.CreateArrayTypeSymbol(substituted, array.Rank);
		}

		return type;
	}

	private static INamedTypeSymbol ConstructWithEnclosingTypeArguments(INamedTypeSymbol typeDef, IReadOnlyList<ITypeSymbol> allArgs)
	{
		int offset = 0;
		INamedTypeSymbol? constructedContaining = ConstructEnclosing(typeDef.ContainingType, allArgs, ref offset);
		int leafParamCount = typeDef.TypeParameters.Length;
		ITypeSymbol[] leafArgs = new ITypeSymbol[leafParamCount];
		for (int i = 0; i < leafParamCount; i++)
		{
			leafArgs[i] = allArgs[offset + i];
		}

		if (constructedContaining is not null)
		{
			INamedTypeSymbol nestedDef = constructedContaining
				.GetTypeMembers(typeDef.Name, leafParamCount)
				.Single(candidate => SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, typeDef));
			return leafParamCount == 0 ? nestedDef : nestedDef.Construct(leafArgs);
		}

		return leafParamCount == 0 ? typeDef : typeDef.Construct(leafArgs);

		static INamedTypeSymbol? ConstructEnclosing(INamedTypeSymbol? enclosing, IReadOnlyList<ITypeSymbol> args, ref int currentOffset)
		{
			if (enclosing is null)
			{
				return null;
			}

			INamedTypeSymbol? constructedOuter = ConstructEnclosing(enclosing.ContainingType, args, ref currentOffset);
			int paramCount = enclosing.TypeParameters.Length;
			ITypeSymbol[] enclosingArgs = new ITypeSymbol[paramCount];
			for (int i = 0; i < paramCount; i++)
			{
				enclosingArgs[i] = args[currentOffset + i];
			}

			currentOffset += paramCount;
			if (constructedOuter is null)
			{
				return paramCount == 0 ? enclosing : enclosing.Construct(enclosingArgs);
			}

			INamedTypeSymbol nestedDef = constructedOuter
				.GetTypeMembers(enclosing.Name, paramCount)
				.Single(candidate => SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, enclosing));
			return paramCount == 0 ? nestedDef : nestedDef.Construct(enclosingArgs);
		}
	}

	private static void CollectReferencedParameters(ITypeSymbol pattern, HashSet<ITypeParameterSymbol> set)
	{
		switch (pattern)
		{
			case ITypeParameterSymbol parameter:
				set.Add(parameter);
				return;
			case IArrayTypeSymbol array:
				CollectReferencedParameters(array.ElementType, set);
				return;
			case IPointerTypeSymbol pointer:
				CollectReferencedParameters(pointer.PointedAtType, set);
				return;
			case INamedTypeSymbol { IsGenericType: true } named:
				if (named.ContainingType is { IsGenericType: true } containing)
				{
					CollectReferencedParameters(containing, set);
				}

				foreach (ITypeSymbol argument in named.TypeArguments)
				{
					CollectReferencedParameters(argument, set);
				}

				return;
		}
	}
}
