// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft;

namespace Nerdbank.MessagePack;

/// <summary>
/// Describes conditional serialization and missing-value deserialization behavior for an individual object property.
/// </summary>
/// <remarks>
/// <para>
/// When a property is configured with an omitting behavior (<see cref="NeverSerialize"/>, <see cref="OmitDefaultValue"/>, or <see cref="When(Func{object, object?, bool})"/> / <see cref="When{TDeclaringType}(Func{TDeclaringType, bool})"/>),
/// <see cref="AllowMissingOnDeserialize"/> defaults to <see langword="true"/> so that omitted properties can round-trip
/// without failing required-property validation on deserialization.
/// Use a <see langword="with"/> expression to override <see cref="AllowMissingOnDeserialize"/> independently for any behavior.
/// </para>
/// <para>
/// For objects serialized as arrays (via <see cref="KeyAttribute"/> or <see cref="MessagePackSerializer.PerfOverSchemaStability"/>),
/// when a property configured with a non-default omitting behavior is skipped before a later serialized property,
/// the object is encoded as an integer-keyed map so that the skipped property is omitted rather than serialized into an array slot.
/// </para>
/// </remarks>
public readonly struct PropertySerializationBehavior
{
	private readonly SerializationMode mode;
	private readonly Delegate? predicate;
	private readonly Type? predicateDeclaringType;
	private readonly Func<object, bool>? boxedPredicate;

	private PropertySerializationBehavior(
		SerializationMode mode,
		bool allowMissingOnDeserialize,
		Delegate? predicate = null,
		Type? predicateDeclaringType = null,
		Func<object, bool>? boxedPredicate = null)
	{
		this.mode = mode;
		this.AllowMissingOnDeserialize = allowMissingOnDeserialize;
		this.predicate = predicate;
		this.predicateDeclaringType = predicateDeclaringType;
		this.boxedPredicate = boxedPredicate;
	}

	/// <summary>
	/// Enumerates the serialization modes represented by <see cref="PropertySerializationBehavior"/>.
	/// </summary>
	internal enum SerializationMode : byte
	{
		/// <summary>
		/// Defer serialization behavior to <see cref="MessagePackSerializer.SerializeDefaultValues"/>.
		/// </summary>
		Default = 0,

		/// <summary>
		/// Always serialize the property, overriding <see cref="MessagePackSerializer.SerializeDefaultValues"/>.
		/// </summary>
		AlwaysSerialize = 1,

		/// <summary>
		/// Never serialize the property.
		/// </summary>
		NeverSerialize = 2,

		/// <summary>
		/// Omit the property when its value equals its default value.
		/// </summary>
		OmitDefaultValue = 3,

		/// <summary>
		/// Evaluate an untyped <see cref="Func{T1, T2, TResult}"/> predicate to decide whether to serialize the property.
		/// </summary>
		UntypedPredicate = 4,

		/// <summary>
		/// Evaluate a strongly typed <see cref="Func{T, TResult}"/> predicate to decide whether to serialize the property.
		/// </summary>
		TypedPredicate = 5,
	}

	/// <summary>
	/// Gets the default behavior, which defers to <see cref="MessagePackSerializer.SerializeDefaultValues"/>
	/// and <see cref="MessagePackSerializer.DeserializeDefaultValues"/>.
	/// </summary>
	public static PropertySerializationBehavior Default => default;

	/// <summary>
	/// Gets a behavior that always serializes the property, overriding <see cref="MessagePackSerializer.SerializeDefaultValues"/>.
	/// </summary>
	/// <remarks>
	/// <see cref="AllowMissingOnDeserialize"/> defaults to <see langword="false"/>.
	/// </remarks>
	public static PropertySerializationBehavior AlwaysSerialize => new(SerializationMode.AlwaysSerialize, allowMissingOnDeserialize: false);

	/// <summary>
	/// Gets a behavior that always omits the property during serialization.
	/// </summary>
	/// <remarks>
	/// <para>
	/// The property is still deserialized if present in the MessagePack stream.
	/// To exclude a member from both serialization and deserialization, apply <see cref="PropertyShapeAttribute.Ignore"/> instead.
	/// </para>
	/// <para>
	/// <see cref="AllowMissingOnDeserialize"/> defaults to <see langword="true"/>.
	/// </para>
	/// </remarks>
	public static PropertySerializationBehavior NeverSerialize => new(SerializationMode.NeverSerialize, allowMissingOnDeserialize: true);

	/// <summary>
	/// Gets a behavior that omits the property when its value equals its default value,
	/// overriding <see cref="MessagePackSerializer.SerializeDefaultValues"/> for this property.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Default values are determined in the same manner as <see cref="MessagePackSerializer.SerializeDefaultValues"/>:
	/// primary constructor default parameter values, <see cref="System.ComponentModel.DefaultValueAttribute"/>, or <see langword="default"/> for the property type,
	/// compared using <see cref="EqualityComparer{T}.Default"/> without boxing value types.
	/// </para>
	/// <para>
	/// <see cref="AllowMissingOnDeserialize"/> defaults to <see langword="true"/>.
	/// </para>
	/// </remarks>
	public static PropertySerializationBehavior OmitDefaultValue => new(SerializationMode.OmitDefaultValue, allowMissingOnDeserialize: true);

	/// <summary>
	/// Gets a value indicating whether missing values are allowed for this property during deserialization,
	/// even when the property or its associated constructor parameter is otherwise required.
	/// </summary>
	/// <remarks>
	/// When <see langword="true"/>, the property is also omitted from the <c>required</c> list in generated JSON schemas.
	/// Unlike <see cref="DeserializeDefaultValuesPolicy.AllowMissingValuesForRequiredProperties"/>,
	/// this setting only relaxes missing-value checks for the targeted property and does not allow explicit <c>nil</c> values
	/// for non-nullable reference properties.
	/// </remarks>
	public bool AllowMissingOnDeserialize { get; init; }

	/// <summary>
	/// Gets the serialization mode.
	/// </summary>
	internal SerializationMode Mode => this.mode;

	/// <summary>
	/// Gets the predicate delegate when <see cref="Mode"/> is <see cref="SerializationMode.UntypedPredicate"/> or <see cref="SerializationMode.TypedPredicate"/>.
	/// </summary>
	internal Delegate? Predicate => this.predicate;

	/// <summary>
	/// Gets the declaring type expected by <see cref="Predicate"/> when <see cref="Mode"/> is <see cref="SerializationMode.TypedPredicate"/>.
	/// </summary>
	internal Type? PredicateDeclaringType => this.predicateDeclaringType;

	/// <summary>
	/// Gets an adapter that invokes <see cref="Predicate"/> through a boxed instance when a value-type declaring object implements a reference-type <see cref="PredicateDeclaringType"/> (such as an interface).
	/// </summary>
	internal Func<object, bool>? BoxedPredicate => this.boxedPredicate;

	/// <summary>
	/// Creates a behavior that serializes the property only when <paramref name="shouldSerialize"/> returns <see langword="true"/>.
	/// </summary>
	/// <param name="shouldSerialize">
	/// A thread-safe predicate receiving the containing object instance and the property's current value,
	/// returning <see langword="true"/> to serialize the property or <see langword="false"/> to omit it.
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
	/// A thread-safe predicate receiving the containing object instance,
	/// returning <see langword="true"/> to serialize the property or <see langword="false"/> to omit it.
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
