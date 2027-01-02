// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Nerdbank.MessagePack;

/// <content>
/// Union-discriminator converter construction.
/// These members are referenced from generated factories of types that declare <see cref="UnionDiscriminatorAttribute"/>
/// and from the JIT branch of <see cref="VisitObject{T}"/>. Plain factories and the NativeAOT branch of <see cref="VisitObject{T}"/> do not call them.
/// </content>
internal partial class StandardVisitor
{
	/// <summary>
	/// Builds a map converter that writes and checks the union discriminator declared by <typeparamref name="T"/>.
	/// </summary>
	/// <typeparam name="T">The object type.</typeparam>
	/// <param name="objectShape">The object shape.</param>
	/// <returns>The converter creation result.</returns>
	internal object? BuildMapUnionDiscriminatorObjectConverter<T>(IObjectTypeShape<T> objectShape)
	{
		if (UnionDiscriminatorBinding.Create(objectShape, this.owner, this.GetMemberConverterOrThrow) is not UnionDiscriminatorBinding discriminator)
		{
			return this.BuildMapObjectConverter(objectShape);
		}

		// A keyed discriminator requires the array layout. Map encoding cannot carry that index.
		if (discriminator.KeyIndex is not null)
		{
			throw CreateMissingEncodingException<T>(arrayEncoding: true);
		}

		if (!this.TryGatherObjectMembers(objectShape, out GatheredObjectMembers<T> gathered, out ConverterResult? failure))
		{
			return failure;
		}

		gathered = WithoutDiscriminatorMember(gathered, discriminator);

		UnionDiscriminatorBinding? mapDiscriminator = discriminator;
		if (objectShape.Constructor is not null)
		{
			MapConstructorVisitorInputs<T> inputs = mapDiscriminator is null
				? new MapConstructorVisitorInputs<T>(gathered.SerializableMap, gathered.DeserializableMap, gathered.ParameterMapping!, gathered.UnusedDataPropertyAccess)
				: new MapDiscriminatorConstructorVisitorInputs<T>(gathered.SerializableMap, gathered.DeserializableMap, gathered.ParameterMapping!, gathered.UnusedDataPropertyAccess, mapDiscriminator);
			return objectShape.Constructor.Accept(mapDiscriminator is null ? new MapConstructorConverterVisitor(this) : new MapDiscriminatorConstructorConverterVisitor(this), inputs);
		}

		Func<T>? ctor = typeof(T) == typeof(object) ? (Func<T>)(object)new Func<object>(() => new object()) : null;
		if (mapDiscriminator is null)
		{
			return ConverterResult.Ok(new ObjectMapConverter<T>(
				gathered.SerializableMap,
				gathered.DeserializableMap,
				gathered.UnusedDataPropertyAccess,
				ctor,
				objectShape.Properties,
				this.owner.SerializeDefaultValues));
		}

		return ConverterResult.Ok(new ObjectMapDiscriminatorConverter<T>(
			gathered.SerializableMap,
			gathered.DeserializableMap,
			gathered.UnusedDataPropertyAccess,
			ctor,
			objectShape.Properties,
			this.owner.SerializeDefaultValues,
			mapDiscriminator));
	}

	/// <summary>
	/// Builds an array converter that writes and checks the union discriminator declared by <typeparamref name="T"/>.
	/// </summary>
	/// <typeparam name="T">The object type.</typeparam>
	/// <param name="objectShape">The object shape.</param>
	/// <returns>The converter creation result.</returns>
	internal object? BuildArrayUnionDiscriminatorObjectConverter<T>(IObjectTypeShape<T> objectShape)
	{
		if (UnionDiscriminatorBinding.Create(objectShape, this.owner, this.GetMemberConverterOrThrow) is not UnionDiscriminatorBinding discriminator)
		{
			return this.BuildArrayObjectConverter(objectShape);
		}

		if (discriminator.KeyIndex is null)
		{
			return this.BuildMapUnionDiscriminatorObjectConverter(objectShape);
		}

		if (!this.TryGatherObjectMembers(objectShape, out GatheredObjectMembers<T> gathered, out ConverterResult? failure))
		{
			return failure;
		}

