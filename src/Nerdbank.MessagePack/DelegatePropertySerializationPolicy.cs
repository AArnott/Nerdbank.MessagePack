// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft;

namespace Nerdbank.MessagePack;

/// <summary>
/// Customizes per-property conditional serialization and missing-value deserialization behavior using a delegate.
/// </summary>
/// <param name="resolver">The thread-safe resolver, whose results must remain consistent while the policy is in use.</param>
public sealed class DelegatePropertySerializationPolicy(Func<IPropertyShape, IParameterShape?, PropertySerializationBehavior> resolver) : IPropertySerializationPolicy
{
	private readonly Func<IPropertyShape, IParameterShape?, PropertySerializationBehavior> resolver = Requires.NotNull(resolver);

	/// <inheritdoc/>
	public PropertySerializationBehavior GetBehavior(IPropertyShape propertyShape, IParameterShape? constructorParameterShape)
	{
		Requires.NotNull(propertyShape);
		return this.resolver(propertyShape, constructorParameterShape);
	}
}
