// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Nerdbank.MessagePack;

/// <summary>
/// Customizes per-property conditional serialization and missing-value deserialization behavior.
/// </summary>
/// <remarks>
/// <para>
/// Implementations must be thread-safe and return consistent results for the lifetime of a serializer that uses them.
/// Behaviors are resolved while constructing converters, not per serialized object.
/// </para>
/// <para>
/// Use <see cref="DelegatePropertySerializationPolicy"/> for simple predicate-based configuration,
/// or implement this interface directly (optionally together with <see cref="TypeShapeVisitor"/> for strongly typed access to property getters).
/// </para>
/// </remarks>
public interface IPropertySerializationPolicy
{
	/// <summary>
	/// Gets the serialization behavior to apply to a property.
	/// </summary>
	/// <param name="propertyShape">The shape of the property being configured.</param>
	/// <param name="constructorParameterShape">The constructor parameter associated with <paramref name="propertyShape"/>, if any.</param>
	/// <returns>
	/// A <see cref="PropertySerializationBehavior"/> describing how the property should be serialized and whether it may be absent during deserialization,
	/// or <see cref="PropertySerializationBehavior.Default"/> to defer to <see cref="MessagePackSerializer.SerializeDefaultValues"/> and <see cref="MessagePackSerializer.DeserializeDefaultValues"/>.
	/// </returns>
	PropertySerializationBehavior GetBehavior(IPropertyShape propertyShape, IParameterShape? constructorParameterShape);
}
