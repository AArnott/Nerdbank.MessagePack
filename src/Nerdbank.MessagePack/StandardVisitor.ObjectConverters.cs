// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text;
using PolyType.Utilities;

namespace Nerdbank.MessagePack;

/// <content>
/// Encoding-specific object converter construction used by generated factories.
/// </content>
internal partial class StandardVisitor
{
	/// <summary>
	/// Caches generated catalogs discovered from loaded assemblies.
	/// </summary>
	private static readonly ConcurrentDictionary<Assembly, IGeneratedObjectConverterCatalog?> CatalogsByAssembly = new();

	/// <summary>
	/// Gets a value indicating whether reflection-based generic instantiation is available.
	/// </summary>
	private static bool DynamicCodeSupported => DynamicCodeSupport.IsSupported;

	/// <inheritdoc/>
	public object? BuildMapObjectConverter<T>(IObjectTypeShape<T> objectShape)
	{
		if (!this.TryGatherObjectMembers(objectShape, out GatheredObjectMembers<T> gathered, out ConverterResult? failure))
		{
			return failure;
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
	public bool UseArrayEncoding<T>(IObjectTypeShape<T> objectShape) => this.DetermineRuntimeArrayEncoding(objectShape);

	/// <inheritdoc/>
	public object? BuildArrayObjectConverter<T>(IObjectTypeShape<T> objectShape)
	{
		if (!this.TryGatherObjectMembers(objectShape, out GatheredObjectMembers<T> gathered, out ConverterResult? failure))
		{
			return failure;
		}

		List<(string Name, PropertyAccessors<T> Accessors)?> propertyAccessors = gathered.PropertyAccessors ?? [];
		if (gathered.Serializable is { Count: > 0 })
		{
			throw new MessagePackSerializationException(PrepareInconsistentKeyMessage(objectShape.Type.FullName, propertyAccessors, gathered.Serializable));
		}

		ArrayConstructorVisitorInputs<T> inputs = new(propertyAccessors, gathered.ParameterMapping, gathered.UnusedDataPropertyAccess);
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
	/// <param name="objectShape">The object shape being visited.</param>
	/// <param name="arrayEncoding"><see langword="true"/> to look up the array factory; otherwise the map factory.</param>
	/// <param name="factory">Receives the generated factory when one is available.</param>
	/// <returns><see langword="true"/> when a generated factory is available.</returns>
	/// <remarks>
	/// Catalogs live in a dedicated generated type and are queried only when serialization
	/// actually constructs a converter. That keeps touching a shaped type, or even retrieving
	/// its PolyType shape, from loading this assembly.
	/// </remarks>
	private static bool TryGetGeneratedFactory<T>(IObjectTypeShape<T> objectShape, bool arrayEncoding, [NotNullWhen(true)] out IGeneratedObjectConverterFactory? factory)
	{
		if (GeneratedObjectConverterFacts.TryGetPreservedFactory<T>(arrayEncoding, out factory))
		{
			return true;
		}

		if (GeneratedObjectConverterFacts.TryCreateFactoryFromAssociatedShape(objectShape) is IGeneratedObjectConverterFactory associated)
		{
			GeneratedObjectConverterCache<T>.Register(associated);
			ObjectEncoding associatedRequested = arrayEncoding ? ObjectEncoding.Array : ObjectEncoding.Map;
			if ((associated.Encodings & associatedRequested) != 0)
			{
				factory = associated;
				return true;
			}
		}

		// Nested factories can be discovered reflectively when the JIT has preserved them.
		if (TryGetNestedFactoryJit<T>(arrayEncoding, out factory))
		{
			return true;
		}

		// Catalog lookup is limited to dynamic-code runtimes. The generic catalog method
		// statically references every generated factory, so NativeAOT must not call it.
		if (DynamicCodeSupported)
		{
			if (TryGetFactoryFromCatalog<T>(objectShape.Provider as IGeneratedObjectConverterCatalog, arrayEncoding, out factory))
			{
				return true;
			}

			if (TryGetFactoryFromCatalog<T>(GetCatalog(typeof(T).Assembly), arrayEncoding, out factory))
			{
				return true;
			}

			if (TryGetFactoryFromCatalog(GetCatalog(typeof(T).Assembly), typeof(T), arrayEncoding, out factory))
			{
				return true;
			}

			foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				if (TryGetFactoryFromCatalog(GetCatalog(assembly), typeof(T), arrayEncoding, out factory))
				{
					return true;
				}
			}
		}

		factory = null;
		return false;
	}

	/// <summary>
	/// Returns whether <typeparamref name="T"/> has any v2-generated map or array factory.
	/// </summary>
	/// <typeparam name="T">The object type.</typeparam>
	/// <param name="objectShape">The object shape being visited.</param>
	/// <returns><see langword="true"/> when at least one generated factory exists.</returns>
	private static bool HasAnyGeneratedFactory<T>(IObjectTypeShape<T> objectShape)
	{
		if (GeneratedObjectConverterFacts.HasGeneratedFactory<T>())
		{
			return true;
		}

		if (TryGetGeneratedFactory(objectShape, arrayEncoding: false, out _) ||
			TryGetGeneratedFactory(objectShape, arrayEncoding: true, out _))
		{
			return true;
		}

		return false;
	}

	/// <summary>
	/// Creates the exception thrown when a v2-generated type is missing the requested encoding factory.
	/// </summary>
	/// <typeparam name="T">The object type.</typeparam>
	/// <param name="arrayEncoding"><see langword="true"/> when array encoding was requested.</param>
	/// <returns>The exception to throw.</returns>
	private static NotSupportedException CreateMissingEncodingException<T>(bool arrayEncoding)
	{
		string requested = arrayEncoding ? nameof(ObjectEncoding.Array) : nameof(ObjectEncoding.Map);
		return new NotSupportedException(
			$"No generated MessagePack {requested} converter factory was registered for '{typeof(T)}'. Apply [MessagePackObjectEncoding(ObjectEncoding.{requested})] or [MessagePackObjectEncoding(ObjectEncoding.Both)] to the type, its witness, or the assembly, and recompile.");
	}

	/// <summary>
	/// Looks up a converter factory nested on <typeparamref name="T"/>.
	/// </summary>
	/// <typeparam name="T">The object type.</typeparam>
	/// <param name="arrayEncoding"><see langword="true"/> to look up the array factory; otherwise the map factory.</param>
	/// <param name="factory">Receives the nested factory when one is generated.</param>
	/// <returns><see langword="true"/> when a nested factory is found.</returns>
	/// <remarks>
	/// The nested type is discovered only when serialization constructs a converter for
	/// <typeparamref name="T"/>. Unused shaped types therefore stay trimmable, and merely
	/// touching <typeparamref name="T"/> does not load this assembly.
	/// </remarks>
	[UnconditionalSuppressMessage("Trimming", "IL2090", Justification = "NativeAOT preserves nested factories through PreserveObjectFactory<T>() or another DAM-annotated entry point before this lookup runs.")]
	[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Nested factory lookup only succeeds when the declaring type's nested members were preserved.")]
	[UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "Nested factory lookup only succeeds when the declaring type's nested members were preserved.")]
	[UnconditionalSuppressMessage("Trimming", "IL2067", Justification = "Nested factory lookup only succeeds when the declaring type's nested members were preserved.")]
	[UnconditionalSuppressMessage("Trimming", "IL2087", Justification = "Nested factory lookup only succeeds when the declaring type's nested members were preserved.")]
	private static bool TryGetNestedFactoryJit<T>(bool arrayEncoding, [NotNullWhen(true)] out IGeneratedObjectConverterFactory? factory)
	{
		if (GeneratedObjectConverterFacts.TryCreateNestedFactory(typeof(T)) is IGeneratedObjectConverterFactory nestedFactory)
		{
			GeneratedObjectConverterFacts.RememberFactory(typeof(T), nestedFactory);
			ObjectEncoding requested = arrayEncoding ? ObjectEncoding.Array : ObjectEncoding.Map;
			if ((nestedFactory.Encodings & requested) != 0)
			{
				factory = nestedFactory;
				return true;
			}
		}

		factory = null;
		return false;
	}

	/// <summary>
	/// Looks up a factory in a catalog using the trim-friendly generic entry point.
	/// </summary>
	/// <typeparam name="T">The data type.</typeparam>
	/// <param name="catalog">The catalog to query.</param>
	/// <param name="arrayEncoding"><see langword="true"/> to look up the array factory; otherwise the map factory.</param>
	/// <param name="factory">Receives the factory when found.</param>
	/// <returns><see langword="true"/> when a factory is found.</returns>
	private static bool TryGetFactoryFromCatalog<T>(IGeneratedObjectConverterCatalog? catalog, bool arrayEncoding, [NotNullWhen(true)] out IGeneratedObjectConverterFactory? factory)
	{
		if (catalog is not null && catalog.TryGetFactory<T>(arrayEncoding, out factory))
		{
			GeneratedObjectConverterFacts.RememberFactory(typeof(T), factory);
			return true;
		}

		factory = null;
		return false;
	}

	/// <summary>
	/// Looks up a factory in a catalog when one is available.
	/// </summary>
	/// <param name="catalog">The catalog to query.</param>
	/// <param name="dataType">The data type.</param>
	/// <param name="arrayEncoding"><see langword="true"/> to look up the array factory; otherwise the map factory.</param>
	/// <param name="factory">Receives the factory when found.</param>
	/// <returns><see langword="true"/> when a factory is found.</returns>
	private static bool TryGetFactoryFromCatalog(IGeneratedObjectConverterCatalog? catalog, Type dataType, bool arrayEncoding, [NotNullWhen(true)] out IGeneratedObjectConverterFactory? factory)
	{
		if (catalog is not null && catalog.TryGetFactory(dataType, arrayEncoding, out factory))
		{
			GeneratedObjectConverterFacts.RememberFactory(dataType, factory);
			return true;
		}

		factory = null;
		return false;
	}

	/// <summary>
	/// Gets the assembly-specific generated type name used by the object converter generator.
	/// </summary>
	/// <param name="assembly">The assembly that owns the generated type.</param>
	/// <param name="baseName">The generated type name without the assembly suffix.</param>
	/// <returns>The fully qualified generated type name.</returns>
	private static string GetGeneratedTypeName(Assembly assembly, string baseName)
	{
		string name = assembly.GetName().Name ?? "AnonAssembly";
		StringBuilder builder = new(name.Length);
		foreach (char c in name)
		{
			builder.Append(char.IsLetterOrDigit(c) ? c : '_');
		}

		return "Nerdbank.MessagePack.Generated." + baseName + "_" + builder;
	}

	/// <summary>
	/// Gets the generated converter catalog for <paramref name="assembly"/>, if that assembly has one.
	/// </summary>
	/// <param name="assembly">The assembly to inspect.</param>
	/// <returns>The catalog, or <see langword="null"/> when the assembly has no generated catalog.</returns>
	[UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The generated catalog is already rooted when serialization uses generated shapes from that assembly.")]
	[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "The generated catalog type and its Instance field are emitted by this library's source generator.")]
	[UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "The generated catalog type and its Instance field are emitted by this library's source generator.")]
	private static IGeneratedObjectConverterCatalog? GetCatalog(Assembly assembly)
	{
		if (assembly.IsDynamic)
		{
			return null;
		}

		return CatalogsByAssembly.GetOrAdd(assembly, static asm =>
		{
			Type? catalogType = asm.GetType(GetGeneratedTypeName(asm, "ObjectConverterCatalog"), throwOnError: false);
			if (catalogType is null)
			{
				return null;
			}

			object? catalog = catalogType.GetField("Instance", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
			return catalog as IGeneratedObjectConverterCatalog;
		});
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
			throw new NotSupportedException($"No generated MessagePack object converter factory was registered for '{typeof(T)}'. NativeAOT applications must compile with the Nerdbank.MessagePack source generator and call a generic Serialize, Deserialize, or GetConverter overload so the nested factory is preserved. Non-generic APIs such as SerializeObject and GetConverter(ITypeShape) cannot preserve that factory.");
		}

		bool arrayEncoding = this.DetermineRuntimeArrayEncoding(objectShape);
		return (ConverterResult)this.InvokeMismatchedBuilder(arrayEncoding ? nameof(this.BuildArrayObjectConverter) : nameof(this.BuildMapObjectConverter), objectShape)!;
	}