		gathered = WithoutDiscriminatorMember(gathered, discriminator);

		if (gathered.Serializable is { Count: > 0 })
		{
			throw new MessagePackSerializationException(PrepareInconsistentKeyMessage(objectShape.Type.FullName, gathered.PropertyAccessors, gathered.Serializable));
		}

		List<(string Name, PropertyAccessors<T> Accessors)?> propertyAccessors = gathered.PropertyAccessors ?? [];
		UnionDiscriminatorBinding? keyedDiscriminator = null;
		if (discriminator.KeyIndex is int discriminatorIndex)
		{
			while (propertyAccessors.Count <= discriminatorIndex)
			{
				propertyAccessors.Add(null);
			}

			if (propertyAccessors[discriminatorIndex] is not null)
			{
				throw new NotSupportedException($"Type '{typeof(T).FullName}' assigns union discriminator index {discriminatorIndex}, which is already used.");
			}

			// A null accessor keeps the index without a generic per-T discriminator class.
			propertyAccessors[discriminatorIndex] = (discriminator.Name, null!);
			keyedDiscriminator = discriminator;
		}

		ArrayConstructorVisitorInputs<T> inputs = keyedDiscriminator is null
			? new ArrayConstructorVisitorInputs<T>(propertyAccessors, gathered.ParameterMapping, gathered.UnusedDataPropertyAccess)
			: new ArrayDiscriminatorConstructorVisitorInputs<T>(propertyAccessors, gathered.ParameterMapping, gathered.UnusedDataPropertyAccess, keyedDiscriminator);
		if (objectShape.Constructor is not null)
		{
			return objectShape.Constructor.Accept(keyedDiscriminator is null ? new ArrayConstructorConverterVisitor(this) : new ArrayDiscriminatorConstructorConverterVisitor(this), inputs);
		}

		if (keyedDiscriminator is null)
		{
			return ConverterResult.Ok(new ObjectArrayConverter<T>(inputs.GetJustAccessors(), gathered.UnusedDataPropertyAccess, null, objectShape.Properties, this.owner.SerializeDefaultValues));
		}

		return ConverterResult.Ok(new ObjectArrayDiscriminatorConverter<T>(inputs.GetJustAccessors(), gathered.UnusedDataPropertyAccess, null, objectShape.Properties, this.owner.SerializeDefaultValues, keyedDiscriminator));
	}

	/// <summary>
	/// Removes a discriminator member from gathered object members so the discriminator converter writes it once.
	/// </summary>
	/// <typeparam name="T">The object type.</typeparam>
	/// <param name="gathered">The members gathered by the shared object path.</param>
	/// <param name="discriminator">The discriminator binding.</param>
	/// <returns>The gathered members without the discriminator member.</returns>
	private static GatheredObjectMembers<T> WithoutDiscriminatorMember<T>(GatheredObjectMembers<T> gathered, UnionDiscriminatorBinding discriminator)
	{
		if (discriminator.Source is not IPropertyShape source)
		{
			return gathered;
		}

		List<SerializableProperty<T>>? serializable = gathered.Serializable;
		if (serializable is not null)
		{
			serializable = serializable.Where(property => !ReferenceEquals(property.Shape, source)).ToList();
			if (serializable.Count == 0)
			{
				serializable = null;
			}
		}

		List<(string Name, PropertyAccessors<T> Accessors)?>? propertyAccessors = gathered.PropertyAccessors;
		if (propertyAccessors is not null && discriminator.KeyIndex is int discriminatorIndex && discriminatorIndex < propertyAccessors.Count)
		{
			// Keyed members can share a serialized name and still occupy different indexes.
			propertyAccessors[discriminatorIndex] = null;
		}

		MapDeserializableProperties<T> deserializableMap = gathered.DeserializableMap;
		if (deserializableMap.Readers is { } readers)
		{
			List<DeserializableProperty<T>> kept = [];
			readers.CopyValues(kept);
			kept.RemoveAll(property => string.Equals(property.Name, source.Name, StringComparison.Ordinal));
			SpanDictionary<byte, DeserializableProperty<T>>? propertyReaders = kept.Count == 0
				? null
				: kept.ToSpanDictionary(p => p.PropertyNameUtf8, ByteSpanEqualityComparer.Ordinal);
			deserializableMap = new MapDeserializableProperties<T>(propertyReaders);
		}

		return new GatheredObjectMembers<T>(
			serializable,
			propertyAccessors,
			gathered.UnusedDataPropertyAccess,
			gathered.ParameterMapping,
			new MapSerializableProperties<T>(serializable?.ToArray()),
			deserializableMap);
	}

