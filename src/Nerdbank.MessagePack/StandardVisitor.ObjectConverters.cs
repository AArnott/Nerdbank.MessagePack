// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using PolyType.Utilities;

namespace Nerdbank.MessagePack;

/// <content>
/// Encoding-specific object converter construction used by generated factories.
/// </content>
internal partial class StandardVisitor
{
	/// <summary>
	/// Gets a value indicating whether reflection-based generic instantiation is available.
	/// </summary>
	private static bool DynamicCodeSupported =>
#if NET
		RuntimeFeature.IsDynamicCodeSupported;
#else
		true;
#endif

	/// <inheritdoc/>
	public object? BuildMapObjectConverter<T>(IObjectTypeShape<T> objectShape)
	{
		if (!this.TryGatherObjectMembers(objectShape, out GatheredObjectMembers<T> gathered, out ConverterResult? failure))
		{
			return failure;
		}

		if (gathered.PropertyAccessors is not null)
		{
			if (!DynamicCodeSupported)
			{
				throw new NotSupportedException($"The generated MessagePack converter for '{typeof(T)}' does not match the serializer's current map/array encoding settings.");
			}

			return this.InvokeMismatchedBuilder(nameof(this.BuildArrayObjectConverter), objectShape);
		}

		MapConstructorVisitorInputs<T>? constructorInputs = null;
		if (objectShape.Constructor is not null)
		{
			constructorInputs = new(gathered.SerializableMap, gathered.DeserializableMap, gathered.ParameterMapping!, gathered.UnusedDataPropertyAccess);
			return objectShape.Constructor.Accept(new MapConstructorConverterVisitor(this), constructorInputs);
		}

		Func<T>? ctor = typeof(T) == typeof(object) ? (Func<T>)(object)new Func<object>(() => new object()) : null;
		return ConverterResult.Ok(new ObjectMapConverter<T>(
			gathered.SerializableMap,
			gathered.DeserializableMap,
			gathered.UnusedDataPropertyAccess,
			ctor,
			objectShape.Properties,
			this.owner.SerializeDefaultValues));
	}

	/// <inheritdoc/>
	public object? BuildArrayObjectConverter<T>(IObjectTypeShape<T> objectShape)
	{
		if (!this.TryGatherObjectMembers(objectShape, out GatheredObjectMembers<T> gathered, out ConverterResult? failure))
		{
			return failure;
		}

		if (gathered.PropertyAccessors is null)
		{
			if (!DynamicCodeSupported)
			{
				throw new NotSupportedException($"The generated MessagePack converter for '{typeof(T)}' does not match the serializer's current map/array encoding settings.");
			}

			return this.InvokeMismatchedBuilder(nameof(this.BuildMapObjectConverter), objectShape);
		}

		if (gathered.Serializable is { Count: > 0 })
		{
			throw new MessagePackSerializationException(PrepareInconsistentKeyMessage(objectShape.Type.FullName, gathered.PropertyAccessors, gathered.Serializable));
		}

		ArrayConstructorVisitorInputs<T> inputs = new(gathered.PropertyAccessors, gathered.ParameterMapping, gathered.UnusedDataPropertyAccess);
		if (objectShape.Constructor is not null)
		{
			return objectShape.Constructor.Accept(new ArrayConstructorConverterVisitor(this), inputs);
		}

		return ConverterResult.Ok(new ObjectArrayConverter<T>(inputs.GetJustAccessors(), gathered.UnusedDataPropertyAccess, null, objectShape.Properties, this.owner.SerializeDefaultValues));
	}

	private static string PrepareInconsistentKeyMessage<T>(string? typeName, List<(string Name, PropertyAccessors<T> Accessors)?>? propertyAccessors, List<SerializableProperty<T>> serializable)
	{
		StringBuilder builder = new();
		builder.Append($"The type {typeName} has fields/properties that are candidates for serialization but are inconsistently attributed with {nameof(KeyAttribute)}.\nMembers with the attribute: ");
		bool first = true;
		if (propertyAccessors is not null)
		{
			foreach ((string Name, PropertyAccessors<T> Accessors)? a in propertyAccessors)
			{
				if (a is not null)
				{
					if (!first)
					{
						builder.Append(", ");
					}

					first = false;
					builder.Append(a.Value.Name);
				}
			}
		}

		builder.Append("\nMembers without the attribute: ");
		first = true;
		foreach (SerializableProperty<T> p in serializable)
		{
			if (!first)
			{
				builder.Append(", ");
			}

			first = false;
			builder.Append(p.Name);
		}

		return builder.ToString();
	}

