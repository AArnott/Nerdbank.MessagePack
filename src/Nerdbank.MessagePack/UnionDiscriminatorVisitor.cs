// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable DuckTyping // Experimental API

using System.Collections.Frozen;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text;
using Microsoft;
using PolyType.Utilities;

namespace Nerdbank.MessagePack;

/// <summary>
/// A <see cref="StandardVisitor"/> that honors <see cref="UnionDiscriminatorAttribute"/>.
/// NativeAOT constructs this type only when union discriminators are enabled, so trimmed apps keep <see cref="StandardVisitor"/>.
/// </summary>
internal sealed class UnionDiscriminatorVisitor : StandardVisitor
{
	/// <summary>
	/// The shape of the visit that is building a runtime union, so a concrete base joins the discriminator check.
	/// Nested visits save and restore this.
	/// </summary>
	private ITypeShape? runtimeUnionBaseShape;

	/// <summary>
	/// Initializes a new instance of the <see cref="UnionDiscriminatorVisitor"/> class.
	/// </summary>
	/// <param name="owner">The serializer that created this instance.</param>
	/// <param name="context">Context for a generation of a particular data model.</param>
	internal UnionDiscriminatorVisitor(ConverterCache owner, TypeGenerationContext context)
		: base(owner, context)
	{
	}

