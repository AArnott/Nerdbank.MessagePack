// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft;

namespace Nerdbank.MessagePack;

/// <summary>
/// Describes conditional serialization and missing-value deserialization behavior for an individual object property.
/// </summary>
/// <remarks>
/// <para>
/// Omitting behaviors (<see cref="NeverSerialize"/>, <see cref="OmitDefaultValue"/>, and <see cref="When(Func{object, object?, bool})"/> / <see cref="When{TDeclaringType}(Func{TDeclaringType, bool})"/>)
/// default <see cref="AllowMissingOnDeserialize"/> to <see langword="true"/> so omitted properties can round-trip on types with required members or positional constructors.
/// Use a <see langword="with"/> expression to override <see cref="AllowMissingOnDeserialize"/> independently.
/// </para>
/// <para>
/// For array-encoded objects, skipping a property configured with a non-default omitting behavior before a later serialized property
/// switches the object to integer-keyed map encoding so the skipped property is omitted rather than written into an array slot.
/// </para>
/// </remarks>
public readonly struct PropertySerializationBehavior
{
	private PropertySerializationBehavior(
		SerializationMode mode,
		bool allowMissingOnDeserialize,
		Delegate? predicate = null,
		Type? predicateDeclaringType = null,
		Func<object, bool>? boxedPredicate = null)
	{
		this.Mode = mode;
		this.AllowMissingOnDeserialize = allowMissingOnDeserialize;
		this.Predicate = predicate;
		this.PredicateDeclaringType = predicateDeclaringType;
		this.BoxedPredicate = boxedPredicate;
	}

	/// <summary>Enumerates the serialization modes represented by <see cref="PropertySerializationBehavior"/>.</summary>
	internal enum SerializationMode : byte
	{
		/// <summary>Defer to <see cref="MessagePackSerializer.SerializeDefaultValues"/>.</summary>
		Default = 0,

		/// <summary>Always serialize the property.</summary>
		AlwaysSerialize = 1,

		/// <summary>Never serialize the property.</summary>
		NeverSerialize = 2,

		/// <summary>Omit the property when its value equals its default value.</summary>
		OmitDefaultValue = 3,

		/// <summary>Evaluate an untyped <see cref="Func{T1, T2, TResult}"/> predicate.</summary>
		UntypedPredicate = 4,

		/// <summary>Evaluate a typed <see cref="Func{T, TResult}"/> predicate.</summary>
		TypedPredicate = 5,
	}

	/// <summary>
	/// Gets the default behavior, deferring to <see cref="MessagePackSerializer.SerializeDefaultValues"/>
	/// and <see cref="MessagePackSerializer.DeserializeDefaultValues"/>.
	/// </summary>
	public static PropertySerializationBehavior Default => default;

	/// <summary>
	/// Gets a behavior that always serializes the property, overriding <see cref="MessagePackSerializer.SerializeDefaultValues"/>.
	/// </summary>
	public static PropertySerializationBehavior AlwaysSerialize => new(SerializationMode.AlwaysSerialize, allowMissingOnDeserialize: false);

	/// <summary>
	/// Gets a behavior that always omits the property during serialization while still deserializing it if present.
	/// </summary>
	/// <remarks>
	/// To exclude a member from both serialization and deserialization, apply <see cref="PropertyShapeAttribute.Ignore"/> instead.
	/// </remarks>
	public static PropertySerializationBehavior NeverSerialize => new(SerializationMode.NeverSerialize, allowMissingOnDeserialize: true);

	/// <summary>
	/// Gets a behavior that omits the property when its value equals its default value,
	/// overriding <see cref="MessagePackSerializer.SerializeDefaultValues"/> for this property.
	/// </summary>
	public static PropertySerializationBehavior OmitDefaultValue => new(SerializationMode.OmitDefaultValue, allowMissingOnDeserialize: true);

	/// <summary>
	/// Gets a value indicating whether missing values are allowed for this property during deserialization,
	/// even when the property or its associated constructor parameter is otherwise required.
	/// </summary>
	/// <remarks>
	/// Unlike <see cref="DeserializeDefaultValuesPolicy.AllowMissingValuesForRequiredProperties"/>,
	/// this only relaxes missing-value checks for the targeted property (and excludes it from JSON schema <c>required</c>),
	/// without permitting explicit <c>nil</c> values for non-nullable reference properties.
	/// </remarks>
	public bool AllowMissingOnDeserialize { get; init; }

	/// <summary>Gets the serialization mode.</summary>
	internal SerializationMode Mode { get; }

	/// <summary>Gets the predicate delegate for predicate modes.</summary>
	internal Delegate? Predicate { get; }

	/// <summary>Gets the declaring type expected by <see cref="Predicate"/> for typed predicate mode.</summary>
	internal Type? PredicateDeclaringType { get; }

	/// <summary>Gets a boxed invoker for invoking a reference-type <see cref="Predicate"/> on a value-type declaring object.</summary>
	internal Func<object, bool>? BoxedPredicate { get; }

	/// <summary>
	/// Creates a behavior that serializes the property only when <paramref name="shouldSerialize"/> returns <see langword="true"/>.
	/// </summary>
	/// <param name="shouldSerialize">
	/// A thread-safe predicate receiving the containing object and the property's current value.
	/// </param>
	/// <returns>The configured behavior, with <see cref="AllowMissingOnDeserialize"/> set to <see langword="true"/>.</returns>
	public static PropertySerializationBehavior When(Func<object, object?, bool> shouldSerialize)
	{
		Requires.NotNull(shouldSerialize);
		return new(SerializationMode.UntypedPredicate, allowMissingOnDeserialize: true, shouldSerialize);
	}

	/// <summary>
	/// Creates a behavior that serializes the property only when <paramref name="shouldSerialize"/> returns <see langword="true"/>,
	/// avoiding boxing of value-type declaring objects and property values when <typeparamref name="TDeclaringType"/> matches the declaring type.
	/// </summary>
	/// <typeparam name="TDeclaringType">
	/// The declaring type of the property, or a base class or interface that it derives from or implements.
	/// </typeparam>
	/// <param name="shouldSerialize">
	/// A thread-safe predicate receiving the containing object.
	/// </param>
	/// <returns>The configured behavior, with <see cref="AllowMissingOnDeserialize"/> set to <see langword="true"/>.</returns>
	public static PropertySerializationBehavior When<TDeclaringType>(Func<TDeclaringType, bool> shouldSerialize)
	{
		Requires.NotNull(shouldSerialize);
		Func<object, bool>? boxedPredicate = typeof(TDeclaringType).IsValueType
			? null
			: obj => shouldSerialize((TDeclaringType)obj);
		return new(SerializationMode.TypedPredicate, allowMissingOnDeserialize: true, shouldSerialize, typeof(TDeclaringType), boxedPredicate);
	}
}