	/// <summary>
	/// Looks up a generated converter factory for <typeparamref name="T"/>.
	/// </summary>
	/// <typeparam name="T">The object type.</typeparam>
	/// <param name="factory">Receives the generated factory when one is available.</param>
	/// <returns><see langword="true"/> when a generated factory is available.</returns>
	/// <remarks>
	/// Factories for types in the compiling assembly are discovered lazily so unused shaped types can still be trimmed.
	/// Types from referenced assemblies are registered in <see cref="GeneratedObjectConverterRegistry"/>.
	/// </remarks>
	[UnconditionalSuppressMessage("Trimming", "IL2059", Justification = "Generated partial types register their converter factory from a static constructor that NativeAOT must run before lookup.")]
	private static bool TryGetGeneratedFactory<T>([NotNullWhen(true)] out IGeneratedObjectConverterFactory? factory)
	{
		RuntimeHelpers.RunClassConstructor(typeof(T).TypeHandle);
		if (GeneratedObjectConverterRegistry.TryGetFactory(typeof(T), out factory))
		{
			return true;
		}

		factory = null;
		return false;
	}

	/// <summary>
	/// Creates an object converter for a type that has no generated factory.
	/// </summary>
	/// <typeparam name="T">The object type.</typeparam>
	/// <param name="objectShape">The object shape.</param>
	/// <returns>The converter creation result.</returns>
	/// <remarks>
	/// This fallback uses closed generic method instantiation through reflection so <see cref="VisitObject{T}"/>
	/// does not statically reference both map and array converters. NativeAOT applications are expected to
	/// supply generated factories for every shaped user-defined type.
	/// </remarks>
	private ConverterResult CreateObjectConverterFallback<T>(IObjectTypeShape<T> objectShape)
	{
		if (!DynamicCodeSupported)
		{
			throw new NotSupportedException($"No generated MessagePack object converter factory was registered for '{typeof(T)}'. NativeAOT applications must compile with the Nerdbank.MessagePack source generator so each user-defined type roots only the map or array converter it needs.");
		}

		bool arrayEncoding = this.DetermineRuntimeArrayEncoding(objectShape);
		return (ConverterResult)this.InvokeMismatchedBuilder(arrayEncoding ? nameof(this.BuildArrayObjectConverter) : nameof(this.BuildMapObjectConverter), objectShape)!;
	}