	/// <summary>
	/// Returns whether <paramref name="objectShape"/> declares a union discriminator on the type or on a member.
	/// </summary>
	/// <typeparam name="T">The object type.</typeparam>
	/// <param name="objectShape">The object shape.</param>
	/// <returns><see langword="true"/> when the JIT path should build a discriminator converter.</returns>
	/// <remarks>
	/// Called only from the dynamic-code branch of <see cref="VisitObject{T}"/> so NativeAOT can trim the check.
	/// </remarks>
	private static bool DeclaresUnionDiscriminator<T>(IObjectTypeShape<T> objectShape)
	{
		if (objectShape.AttributeProvider.GetCustomAttribute<UnionDiscriminatorAttribute>() is not null)
		{
			return true;
		}

		foreach (IPropertyShape property in objectShape.Properties)
		{
			if (property.AttributeProvider.GetCustomAttribute<UnionDiscriminatorAttribute>() is not null)
			{
				return true;
			}
		}

		return false;
	}

	/// <summary>
	/// Gets the case shapes whose discriminators must agree.
	/// A concrete <see cref="UnionTypeShapeKind.TypeHierarchy"/> base is serialized with a nil alias and is not one of the declared cases.
	/// </summary>
	/// <param name="unionShape">The union shape.</param>
	/// <returns>The case shapes, including a concrete hierarchy base exactly once.</returns>
	private static List<ITypeShape> UnionCaseShapes(IUnionTypeShape unionShape)
	{
		bool includeBase = unionShape.UnionKind == UnionTypeShapeKind.TypeHierarchy
			&& unionShape.BaseType.Type is { IsAbstract: false, IsInterface: false };
		List<ITypeShape> cases = new(unionShape.UnionCases.Count + 1);
		if (includeBase)
		{
			cases.Add(unionShape.BaseType);
		}

		foreach (IUnionCaseShape unionCase in unionShape.UnionCases)
		{
			if (includeBase && unionCase.UnionCaseType.Type == unionShape.BaseType.Type)
			{
				continue;
			}

			cases.Add(unionCase.UnionCaseType);
		}

		return cases;
	}

	/// <summary>
	/// Adds a concrete base shape when the mapping does not already contain that type.
	/// An unregistered concrete base is still written with a nil alias.
	/// </summary>
	/// <param name="baseShape">The base type shape.</param>
	/// <param name="cases">The registered case shapes.</param>
	/// <returns>The shapes whose discriminators must agree.</returns>
	private static List<ITypeShape> CasesIncludingBase(ITypeShape baseShape, IEnumerable<ITypeShape> cases)
	{
		bool includeBase = baseShape.Type is { IsAbstract: false, IsInterface: false };
		if (includeBase)
		{
			foreach (ITypeShape shape in cases)
			{
				if (shape.Type == baseShape.Type)
				{
					includeBase = false;
					break;
				}
			}
		}

		List<ITypeShape> shapes = [];
		if (includeBase)
		{
			shapes.Add(baseShape);
		}

		shapes.AddRange(cases);
		return shapes;
	}

	/// <summary>
	/// Validates that union cases which declare a discriminator agree on its name, index, and values.
	/// </summary>
	/// <param name="caseShapes">The case shapes, including a concrete base when it is itself a case.</param>
	/// <remarks>
	/// Invoked only when <see cref="DynamicCodeSupport.IsSupported"/> is <see langword="true"/>, so NativeAOT trims the validator from applications that never take the JIT path.
	/// </remarks>
	private void ValidateUnionDiscriminators(IEnumerable<ITypeShape> caseShapes)
		=> UnionDiscriminatorBinding.ValidateUnion(caseShapes, this.owner, this.GetMemberConverterOrThrow);

