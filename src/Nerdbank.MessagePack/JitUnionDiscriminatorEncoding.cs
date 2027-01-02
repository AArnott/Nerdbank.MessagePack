// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Nerdbank.MessagePack;

/// <summary>
/// JIT-only encoding selection for keyed union discriminators.
/// </summary>
/// <remarks>
/// Referenced only from the dynamic-code branch of <see cref="StandardVisitor.UseArrayEncoding{T}"/>
/// so NativeAOT can trim the attribute scan. NativeAOT applications learn the same fact from generated factories.
/// </remarks>
internal static class JitUnionDiscriminatorEncoding
{
	/// <summary>
	/// Returns whether a keyed union discriminator selects array encoding.
	/// </summary>
	/// <typeparam name="T">The object type.</typeparam>
	/// <param name="owner">The converter cache whose key settings apply.</param>
	/// <param name="objectShape">The object shape.</param>
	/// <returns><see langword="true"/> when a discriminator member has a key and key attributes are honored.</returns>
	internal static bool SelectsArray<T>(ConverterCache owner, IObjectTypeShape<T> objectShape)
	{
		if (owner.IgnoreKeyAttributes)
		{
			return false;
		}

		foreach (IPropertyShape property in objectShape.Properties)
		{
			if (property.AttributeProvider.GetCustomAttribute<UnionDiscriminatorAttribute>() is null)
			{
				continue;
			}

			foreach (KeyAttribute _ in property.AttributeProvider.GetCustomAttributes<KeyAttribute>(inherit: false))
			{
				return true;
			}
		}

		return false;
	}
}