	/// <inheritdoc/>
	public override object? VisitObject<T>(IObjectTypeShape<T> objectShape, object? state = null)
	{
		using RuntimeUnionBaseScope unionBaseScope = new(this, objectShape);
		if (this.TryGetCustomOrPrimitiveConverter(objectShape, objectShape.AttributeProvider, out ConverterResult? customConverter))
		{
			return customConverter;
		}

		// Break up significant switch/if statements into local functions or methods to reduce the amount of time spent JITting whole code blocks that won't run.
		// Local functions do not escape the declaring method's generic context, so use private methods when generic context is not required.
		return NonPrimitiveObjectHelper();
		ConverterResult NonPrimitiveObjectHelper()
		{
			UnionDiscriminatorBinding? discriminator = null;
			if (Features.UnionDiscriminators)
			{
				discriminator = UnionDiscriminatorBinding.Create(objectShape, this.owner, this.GetMemberConverterOrThrow);
			}

			IConstructorShape? ctorShape = objectShape.Constructor;

			// Lambdas in this method must not capture `this`, lest converters that retain them keep this visitor and its serializer alive.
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
				if (Features.UnionDiscriminators)
				{
					if (discriminator?.Source is not null && ReferenceEquals(property, discriminator.Source))
					{
						continue;
					}
				}

				string propertyName = this.owner.GetSerializedPropertyName(property.Name, property.AttributeProvider);

				IParameterShape? matchingConstructorParameter = parameterMapping?.GetParameter(property);

				switch (property.Accept(this, matchingConstructorParameter))
				{
					case PropertyAccessors<T> accessors:
						KeyAttribute? keyAttribute = this.owner.IgnoreKeyAttributes ? null : property.AttributeProvider.GetCustomAttributes<KeyAttribute>(inherit: false).FirstOrDefault();
						if (keyAttribute is not null || this.owner.PerfOverSchemaStability || objectShape.IsTupleType)
						{
							UsesKeys();
							void UsesKeys()
							{
								propertyAccessors ??= new();
								int index = keyAttribute?.Index ?? propertyIndex;
								while (propertyAccessors.Count <= index)
								{
									propertyAccessors.Add(null);
								}

								propertyAccessors[index] = (propertyName, accessors);
							}
						}
						else
						{
							NoKeys();
							void NoKeys()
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
						}

						break;
					case ConverterResult failure:
						if (failure.TryPrepareFailPath(property, out ConverterResult? failureResult))
						{
							return failureResult;
						}

						break;
				}
			}

			if (Features.UnionDiscriminators)
			{
				if (discriminator?.KeyIndex is int discriminatorIndex)
				{
					propertyAccessors ??= new();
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
				}
			}

			UnionDiscriminatorBinding? mapDiscriminator = null;
			if (Features.UnionDiscriminators)
			{
				mapDiscriminator = discriminator?.KeyIndex is null ? discriminator : null;
			}

			ConverterResult converter;
			if (propertyAccessors is not null)
			{
				HasPropertyAccessors();
				void HasPropertyAccessors()
				{
					if (serializable is { Count: > 0 })
					{
						// Members with and without KeyAttribute have been detected as intended for serialization. These two worlds are incompatible.
						throw new MessagePackSerializationException(PrepareExceptionMessage());

						string PrepareExceptionMessage()
						{
							// Avoid use of Linq methods since it will lead to native code gen that closes generics over user types.
							StringBuilder builder = new();
							builder.Append($"The type {objectShape.Type.FullName} has fields/properties that are candidates for serialization but are inconsistently attributed with {nameof(KeyAttribute)}.\nMembers with the attribute: ");
							bool first = true;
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
					}

					ArrayConstructorVisitorInputs<T> inputs = new(propertyAccessors, parameterMapping, unusedDataPropertyAccess, discriminator);
					if (ctorShape is not null)
					{
						converter = (ConverterResult)ctorShape.Accept(this, inputs)!;
					}
					else if (Features.UnionDiscriminators)
					{
						converter = discriminator is not null
							? ConverterResult.Ok(new ObjectArrayDiscriminatorConverter<T>(inputs.GetJustAccessors(), unusedDataPropertyAccess, null, objectShape.Properties, this.owner.SerializeDefaultValues, discriminator))
							: ConverterResult.Ok(new ObjectArrayConverter<T>(inputs.GetJustAccessors(), unusedDataPropertyAccess, null, objectShape.Properties, this.owner.SerializeDefaultValues));
					}
					else
					{
						converter = ConverterResult.Ok(new ObjectArrayConverter<T>(inputs.GetJustAccessors(), unusedDataPropertyAccess, null, objectShape.Properties, this.owner.SerializeDefaultValues));
					}
				}
			}
			else
			{
				HasNoPropertyAccessors();
				void HasNoPropertyAccessors()
				{
					SpanDictionary<byte, DeserializableProperty<T>>? propertyReaders = deserializable?
						.ToSpanDictionary(
							p => p.PropertyNameUtf8,
							ByteSpanEqualityComparer.Ordinal);

					MapSerializableProperties<T> serializableMap = new(serializable?.ToArray());
					MapDeserializableProperties<T> deserializableMap = new(propertyReaders);
					if (ctorShape is not null)
					{
						MapConstructorVisitorInputs<T> inputs = new(serializableMap, deserializableMap, parameterMapping!, unusedDataPropertyAccess, mapDiscriminator);
						converter = (ConverterResult)ctorShape.Accept(this, inputs)!;
					}
					else
					{
						Func<T>? ctor = typeof(T) == typeof(object) ? (Func<T>)(object)new Func<object>(() => new object()) : null;
						if (Features.UnionDiscriminators)
						{
							converter = mapDiscriminator is not null
								? ConverterResult.Ok(new ObjectMapDiscriminatorConverter<T>(
									serializableMap,
									deserializableMap,
									unusedDataPropertyAccess,
									ctor,
									objectShape.Properties,
									this.owner.SerializeDefaultValues,
									mapDiscriminator))
								: ConverterResult.Ok(new ObjectMapConverter<T>(
									serializableMap,
									deserializableMap,
									unusedDataPropertyAccess,
									ctor,
									objectShape.Properties,
									this.owner.SerializeDefaultValues));
						}
						else
						{
							converter = ConverterResult.Ok(new ObjectMapConverter<T>(
								serializableMap,
								deserializableMap,
								unusedDataPropertyAccess,
								ctor,
								objectShape.Properties,
								this.owner.SerializeDefaultValues));
						}
					}
				}
			}

			// Test IsValueType before considering unions so that the native compiler
			// does not have to generate a SubTypes<T> for value types which will never be used.
			if (converter.Success && !typeof(T).IsValueType)
			{
				if (this.owner.TryGetDynamicUnion(objectShape.Type, out DerivedTypeUnion? union) && !union.Disabled)
				{
					converter = union switch
					{
						IDerivedTypeMapping mapping => this.CreateSubTypes(objectShape.Type, (MessagePackConverter<T>)converter.Value, mapping).MapResult(st => new UnionConverter<T>((MessagePackConverter<T>)converter.Value, st, owner.UseDiscriminatorObjects)),
						DerivedTypeDuckTyping duckTyping => this.CreateDuckTypingUnionConverter<T>(duckTyping, (MessagePackConverter<T>)converter.Value),
						_ => ConverterResult.Err(new NotSupportedException($"Unrecognized union type: {union.GetType().Name}")),
					};
				}
			}

			return converter;
		}
	}