	/// <summary>Gets a discriminator converter, honoring <see cref="MessagePackConverterAttribute"/> on the member.</summary>
	/// <param name="shape">The discriminator value type.</param>
	/// <param name="memberAttributes">The member attributes, or <see langword="null"/> when the discriminator is declared on the type.</param>
	/// <returns>The converter.</returns>
	private MessagePackConverter GetMemberConverterOrThrow(ITypeShape shape, IGenericCustomAttributeProvider? memberAttributes)
		=> memberAttributes is null
			? this.GetConverter(shape).ValueOrThrow
			: this.GetConverterForMemberOrParameter(shape, memberAttributes).ValueOrThrow;

	/// <summary>
	/// Saves <see cref="runtimeUnionBaseShape"/> for a visit and restores it afterwards.
	/// </summary>
	private readonly struct RuntimeUnionBaseScope : IDisposable
	{
		private readonly StandardVisitor visitor;
		private readonly ITypeShape? previous;

		/// <summary>
		/// Initializes a new instance of the <see cref="RuntimeUnionBaseScope"/> struct.
		/// </summary>
		/// <param name="visitor">The visitor whose base shape is saved.</param>
		/// <param name="baseShape">The object shape being visited.</param>
		internal RuntimeUnionBaseScope(StandardVisitor visitor, ITypeShape baseShape)
		{
			this.visitor = visitor;
			this.previous = visitor.runtimeUnionBaseShape;
			visitor.runtimeUnionBaseShape = baseShape;
		}

		/// <inheritdoc/>
		public void Dispose() => this.visitor.runtimeUnionBaseShape = this.previous;
	}

	/// <summary>
	/// Map constructor inputs that also carry a name-keyed union discriminator.
	/// </summary>
	/// <typeparam name="TDeclaringType">The declaring type.</typeparam>
	private sealed class MapDiscriminatorConstructorVisitorInputs<TDeclaringType>(
		MapSerializableProperties<TDeclaringType> serializers,
		MapDeserializableProperties<TDeclaringType> deserializers,
		ConstructorParameterMapping parameterMapping,
		DirectPropertyAccess<TDeclaringType, UnusedDataPacket>? unusedDataProperty,
		UnionDiscriminatorBinding discriminator) : MapConstructorVisitorInputs<TDeclaringType>(serializers, deserializers, parameterMapping, unusedDataProperty)
	{
		/// <summary>Gets the name-keyed union discriminator.</summary>
		internal UnionDiscriminatorBinding Discriminator { get; } = discriminator;
	}

	/// <summary>
	/// Array constructor inputs that also carry a keyed union discriminator.
	/// </summary>
	/// <typeparam name="TDeclaringType">The declaring type.</typeparam>
	private sealed class ArrayDiscriminatorConstructorVisitorInputs<TDeclaringType>(
		List<(string Name, PropertyAccessors<TDeclaringType> Accessors)?> properties,
		ConstructorParameterMapping? parameterMapping,
		DirectPropertyAccess<TDeclaringType, UnusedDataPacket>? unusedDataProperty,
		UnionDiscriminatorBinding keyedDiscriminator) : ArrayConstructorVisitorInputs<TDeclaringType>(properties, parameterMapping, unusedDataProperty)
	{
		/// <summary>Gets the keyed union discriminator.</summary>
		internal UnionDiscriminatorBinding KeyedDiscriminator { get; } = keyedDiscriminator;
	}