	/// <summary>
	/// Invokes the other encoding builder when serializer settings disagree with the generated factory.
	/// </summary>
	/// <typeparam name="T">The object type.</typeparam>
	/// <param name="methodName">The builder method to invoke.</param>
	/// <param name="objectShape">The object shape.</param>
	/// <returns>The converter creation result.</returns>
	/// <remarks>
	/// Reflection is confined to a dynamic-code path so NativeAOT can trim the unused encoding.
	/// </remarks>
	[UnconditionalSuppressMessage("Trimming", "IL2060", Justification = "The mismatched encoding path is a reflection fallback used only when dynamic code is supported.")]
	[UnconditionalSuppressMessage("AOT", "IL3050", Justification = "The mismatched encoding path is a reflection fallback used only when dynamic code is supported.")]
	[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "The builder methods are public instance methods declared on this type.")]
	private object? InvokeMismatchedBuilder<T>(string methodName, IObjectTypeShape<T> objectShape)
	{
		if (!DynamicCodeSupported)
		{
			throw new NotSupportedException($"The generated MessagePack converter for '{typeof(T)}' does not match the serializer's current map/array encoding settings. Recompile with matching settings, or run on a runtime that supports dynamic code.");
		}

		MethodInfo method = typeof(StandardVisitor).GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public)!;
		return method.MakeGenericMethod(typeof(T)).Invoke(this, [objectShape]);
	}

	private bool DetermineRuntimeArrayEncoding<T>(IObjectTypeShape<T> objectShape)
	{
		if (objectShape.IsTupleType || this.owner.PerfOverSchemaStability)
		{
			return true;
		}

		if (this.owner.IgnoreKeyAttributes)
		{
			return false;
		}

		foreach (IPropertyShape property in objectShape.Properties)
		{
			foreach (KeyAttribute _ in property.AttributeProvider.GetCustomAttributes<KeyAttribute>(inherit: false))
			{
				return true;
			}
		}

		return false;
	}

	private bool TryGatherObjectMembers<T>(
		IObjectTypeShape<T> objectShape,
		out GatheredObjectMembers<T> gathered,
		out ConverterResult? failure)
	{
		failure = null;
		IConstructorShape? ctorShape = objectShape.Constructor;
		ConverterCache owner = this.owner;
		ConstructorParameterMapping? parameterMapping = ctorShape is not null ? new(ctorShape, property => owner.GetSerializedPropertyName(property.Name, property.AttributeProvider)) : null;
		Dictionary<string, IPropertyShape> serializedProperties = new(StringComparer.Ordinal);

		List<SerializableProperty<T>>? serializable = null;
		List<DeserializableProperty<T>>? deserializable = null;
		List<(string Name, PropertyAccessors<T> Accessors)?>? propertyAccessors = null;
		DirectPropertyAccess<T, UnusedDataPacket>? unusedDataPropertyAccess = null;
		int propertyIndex = -1;
		foreach (IPropertyShape property in objectShape.Properties)
		{
			if (property is IPropertyShape<T, UnusedDataPacket> unusedDataProperty)
			{
				if (unusedDataPropertyAccess is null)
				{
					unusedDataPropertyAccess = new DirectPropertyAccess<T, UnusedDataPacket>(unusedDataProperty.HasSetter ? unusedDataProperty.GetSetter() : null, unusedDataProperty.HasGetter ? unusedDataProperty.GetGetter() : null);
				}
				else
				{
					throw new MessagePackSerializationException($"The type {objectShape.Type.FullName} has multiple properties of type {typeof(UnusedDataPacket).FullName}. Only one such property is allowed.");
				}

				continue;
			}

			propertyIndex++;
			string propertyName = this.owner.GetSerializedPropertyName(property.Name, property.AttributeProvider);
			IParameterShape? matchingConstructorParameter = parameterMapping?.GetParameter(property);

			switch (property.Accept(this, matchingConstructorParameter))
			{
				case PropertyAccessors<T> accessors:
					KeyAttribute? keyAttribute = this.owner.IgnoreKeyAttributes ? null : property.AttributeProvider.GetCustomAttributes<KeyAttribute>(inherit: false).FirstOrDefault();
					if (keyAttribute is not null || this.owner.PerfOverSchemaStability || objectShape.IsTupleType)
					{
						propertyAccessors ??= new();
						int index = keyAttribute?.Index ?? propertyIndex;
						while (propertyAccessors.Count <= index)
						{
							propertyAccessors.Add(null);
						}

						propertyAccessors[index] = (propertyName, accessors);
					}
					else
					{
						if (serializedProperties.TryGetValue(propertyName, out IPropertyShape? previous))
						{
							throw new MessagePackSerializationException($"The type '{objectShape.Type.FullName}' maps properties '{previous.Name}' ({previous.PropertyType.Type.FullName}) and '{property.Name}' ({property.PropertyType.Type.FullName}) to the same serialized key '{propertyName}'. Use PropertyShapeAttribute to give the properties unique names, change the property naming policy, or write a custom converter.");
						}

						serializedProperties.Add(propertyName, property);
						serializable ??= new();
						deserializable ??= new();

						StringEncoding.GetEncodedStringBytes(propertyName, out ReadOnlyMemory<byte> utf8Bytes, out ReadOnlyMemory<byte> msgpackEncoded);
						if (accessors.MsgPackWriters is var (serialize, serializeAsync))
						{
							serializable.Add(new(propertyName, msgpackEncoded, serialize, serializeAsync, accessors.Converter, accessors.ShouldSerialize, property));
						}

						if (accessors.MsgPackReaders is var (deserialize, deserializeAsync))
						{
							deserializable.Add(new(property.Name, utf8Bytes, deserialize, deserializeAsync, accessors.Converter, property.Position));
						}
					}

					break;
				case ConverterResult converterFailure:
					if (converterFailure.TryPrepareFailPath(property, out ConverterResult? failureResult))
					{
						failure = failureResult;
						gathered = default;
						return false;
					}

					break;
			}
		}

		SpanDictionary<byte, DeserializableProperty<T>>? propertyReaders = deserializable?
			.ToSpanDictionary(
				p => p.PropertyNameUtf8,
				ByteSpanEqualityComparer.Ordinal);

		gathered = new GatheredObjectMembers<T>(
			serializable,
			propertyAccessors,
			unusedDataPropertyAccess,
			parameterMapping,
			new MapSerializableProperties<T>(serializable?.ToArray()),
			new MapDeserializableProperties<T>(propertyReaders));
		return true;
	}

	private readonly struct GatheredObjectMembers<T>(
		List<SerializableProperty<T>>? serializable,
		List<(string Name, PropertyAccessors<T> Accessors)?>? propertyAccessors,
		DirectPropertyAccess<T, UnusedDataPacket>? unusedDataPropertyAccess,
		ConstructorParameterMapping? parameterMapping,
		MapSerializableProperties<T> serializableMap,
		MapDeserializableProperties<T> deserializableMap)
	{
		public List<SerializableProperty<T>>? Serializable { get; } = serializable;

		public List<(string Name, PropertyAccessors<T> Accessors)?>? PropertyAccessors { get; } = propertyAccessors;

		public DirectPropertyAccess<T, UnusedDataPacket>? UnusedDataPropertyAccess { get; } = unusedDataPropertyAccess;

		public ConstructorParameterMapping? ParameterMapping { get; } = parameterMapping;

		public MapSerializableProperties<T> SerializableMap { get; } = serializableMap;

		public MapDeserializableProperties<T> DeserializableMap { get; } = deserializableMap;
	}

	/// <summary>
	/// Constructs map-encoding converters for constructors without referencing array converters.
	/// </summary>
	private sealed class MapConstructorConverterVisitor(StandardVisitor owner) : TypeShapeVisitor
	{
		/// <inheritdoc/>
		public override object? VisitConstructor<TDeclaringType, TArgumentState>(IConstructorShape<TDeclaringType, TArgumentState> constructorShape, object? state = null)
		{
			MapConstructorVisitorInputs<TDeclaringType> inputs = (MapConstructorVisitorInputs<TDeclaringType>)state!;
			if (constructorShape.Parameters.Count == 0)
			{
				return owner.VisitConstructor_MapHelperEmptyCtor(constructorShape, inputs, constructorShape.GetDefaultConstructor());
			}

			var spanDictContent = new KeyValuePair<ReadOnlyMemory<byte>, DeserializableProperty<TArgumentState>>[inputs.ParameterMapping.Parameters.Count];
			if (owner.VisitConstructor_TryPerParameterMap(
				constructorShape,
				inputs,
				(name, index, parameterResult) => spanDictContent[index] = new(name, (DeserializableProperty<TArgumentState>)parameterResult)) is { } failureResult)
			{
				return failureResult;
			}

			SpanDictionary<byte, DeserializableProperty<TArgumentState>> parameters = new(spanDictContent, ByteSpanEqualityComparer.Ordinal);
			return ConverterResult.Ok(new ObjectMapWithNonDefaultCtorConverter<TDeclaringType, TArgumentState>(
				inputs.Serializers,
				constructorShape.GetArgumentStateConstructor(),
				inputs.UnusedDataProperty,
				constructorShape.GetParameterizedConstructor(),
				new MapDeserializableProperties<TArgumentState>(parameters),
				constructorShape.Parameters,
				owner.owner.SerializeDefaultValues,
				owner.owner.DeserializeDefaultValues));
		}
	}

	/// <summary>
	/// Constructs array-encoding converters for constructors without referencing map converters.
	/// </summary>
	private sealed class ArrayConstructorConverterVisitor(StandardVisitor owner) : TypeShapeVisitor
	{
		/// <inheritdoc/>
		public override object? VisitConstructor<TDeclaringType, TArgumentState>(IConstructorShape<TDeclaringType, TArgumentState> constructorShape, object? state = null)
		{
			ArrayConstructorVisitorInputs<TDeclaringType> inputs = (ArrayConstructorVisitorInputs<TDeclaringType>)state!;
			if (constructorShape.Parameters.Count == 0)
			{
				return owner.VisitConstructor_ArrayHelperEmptyCtor(constructorShape, inputs, constructorShape.GetDefaultConstructor());
			}

			DeserializableProperty<TArgumentState>?[] parameters = new DeserializableProperty<TArgumentState>?[inputs.Properties.Count];
			if (owner.VisitConstructor_TryPerParameterArray(constructorShape, inputs, parameters) is { } failureResult)
			{
				return failureResult;
			}

			return ConverterResult.Ok(new ObjectArrayWithNonDefaultCtorConverter<TDeclaringType, TArgumentState>(
				inputs.GetJustAccessors(),
				inputs.UnusedDataProperty,
				constructorShape.GetArgumentStateConstructor(),
				constructorShape.GetParameterizedConstructor(),
				parameters,
				constructorShape.Parameters,
				owner.owner.SerializeDefaultValues,
				owner.owner.DeserializeDefaultValues));
		}
	}
}