	/// <inheritdoc/>
	public override object? VisitUnion<TUnion>(IUnionTypeShape<TUnion> unionShape, object? state = null)
	{
		using RuntimeUnionBaseScope unionBaseScope = new(this, unionShape.BaseType);
		if (unionShape.UnionKind == UnionTypeShapeKind.CSharpUnion &&
			this.TryGetCustomOrPrimitiveConverter(unionShape, unionShape.AttributeProvider, out ConverterResult? customConverter))
		{
			return customConverter;
		}

		ConverterResult baseTypeConverter = (ConverterResult)unionShape.BaseType.Accept(this)!;
		if (baseTypeConverter.TryPrepareFailPath("union base type", out ConverterResult? failureResult))
		{
			return failureResult;
		}

		if (baseTypeConverter.Value is UnionConverter<TUnion> or ShapeBasedUnionConverter<TUnion>)
		{
			// VisitObject already applied a runtime union for this base type.
			// That mapping replaces attributes. Returning the converter avoids wrapping it again.
			return baseTypeConverter;
		}

		// Runtime mapping overrides attributes.
		if (unionShape.BaseType is IObjectTypeShape<TUnion> { Type: Type baseType } && this.owner.TryGetDynamicUnion(baseType, out DerivedTypeUnion? union))
		{
			// Avoid capturing `this` in the lambda below, since it shares a closure with delegates that the converter retains.
			bool defaultUseDiscriminatorObjects = this.owner.UseDiscriminatorObjects;
			return union switch
			{
				{ Disabled: true } => baseTypeConverter,
				IDerivedTypeMapping mapping => this.CreateSubTypes(baseType, (MessagePackConverter<TUnion>)baseTypeConverter.Value, mapping).MapResult(st => new UnionConverter<TUnion>((MessagePackConverter<TUnion>)baseTypeConverter.Value, st, defaultUseDiscriminatorObjects)),
				DerivedTypeDuckTyping duckTyping => this.CreateDuckTypingUnionConverter(duckTyping, (MessagePackConverter<TUnion>)baseTypeConverter.Value),
				_ => ConverterResult.Err(new NotSupportedException($"Unrecognized union type: {union.GetType().Name}")),
			};
		}

		if (Features.UnionDiscriminators)
		{
			UnionDiscriminatorBinding.ValidateUnion(UnionCaseShapes(unionShape), this.owner, this.GetMemberConverterOrThrow);
		}

		IUnionTypeAliasProvider? aliasProvider = unionShape.UnionKind == UnionTypeShapeKind.CSharpUnion ? this.owner.UnionTypeAliasProvider : null;
		if (aliasProvider is UnionCaseMappingCollection mappings && mappings.ValidateUnionCases(unionShape) is VisitorError mappingError)
		{
			return ConverterResult.Err(mappingError);
		}

		Getter<TUnion, int> getUnionCaseIndex = unionShape.GetGetUnionCaseIndex();
		Dictionary<int, MessagePackConverter> deserializerByIntAlias = new(unionShape.UnionCases.Count);
		Dictionary<DerivedTypeIdentifier, Type> casesByAlias = [];
		List<(DerivedTypeIdentifier Alias, MessagePackConverter Converter, ITypeShape Shape)> serializers = new(unionShape.UnionCases.Count);
		UntaggedUnionCases? untaggedCases = unionShape.UnionKind == UnionTypeShapeKind.CSharpUnion
			? new(
				this.owner.PreserveReferences != ReferencePreservationMode.Off,
				(this.owner.DeserializeDefaultValues & DeserializeDefaultValuesPolicy.AllowNullValuesForNonNullableProperties) != 0)
			: null;
		foreach (IUnionCaseShape unionCase in unionShape.UnionCases)
		{
			CSharpUnionCase? unionCaseState = untaggedCases is not null ? new() : null;
			bool useTag = unionCase.IsTagSpecified || this.owner.PerfOverSchemaStability;
			DerivedTypeIdentifier? customAlias = aliasProvider?.GetAlias(unionShape, unionCase);
			DerivedTypeIdentifier alias = customAlias ?? (useTag ? new(unionCase.Tag) : new(unionCase.Name));
			if (alias.Type == DerivedTypeIdentifier.AliasType.None)
			{
				return ConverterResult.Err(new ArgumentException($"The alias for case '{unionCase.UnionCaseType.Type}' of union '{unionShape.Type}' must be initialized."));
			}

			ConverterResult caseConverter = (ConverterResult)unionCase.Accept(this, unionCaseState)!;
			if (caseConverter.TryPrepareFailPath(unionCase, out failureResult))
			{
				return failureResult;
			}

			if (customAlias is null && untaggedCases is not null &&
				(typeof(TUnion).IsValueType || this.owner.PreserveReferences == ReferencePreservationMode.Off || unionCase.UnionCaseType.Type.IsValueType))
			{
				try
				{
					untaggedCases.Add(unionCase.UnionCaseType, caseConverter.Value, unionCaseState!, unionCase.IsNullable);
				}
				catch (NotSupportedException ex)
				{
					return ConverterResult.Err(ex);
				}
			}

			// Preserve inferred read tags only for cases whose aliases have not been overridden.
			DerivedTypeIdentifier[] readAliases = customAlias is null && alias.Type == DerivedTypeIdentifier.AliasType.String
				? [alias, new(unionCase.Tag)]
				: [alias];
			foreach (DerivedTypeIdentifier readAlias in readAliases)
			{
				if (casesByAlias.TryGetValue(readAlias, out Type? previousCase))
				{
					string identifier = readAlias.Type == DerivedTypeIdentifier.AliasType.String
						? readAlias.StringAlias
						: readAlias.IntAlias.ToString(System.Globalization.CultureInfo.InvariantCulture);
					return ConverterResult.Err(new ArgumentException($"Duplicate alias '{identifier}' in union '{unionShape.Type}' for cases '{previousCase}' and '{unionCase.UnionCaseType.Type}'."));
				}

				casesByAlias.Add(readAlias, unionCase.UnionCaseType.Type);
				if (readAlias.Type == DerivedTypeIdentifier.AliasType.Integer)
				{
					deserializerByIntAlias.Add(readAlias.IntAlias, caseConverter.Value);
				}
			}

			serializers.Add((alias, caseConverter.Value, unionCase.UnionCaseType));
		}

		untaggedCases?.Complete();
		bool useDiscriminatorObjects = untaggedCases switch
		{
			{ HasArray: true } => true,
			{ HasMap: true } => false,
			_ => this.owner.UseDiscriminatorObjects,
		};

		SubTypes<TUnion> subTypes = new()
		{
			DeserializersByIntAlias = deserializerByIntAlias.ToFrozenDictionary(),
			DeserializersByStringAlias = serializers.Where(v => v.Alias.Type == DerivedTypeIdentifier.AliasType.String).ToSpanDictionary(
				p => p.Alias.Utf8Alias,
				p => p.Converter,
				ByteSpanEqualityComparer.Ordinal),
			Serializers = serializers.ToFrozenSet(),
			TryGetSerializer = (ref TUnion value) => getUnionCaseIndex(ref value) is int idx && idx >= 0 ? (serializers[idx].Alias, serializers[idx].Converter) : null,
		};

		return ConverterResult.Ok(new UnionConverter<TUnion>((MessagePackConverter<TUnion>)baseTypeConverter.Value, subTypes, useDiscriminatorObjects, untaggedCases));
	}