	/// <summary>
	/// Constructs map-encoding discriminator converters for constructors.
	/// </summary>
	private sealed class MapDiscriminatorConstructorConverterVisitor(StandardVisitor owner) : TypeShapeVisitor
	{
		/// <inheritdoc/>
		public override object? VisitConstructor<TDeclaringType, TArgumentState>(IConstructorShape<TDeclaringType, TArgumentState> constructorShape, object? state = null)
		{
			if (state is not MapDiscriminatorConstructorVisitorInputs<TDeclaringType> inputs)
			{
				return owner.VisitConstructor_MapHelperEmptyCtor(constructorShape, (MapConstructorVisitorInputs<TDeclaringType>)state!, constructorShape.GetDefaultConstructor());
			}

			if (constructorShape.Parameters.Count == 0)
			{
				return ConverterResult.Ok(new ObjectMapDiscriminatorConverter<TDeclaringType>(
					inputs.Serializers,
					inputs.Deserializers,
					inputs.UnusedDataProperty,
					constructorShape.GetDefaultConstructor(),
					constructorShape.DeclaringType.Properties,
					owner.owner.SerializeDefaultValues,
					inputs.Discriminator));
			}

			int parameterCount = 0;
			foreach ((IParameterShape parameter, IPropertyShape? _) in inputs.ParameterMapping.Parameters)
			{
				if (parameter.ParameterType.Type != typeof(UnusedDataPacket))
				{
					parameterCount++;
				}
			}

			var spanDictContent = new KeyValuePair<ReadOnlyMemory<byte>, DeserializableProperty<TArgumentState>>[parameterCount];
			if (owner.VisitConstructor_TryPerParameterMap(
				constructorShape,
				inputs,
				(name, index, parameterResult) => spanDictContent[index] = new(name, (DeserializableProperty<TArgumentState>)parameterResult)) is { } failureResult)
			{
				return failureResult;
			}

			SpanDictionary<byte, DeserializableProperty<TArgumentState>> parameters = new(spanDictContent, ByteSpanEqualityComparer.Ordinal);
			return ConverterResult.Ok(new ObjectMapDiscriminatorWithNonDefaultCtorConverter<TDeclaringType, TArgumentState>(
				inputs.Serializers,
				constructorShape.GetArgumentStateConstructor(),
				inputs.UnusedDataProperty,
				constructorShape.GetParameterizedConstructor(),
				new MapDeserializableProperties<TArgumentState>(parameters),
				constructorShape.Parameters,
				owner.owner.SerializeDefaultValues,
				owner.owner.DeserializeDefaultValues,
				inputs.Discriminator));
		}
	}

	/// <summary>
	/// Constructs array-encoding discriminator converters for constructors.
	/// </summary>
	private sealed class ArrayDiscriminatorConstructorConverterVisitor(StandardVisitor owner) : TypeShapeVisitor
	{
		/// <inheritdoc/>
		public override object? VisitConstructor<TDeclaringType, TArgumentState>(IConstructorShape<TDeclaringType, TArgumentState> constructorShape, object? state = null)
		{
			if (state is not ArrayDiscriminatorConstructorVisitorInputs<TDeclaringType> inputs)
			{
				return ConverterResult.Ok(new ObjectArrayConverter<TDeclaringType>(
					((ArrayConstructorVisitorInputs<TDeclaringType>)state!).GetJustAccessors(),
					((ArrayConstructorVisitorInputs<TDeclaringType>)state!).UnusedDataProperty,
					constructorShape.GetDefaultConstructor(),
					constructorShape.DeclaringType.Properties,
					owner.owner.SerializeDefaultValues));
			}

			if (constructorShape.Parameters.Count == 0)
			{
				return ConverterResult.Ok(new ObjectArrayDiscriminatorConverter<TDeclaringType>(
					inputs.GetJustAccessors(),
					inputs.UnusedDataProperty,
					constructorShape.GetDefaultConstructor(),
					constructorShape.DeclaringType.Properties,
					owner.owner.SerializeDefaultValues,
					inputs.KeyedDiscriminator));
			}

			DeserializableProperty<TArgumentState>?[] parameters = new DeserializableProperty<TArgumentState>?[inputs.Properties.Count];
			if (owner.VisitConstructor_TryPerParameterArray(constructorShape, inputs, parameters) is { } failureResult)
			{
				return failureResult;
			}

			return ConverterResult.Ok(new ObjectArrayDiscriminatorWithNonDefaultCtorConverter<TDeclaringType, TArgumentState>(
				inputs.GetJustAccessors(),
				inputs.UnusedDataProperty,
				constructorShape.GetArgumentStateConstructor(),
				constructorShape.GetParameterizedConstructor(),
				parameters,
				constructorShape.Parameters,
				owner.owner.SerializeDefaultValues,
				owner.owner.DeserializeDefaultValues,
				inputs.KeyedDiscriminator));
		}
	}
}