	/// <summary>
	/// Invokes a map or array builder through reflection for a type that has no v2-generated factory.
	/// </summary>
	/// <typeparam name="T">The object type.</typeparam>
	/// <param name="methodName">The builder method to invoke.</param>
	/// <param name="objectShape">The object shape.</param>
	/// <returns>The converter creation result.</returns>
	/// <remarks>
	/// Reflection is confined to a dynamic-code path so NativeAOT can trim the unused encoding.
	/// Types compiled against a library version that did not generate factories keep this JIT fallback.
	/// </remarks>
	[UnconditionalSuppressMessage("Trimming", "IL2060", Justification = "The ungenerated-type path is a reflection fallback used only when dynamic code is supported.")]
	[UnconditionalSuppressMessage("AOT", "IL3050", Justification = "The ungenerated-type path is a reflection fallback used only when dynamic code is supported.")]
	[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "The builder methods are public instance methods declared on this type.")]
	private object? InvokeMismatchedBuilder<T>(string methodName, IObjectTypeShape<T> objectShape)
	{
		if (!DynamicCodeSupported)
		{
			throw new NotSupportedException($"No generated MessagePack object converter factory was registered for '{typeof(T)}'. NativeAOT applications must compile with the Nerdbank.MessagePack source generator and call a generic Serialize, Deserialize, or GetConverter overload so the nested factory is preserved. Non-generic APIs such as SerializeObject and GetConverter(ITypeShape) cannot preserve that factory.");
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
	/// JIT-only lookup of generated encoding metadata.
	/// </summary>
	/// <remarks>
	/// This type is referenced only from the dynamic-code branch of <see cref="VisitObject{T}"/>
	/// so NativeAOT can trim the lookup, its reflection cache, and the generated encoding tables.
	/// </remarks>
	private static class JitGeneratedEncodingLookup
	{
		/// <summary>
		/// Caches generated encoding tables discovered from loaded assemblies.
		/// </summary>
		private static readonly ConcurrentDictionary<Assembly, MethodInfo?> EncodingTablesByAssembly = new();

		/// <summary>
		/// Synchronizes JIT encoding metadata caches.
		/// </summary>
		private static readonly object CacheLock = new();

		/// <summary>
		/// Caches compiled encodings discovered for a data type and shape provider.
		/// </summary>
		private static Dictionary<(Type DataType, Type? ProviderType), ObjectEncoding>? compiledEncodingsByType;

		/// <summary>
		/// The current thread's object-converter visit depth.
		/// </summary>
		[ThreadStatic]
		private static int objectVisitDepth;

		/// <summary>
		/// Gets a value indicating whether encoding metadata caches are enabled.
		/// </summary>
		/// <remarks>
		/// Caching stays off during the first object-converter graph so process cold start
		/// does not JIT dictionary caches. Later converter reconstructions reuse the caches.
		/// </remarks>
		private static bool cachingEnabled;

		/// <summary>
		/// Records the start of an object converter visit.
		/// </summary>
		internal static void EnterObjectVisit() => objectVisitDepth++;

		/// <summary>
		/// Records the end of an object converter visit and enables metadata caches after the root visit.
		/// </summary>
		internal static void ExitObjectVisit()
		{
			if (--objectVisitDepth == 0)
			{
				cachingEnabled = true;
			}
		}

		/// <summary>
		/// Throws when a v2-generated type does not support the encoding requested by the serializer.
		/// </summary>
		/// <typeparam name="T">The object type.</typeparam>
		/// <param name="objectShape">The object shape being visited.</param>
		/// <param name="arrayEncoding"><see langword="true"/> when array encoding was requested.</param>
		/// <remarks>
		/// The common path reads <see cref="GeneratedMessagePackObjectEncodingAttribute"/> from the data type.
		/// Generated encoding tables are consulted for types that cannot host that attribute, including
		/// external types shaped by a witness in another assembly.
		/// </remarks>
		internal static void ThrowIfRequestedEncodingUnsupported<T>(IObjectTypeShape<T> objectShape, bool arrayEncoding)
		{
			ObjectEncoding requested = arrayEncoding ? ObjectEncoding.Array : ObjectEncoding.Map;
			Type? providerType = objectShape.Provider?.GetType();
			Assembly? providerAssembly = providerType?.Assembly;
			ObjectEncoding compiled = GetOrAddCompiledEncodings<T>(providerType, providerAssembly);
			if (compiled != ObjectEncoding.Default && (compiled & requested) == 0)
			{
				compiled |= GetEncodingsFromOtherAssemblies(typeof(T), providerAssembly);
				if ((compiled & requested) == 0)
				{
					throw CreateMissingEncodingException<T>(arrayEncoding);
				}
			}
		}

		/// <summary>
		/// Gets cached compiled encodings for <typeparamref name="T"/>.
		/// </summary>
		/// <typeparam name="T">The object type.</typeparam>
		/// <param name="providerType">The shape provider type, if any.</param>
		/// <param name="providerAssembly">The shape provider assembly, if any.</param>
		/// <returns>The compiled encodings, or <see cref="ObjectEncoding.Default"/> when the type has no v2 metadata.</returns>
		private static ObjectEncoding GetOrAddCompiledEncodings<T>(Type? providerType, Assembly? providerAssembly)
		{
			(Type DataType, Type? ProviderType) cacheKey = (typeof(T), providerType);
			if (cachingEnabled)
			{
				lock (CacheLock)
				{
					if (compiledEncodingsByType is not null && compiledEncodingsByType.TryGetValue(cacheKey, out ObjectEncoding cached))
					{
						return cached;
					}
				}
			}

			ObjectEncoding compiled = ReadCompiledEncodings<T>(providerAssembly);
			if (cachingEnabled && !IsCollectible(typeof(T)) && (providerType is null || !IsCollectible(providerType)))
			{
				lock (CacheLock)
				{
					compiledEncodingsByType ??= new();
					compiledEncodingsByType[cacheKey] = compiled;
				}
			}

			return compiled;
		}

		/// <summary>
		/// Reads the encodings compiled for <typeparamref name="T"/>.
		/// </summary>
		/// <typeparam name="T">The object type.</typeparam>
		/// <param name="providerAssembly">The shape provider assembly, if any.</param>
		/// <returns>The compiled encodings, or <see cref="ObjectEncoding.Default"/> when the type has no v2 metadata.</returns>
		private static ObjectEncoding ReadCompiledEncodings<T>(Assembly? providerAssembly)
		{
			ObjectEncoding compiled = ReadGeneratedEncodings(typeof(T));
			if (TryGetGeneratedEncodings(typeof(T).Assembly, typeof(T), out ObjectEncoding typeAssemblyEncodings))
			{
				compiled |= typeAssemblyEncodings;
			}

			if (providerAssembly is not null &&
				providerAssembly != typeof(T).Assembly &&
				TryGetGeneratedEncodings(providerAssembly, typeof(T), out ObjectEncoding providerAssemblyEncodings))
			{
				compiled |= providerAssemblyEncodings;
			}

			return compiled;
		}

		/// <summary>
		/// Reads the generator-emitted compiled encoding attribute from <paramref name="type"/>.
		/// </summary>
		/// <param name="type">The data type.</param>
		/// <returns>The compiled encodings, or <see cref="ObjectEncoding.Default"/>.</returns>
		private static ObjectEncoding ReadGeneratedEncodings(Type type)
		{
			ObjectEncoding encodings = ReadGeneratedEncodingsFromType(type);
			if (encodings != ObjectEncoding.Default)
			{
				return encodings;
			}

			if (type.IsGenericType && !type.IsGenericTypeDefinition)
			{
				return ReadGeneratedEncodingsFromType(type.GetGenericTypeDefinition());
			}

			return ObjectEncoding.Default;
		}

		/// <summary>
		/// Reads the generator-emitted compiled encoding attribute declared on <paramref name="type"/>.
		/// </summary>
		/// <param name="type">The type to inspect.</param>
		/// <returns>The compiled encodings, or <see cref="ObjectEncoding.Default"/>.</returns>
		private static ObjectEncoding ReadGeneratedEncodingsFromType(Type type)
		{
			foreach (GeneratedMessagePackObjectEncodingAttribute attribute in type.GetCustomAttributes(typeof(GeneratedMessagePackObjectEncodingAttribute), inherit: false))
			{
				if (attribute.Encoding is ObjectEncoding.Map or ObjectEncoding.Array or ObjectEncoding.Both)
				{
					return attribute.Encoding;
				}
			}

			return ObjectEncoding.Default;
		}

		/// <summary>
		/// Unions compiled encodings for <paramref name="dataType"/> from other loaded assemblies.
		/// </summary>
		/// <param name="dataType">The data type.</param>
		/// <param name="providerAssembly">The shape provider assembly, if any.</param>
		/// <returns>The encodings discovered in other assemblies.</returns>
		private static ObjectEncoding GetEncodingsFromOtherAssemblies(Type dataType, Assembly? providerAssembly)
		{
			ObjectEncoding combined = 0;
			foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				if (assembly == dataType.Assembly || assembly == providerAssembly || IsFrameworkAssembly(assembly))
				{
					continue;
				}

				if (TryGetGeneratedEncodings(assembly, dataType, out ObjectEncoding found))
				{
					combined |= found;
				}
			}

			return combined;
		}

		/// <summary>
		/// Looks up compiled encodings for <paramref name="dataType"/> in one assembly.
		/// </summary>
		/// <param name="assembly">The assembly to inspect.</param>
		/// <param name="dataType">The data type.</param>
		/// <param name="encodings">Receives the compiled encodings when the assembly has them.</param>
		/// <returns><see langword="true"/> when the assembly compiled encodings for the type.</returns>
		[UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "JIT encoding lookup runs only when dynamic code is supported.")]
		[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "The generated encoding table is emitted by this library's source generator.")]
		[UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "The generated encoding table is emitted by this library's source generator.")]
		private static bool TryGetGeneratedEncodings(Assembly assembly, Type dataType, out ObjectEncoding encodings)
		{
			encodings = default;
			if (assembly.IsDynamic)
			{
				return false;
			}

			MethodInfo? tryGet = GetEncodingTableMethod(assembly);
			if (tryGet is null)
			{
				return false;
			}

			object?[] args = [dataType, null];
			if (tryGet.Invoke(null, args) is true)
			{
				encodings = (ObjectEncoding)args[1]!;
				return true;
			}

			return false;
		}

		/// <summary>
		/// Gets the generated encoding-table lookup method for <paramref name="assembly"/>, if one exists.
		/// </summary>
		/// <param name="assembly">The assembly to inspect.</param>
		/// <returns>The lookup method, or <see langword="null"/> when the assembly has no encoding table.</returns>
		[UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "JIT encoding lookup runs only when dynamic code is supported.")]
		[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "The generated encoding table is emitted by this library's source generator.")]
		[UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "The generated encoding table is emitted by this library's source generator.")]
		private static MethodInfo? GetEncodingTableMethod(Assembly assembly)
		{
			if (assembly.IsDynamic)
			{
				return null;
			}

			if (IsCollectible(assembly))
			{
				Type? collectibleTableType = assembly.GetType(GetGeneratedTypeName(assembly, "ObjectConverterEncodings"), throwOnError: false);
				return collectibleTableType?.GetMethod("TryGet", BindingFlags.NonPublic | BindingFlags.Static);
			}

			return EncodingTablesByAssembly.GetOrAdd(assembly, static asm =>
			{
				if (IsFrameworkAssembly(asm))
				{
					return null;
				}

				Type? tableType = asm.GetType(GetGeneratedTypeName(asm, "ObjectConverterEncodings"), throwOnError: false);
				return tableType?.GetMethod("TryGet", BindingFlags.NonPublic | BindingFlags.Static);
			});
		}

		/// <summary>
		/// Returns whether <paramref name="type"/> is collectible and must not be stored in a static cache.
		/// </summary>
		/// <param name="type">The type to inspect.</param>
		/// <returns><see langword="true"/> when the type is collectible.</returns>
		private static bool IsCollectible(Type type)
		{
#if NET
			return type.IsCollectible;
#else
			return type.Assembly.IsDynamic;
#endif
		}

		/// <summary>
		/// Returns whether <paramref name="assembly"/> is collectible and must not be stored in a static cache.
		/// </summary>
		/// <param name="assembly">The assembly to inspect.</param>
		/// <returns><see langword="true"/> when the assembly is collectible.</returns>
		private static bool IsCollectible(Assembly assembly)
		{
#if NET
			return assembly.IsCollectible;
#else
			return assembly.IsDynamic;
#endif
		}

		/// <summary>
		/// Returns whether <paramref name="assembly"/> is a framework assembly that cannot contain generated encoding tables.
		/// </summary>
		/// <param name="assembly">The assembly to inspect.</param>
		/// <returns><see langword="true"/> when the assembly is a framework assembly.</returns>
		private static bool IsFrameworkAssembly(Assembly assembly)
		{
			string? name = assembly.GetName().Name;
			return name is not null &&
				(name.StartsWith("System.", StringComparison.Ordinal) ||
				name.StartsWith("Microsoft.", StringComparison.Ordinal) ||
				name is "System" or "mscorlib" or "netstandard" or "WindowsBase");
		}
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