	/// <inheritdoc/>
	public override object? VisitConstructor<TDeclaringType, TArgumentState>(IConstructorShape<TDeclaringType, TArgumentState> constructorShape, object? state = null)
	{
		// Break up significant switch/if statements into local functions to reduce the amount of time spent JITting whole code blocks that won't run.
		return state switch
		{
			MapConstructorVisitorInputs<TDeclaringType> inputs => MapHelper(inputs),
			ArrayConstructorVisitorInputs<TDeclaringType> inputs => ArrayHelper(inputs),
			_ => throw new NotSupportedException("Unsupported state."),
		};

		// Use proper methods instead of local functions when we don't need TArgumentState
		// so that the JIT can reuse native code for reference types.
		object? MapHelper(MapConstructorVisitorInputs<TDeclaringType> inputs) => constructorShape.Parameters.Count == 0
			? this.VisitConstructor_MapHelperEmptyCtor(constructorShape, inputs, constructorShape.GetDefaultConstructor())
			: MapHelperNonEmptyCtor(inputs);

		object? ArrayHelper(ArrayConstructorVisitorInputs<TDeclaringType> inputs) => constructorShape.Parameters.Count == 0
			? this.VisitConstructor_ArrayHelperEmptyCtor(constructorShape, inputs, constructorShape.GetDefaultConstructor())
			: ArrayHelperNonEmptyCtor(inputs);

		object? MapHelperNonEmptyCtor(MapConstructorVisitorInputs<TDeclaringType> inputs)
		{
			var spanDictContent = new KeyValuePair<ReadOnlyMemory<byte>, DeserializableProperty<TArgumentState>>[inputs.ParameterMapping.Parameters.Count];
			if (this.VisitConstructor_TryPerParameterMap(
				constructorShape,
				inputs,
				(name, index, parameterResult) => spanDictContent[index] = new(name, (DeserializableProperty<TArgumentState>)parameterResult)) is { } failureResult)
			{
				return failureResult;
			}

			SpanDictionary<byte, DeserializableProperty<TArgumentState>> parameters = new(spanDictContent, ByteSpanEqualityComparer.Ordinal);

			if (Features.UnionDiscriminators)
			{
				if (inputs.Discriminator is not null)
				{
					return ConverterResult.Ok(new ObjectMapDiscriminatorWithNonDefaultCtorConverter<TDeclaringType, TArgumentState>(
						inputs.Serializers,
						constructorShape.GetArgumentStateConstructor(),
						inputs.UnusedDataProperty,
						constructorShape.GetParameterizedConstructor(),
						new MapDeserializableProperties<TArgumentState>(parameters),
						constructorShape.Parameters,
						this.owner.SerializeDefaultValues,
						this.owner.DeserializeDefaultValues,
						inputs.Discriminator));
				}
			}

			return ConverterResult.Ok(new ObjectMapWithNonDefaultCtorConverter<TDeclaringType, TArgumentState>(
				inputs.Serializers,
				constructorShape.GetArgumentStateConstructor(),
				inputs.UnusedDataProperty,
				constructorShape.GetParameterizedConstructor(),
				new MapDeserializableProperties<TArgumentState>(parameters),
				constructorShape.Parameters,
				this.owner.SerializeDefaultValues,
				this.owner.DeserializeDefaultValues));
		}

		object? ArrayHelperNonEmptyCtor(ArrayConstructorVisitorInputs<TDeclaringType> inputs)
		{
			DeserializableProperty<TArgumentState>?[] parameters = new DeserializableProperty<TArgumentState>?[inputs.Properties.Count];
			if (this.VisitConstructor_TryPerParameterArray(constructorShape, inputs, parameters) is { } failureResult)
			{
				return failureResult;
			}

			if (Features.UnionDiscriminators)
			{
				if (inputs.KeyedDiscriminator is not null)
				{
					return ConverterResult.Ok(new ObjectArrayDiscriminatorWithNonDefaultCtorConverter<TDeclaringType, TArgumentState>(
						inputs.GetJustAccessors(),
						inputs.UnusedDataProperty,
						constructorShape.GetArgumentStateConstructor(),
						constructorShape.GetParameterizedConstructor(),
						parameters,
						constructorShape.Parameters,
						this.owner.SerializeDefaultValues,
						this.owner.DeserializeDefaultValues,
						inputs.KeyedDiscriminator));
				}
			}

			return ConverterResult.Ok(new ObjectArrayWithNonDefaultCtorConverter<TDeclaringType, TArgumentState>(
				inputs.GetJustAccessors(),
				inputs.UnusedDataProperty,
				constructorShape.GetArgumentStateConstructor(),
				constructorShape.GetParameterizedConstructor(),
				parameters,
				constructorShape.Parameters,
				this.owner.SerializeDefaultValues,
				this.owner.DeserializeDefaultValues));
		}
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

	private object? VisitConstructor_ArrayHelperEmptyCtor<TDeclaringType>(IConstructorShape constructorShape, ArrayConstructorVisitorInputs<TDeclaringType> inputs, Func<TDeclaringType> defaultConstructor)
	{
		if (Features.UnionDiscriminators)
		{
			if (inputs.KeyedDiscriminator is not null)
			{
				return ConverterResult.Ok(new ObjectArrayDiscriminatorConverter<TDeclaringType>(inputs.GetJustAccessors(), inputs.UnusedDataProperty, defaultConstructor, constructorShape.DeclaringType.Properties, this.owner.SerializeDefaultValues, inputs.KeyedDiscriminator));
			}
		}

		return ConverterResult.Ok(new ObjectArrayConverter<TDeclaringType>(inputs.GetJustAccessors(), inputs.UnusedDataProperty, defaultConstructor, constructorShape.DeclaringType.Properties, this.owner.SerializeDefaultValues));
	}

	private object? VisitConstructor_MapHelperEmptyCtor<TDeclaringType>(IConstructorShape constructorShape, MapConstructorVisitorInputs<TDeclaringType> inputs, Func<TDeclaringType> defaultConstructor)
	{
		if (Features.UnionDiscriminators)
		{
			if (inputs.Discriminator is not null)
			{
				return ConverterResult.Ok(new ObjectMapDiscriminatorConverter<TDeclaringType>(
					inputs.Serializers,
					inputs.Deserializers,
					inputs.UnusedDataProperty,
					defaultConstructor,
					constructorShape.DeclaringType.Properties,
					this.owner.SerializeDefaultValues,
					inputs.Discriminator));
			}
		}

		return ConverterResult.Ok(new ObjectMapConverter<TDeclaringType>(
			inputs.Serializers,
			inputs.Deserializers,
			inputs.UnusedDataProperty,
			defaultConstructor,
			constructorShape.DeclaringType.Properties,
			this.owner.SerializeDefaultValues));
	}

	private Result<SubTypes<TBaseType>, VisitorError> CreateSubTypes<TBaseType>(Type baseType, MessagePackConverter<TBaseType> baseTypeConverter, IDerivedTypeMapping mapping)
	{
		if (mapping is DerivedTypeUnion { Disabled: true })
		{
			return SubTypes<TBaseType>.DisabledInstance;
		}

		IReadOnlyDictionary<DerivedTypeIdentifier, ITypeShape> derived = mapping.GetDerivedTypesMapping();

		// The concrete base is the shape being visited. The lambda that calls this method must not capture this visitor.
		if (Features.UnionDiscriminators)
		{
			if (this.runtimeUnionBaseShape is ITypeShape baseShape)
			{
				UnionDiscriminatorBinding.ValidateUnion(CasesIncludingBase(baseShape, derived.Values), this.owner, this.GetMemberConverterOrThrow);
			}
		}

		Dictionary<int, MessagePackConverter> deserializeByIntData = new();
		Dictionary<ReadOnlyMemory<byte>, MessagePackConverter> deserializeByUtf8Data = new();
		Dictionary<Type, (DerivedTypeIdentifier Alias, MessagePackConverter Converter, ITypeShape Shape)> serializerData = new();
		foreach (KeyValuePair<DerivedTypeIdentifier, ITypeShape> pair in derived)
		{
			DerivedTypeIdentifier alias = pair.Key;
			ITypeShape shape = pair.Value;

			// We don't want a reference-preserving converter here because that layer has already run
			// by the time our subtype converter is invoked.
			// And doubling up on it means values get serialized incorrectly.
			MessagePackConverter converter;
			if (shape.Type == baseType)
			{
				converter = baseTypeConverter;
			}
			else
			{
				ConverterResult subtypeConverter = this.GetConverterByAccept(shape);
				if (subtypeConverter.TryPrepareFailPath(pair.Value, out ConverterResult? failureResult))
				{
					return failureResult.Error!;
				}

				converter = ((IMessagePackConverterInternal)subtypeConverter.Value).UnwrapReferencePreservation();
			}

			switch (alias.Type)
			{
				case DerivedTypeIdentifier.AliasType.Integer:
					deserializeByIntData.Add(alias.IntAlias, converter);
					break;
				case DerivedTypeIdentifier.AliasType.String:
					deserializeByUtf8Data.Add(alias.Utf8Alias, converter);
					break;
				default:
					throw new NotImplementedException("Unspecified alias type.");
			}

			Verify.Operation(serializerData.TryAdd(shape.Type, (alias, converter, shape)), $"The type {baseType.FullName} has more than one subtype with a duplicate alias: {alias}.");
		}

		// Our runtime type checks must be done in an order that will select the most derived matching type.
		(DerivedTypeIdentifier Alias, MessagePackConverter Converter, ITypeShape Shape)[] sortedTypes = serializerData.Values.ToArray();
		Array.Sort(sortedTypes, (a, b) => DerivedTypeComparer.Default.Compare(a.Shape.Type, b.Shape.Type));

		return new SubTypes<TBaseType>
		{
			DeserializersByIntAlias = deserializeByIntData.ToFrozenDictionary(),
			DeserializersByStringAlias = new SpanDictionary<byte, MessagePackConverter>(deserializeByUtf8Data, ByteSpanEqualityComparer.Ordinal),
			Serializers = serializerData.Select(t => t.Value).ToFrozenSet(),
			TryGetSerializer = (ref TBaseType v) =>
			{
				if (v is null)
				{
					return null;
				}

				foreach ((DerivedTypeIdentifier Alias, MessagePackConverter Converter, ITypeShape Shape) pair in sortedTypes)
				{
					if (pair.Shape.Type.IsAssignableFrom(v.GetType()))
					{
						return (pair.Alias, pair.Converter);
					}
				}

				return null;
			},
		};
	}

	/// <summary>
	/// Returns a dictionary of <see cref="MessagePackConverter{T}"/> objects for each subtype, keyed by their alias.
	/// </summary>
	/// <param name="duckTyping">Information about the base type and derived types that distinguish objects between each type.</param>
	/// <param name="baseTypeConverter">The converter to use when serializing the base type itself.</param>
	/// <returns>A dictionary of <see cref="MessagePackConverter{T}"/> objects, keyed by the alias by which they will be identified in the data stream.</returns>
	private ConverterResult CreateDuckTypingUnionConverter<TBase>(DerivedTypeDuckTyping duckTyping, MessagePackConverter<TBase> baseTypeConverter)
	{
		if (this.owner.PerfOverSchemaStability)
		{
			return ConverterResult.Err(new NotSupportedException("Duck typing requires name-keyed maps, but PerfOverSchemaStability serializes objects as arrays."));
		}

		List<ITypeShape> discriminatorCases = new(duckTyping.DerivedShapes.Length + 1);
		if (duckTyping.BaseType is { IsAbstract: false, IsInterface: false })
		{
			discriminatorCases.Add(duckTyping.BaseShape);
		}

		foreach (ITypeShape derivedShape in duckTyping.DerivedShapes.Span)
		{
			discriminatorCases.Add(DuckTypingRequiredMembers.ObjectView(derivedShape));
		}

		if (Features.UnionDiscriminators)
		{
			UnionDiscriminatorBinding.ValidateUnion(discriminatorCases, this.owner, this.GetMemberConverterOrThrow);
		}

		// The concrete base uses the object converter already built for this visit. Accepting the base shape again would re-enter the union.
		Dictionary<Type, MessagePackConverter> convertersByType = new(duckTyping.DerivedShapes.Length + 1);
		if (duckTyping.BaseType is { IsAbstract: false, IsInterface: false })
		{
			convertersByType.Add(duckTyping.BaseType, baseTypeConverter);
		}

		foreach (ITypeShape shape in duckTyping.DerivedShapes.Span)
		{
			if (!typeof(TBase).IsAssignableFrom(shape.Type))
			{
				throw new ArgumentException($"Type '{shape.Type}' is not assignable to base type '{typeof(TBase)}'.", nameof(duckTyping));
			}

			// A derived case that declares its own hierarchy must serialize as that type's object, not as a tagged union.
			ConverterResult converter = this.GetConverterByAccept(DuckTypingRequiredMembers.ObjectView(shape));
			if (converter.TryPrepareFailPath(shape, out ConverterResult? failureResult))
			{
				return failureResult;
			}

			convertersByType.Add(shape.Type, converter.Value);
		}

		try
		{
			return ConverterResult.Ok(new ShapeBasedUnionConverter<TBase>(duckTyping, convertersByType, this.owner));
		}
		catch (Exception ex) when (ex is NotSupportedException or MessagePackSerializationException)
		{
			return ConverterResult.Err(ex);
		}
	}

	/// <summary>Gets a discriminator converter, honoring <see cref="MessagePackConverterAttribute"/> on the member.</summary>
	/// <param name="shape">The discriminator value type.</param>
	/// <param name="memberAttributes">The member attributes, or <see langword="null"/> when the discriminator is declared on the type.</param>
	/// <returns>The converter.</returns>
	private MessagePackConverter GetMemberConverterOrThrow(ITypeShape shape, IGenericCustomAttributeProvider? memberAttributes)
		=> memberAttributes is null
			? this.GetConverterOrThrow(shape)
			: this.GetConverterForMemberOrParameter(shape, memberAttributes).ValueOrThrow;

	/// <summary>
	/// Saves <see cref="runtimeUnionBaseShape"/> for a visit and restores it afterwards.
	/// </summary>
	private readonly struct RuntimeUnionBaseScope : IDisposable
	{
		private readonly UnionDiscriminatorVisitor visitor;
		private readonly ITypeShape? previous;

		internal RuntimeUnionBaseScope(UnionDiscriminatorVisitor visitor, ITypeShape baseShape)
		{
			this.visitor = visitor;
			this.previous = visitor.runtimeUnionBaseShape;
			visitor.runtimeUnionBaseShape = baseShape;
		}

		/// <inheritdoc/>
		public void Dispose() => this.visitor.runtimeUnionBaseShape = this.previous;
	}
}
