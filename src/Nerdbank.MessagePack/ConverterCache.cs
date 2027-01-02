// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using PolyType.Utilities;

namespace Nerdbank.MessagePack;

/// <summary>
/// Tracks all inputs to converter construction and caches the results of construction itself.
/// </summary>
/// <param name="configuration">An immutable configuration that this cache builds upon.</param>
/// <remarks>
/// <para>
/// This type is observably immutable and thread-safe.
/// </para>
/// <para>
/// This type offers something of an information barrier to converter construction.
/// The <see cref="StandardVisitor"/> only gets a reference to this object,
/// and this object does <em>not</em> have a reference to <see cref="MessagePackSerializer"/>.
/// This ensures that properties on <see cref="MessagePackSerializer"/> cannot serve as inputs to the converters.
/// Thus, the only properties that should reset the <see cref="cachedConverters"/> are those declared on this type.
/// </para>
/// </remarks>
internal class ConverterCache(SerializerConfiguration configuration)
{
	/// <summary>
	/// The number of direct-mapped slots in <see cref="lastConverters"/>. Must be a power of two.
	/// </summary>
	private const int LastConverterSlotCount = 16;

	/// <summary>
	/// Assigns each type that is (de)serialized through this library a slot in <see cref="lastConverters"/>.
	/// </summary>
	private static int nextSlot = -1;

	/// <summary>
	/// An optimization that avoids the dictionary lookup to start serialization
	/// when the caller repeatedly serializes a small set of types.
	/// </summary>
	/// <remarks>
	/// Each element is either <see langword="null" /> or a converter result that the
	/// <see cref="ConverterResult.Shape"/> property identifies. Since each element is a reference,
	/// reads and writes are atomic, making this cache thread-safe without locks <em>and</em> without
	/// allocating a wrapper object on each cache miss.
	/// </remarks>
	private readonly ConverterResult?[] lastConverters = new ConverterResult?[LastConverterSlotCount];

	/// <summary>
	/// The most recently used converter result, which allows the extremely common case of
	/// repeatedly (de)serializing one type to skip even the slot computation.
	/// </summary>
	private ConverterResult? lastConverter;

	/// <summary>
	/// The provider-scoped converter caches.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Converters are commonly able to reach this object (e.g. a converter from a user's converter factory
	/// that references a connection, which references the serializer).
	/// A <see cref="ConditionalWeakTable{TKey, TValue}"/> keeps each value alive while its key is alive, even if the value
	/// can reach the table itself.
	/// Non-collectible providers and types (e.g. source generated singletons and the types they describe) are effectively immortal,
	/// so <see cref="TypeCache"/> and <see cref="MultiProviderTypeCache"/> would keep such converters and this entire object graph alive forever.
	/// </para>
	/// <para>
	/// We therefore store converters for non-collectible providers and types strongly, so they are collected along with this object,
	/// while converters for collectible providers or types are held weakly, so that they may be unloaded with their AssemblyLoadContext.
	/// </para>
	/// </remarks>
	private ProviderCaches? cachedConverters;

	/// <inheritdoc cref="SerializerConfiguration.MultiDimensionalArrayFormat"/>
	internal MultiDimensionalArrayFormat MultiDimensionalArrayFormat => configuration.MultiDimensionalArrayFormat;

	/// <inheritdoc cref="SerializerConfiguration.PreserveReferences"/>
	internal ReferencePreservationMode PreserveReferences => configuration.PreserveReferences;

	/// <inheritdoc cref="SerializerConfiguration.SerializeEnumValuesByName"/>
	internal bool SerializeEnumValuesByName => configuration.SerializeEnumValuesByName;

	/// <inheritdoc cref="SerializerConfiguration.SerializeDefaultValues"/>
	internal SerializeDefaultValuesPolicy SerializeDefaultValues => configuration.SerializeDefaultValues;

	/// <inheritdoc cref="SerializerConfiguration.DeserializeDefaultValues"/>
	internal DeserializeDefaultValuesPolicy DeserializeDefaultValues => configuration.DeserializeDefaultValues;

	/// <inheritdoc cref="SerializerConfiguration.InternStrings"/>
	internal bool InternStrings => configuration.InternStrings;

	/// <inheritdoc cref="SerializerConfiguration.PropertyNamingPolicy"/>
	internal MessagePackNamingPolicy? PropertyNamingPolicy => configuration.PropertyNamingPolicy;

	/// <inheritdoc cref="SerializerConfiguration.ComparerProvider"/>
	internal IComparerProvider? ComparerProvider => configuration.ComparerProvider;

	/// <inheritdoc cref="SerializerConfiguration.PerfOverSchemaStability"/>
	internal bool PerfOverSchemaStability => configuration.PerfOverSchemaStability;

	/// <inheritdoc cref="SerializerConfiguration.IgnoreKeyAttributes"/>
	internal bool IgnoreKeyAttributes => configuration.IgnoreKeyAttributes;

	/// <inheritdoc cref="SerializerConfiguration.DisableHardwareAcceleration"/>
	internal bool DisableHardwareAcceleration => configuration.DisableHardwareAcceleration;

	/// <inheritdoc cref="SerializerConfiguration.UseDiscriminatorObjects"/>
	internal bool UseDiscriminatorObjects => configuration.UseDiscriminatorObjects;

	/// <inheritdoc cref="SerializerConfiguration.LibraryExtensionTypeCodes"/>
	internal LibraryReservedMessagePackExtensionTypeCode LibraryExtensionTypeCodes => configuration.LibraryExtensionTypeCodes;

	/// <inheritdoc cref="SerializerConfiguration.UnionTypeAliasProvider"/>
	internal IUnionTypeAliasProvider? UnionTypeAliasProvider => configuration.UnionTypeAliasProvider;

	/// <summary>
	/// Gets a value indicating whether reflection-based generic instantiation is available.
	/// </summary>
	private static bool DynamicCodeSupported => DynamicCodeSupport.IsSupported;

	/// <summary>
	/// Gets all the converters this instance knows about so far.
	/// </summary>
	private ProviderCaches CachedConverters
	{
		get
		{
			if (Volatile.Read(ref this.cachedConverters) is not { } caches)
			{
				Interlocked.CompareExchange(ref this.cachedConverters, new ProviderCaches(this), null);
				caches = this.cachedConverters!;
			}

			return caches;
		}
	}

	private ConcurrentDictionary<(Type Type, Type Provider), ITypeShape> CachedTypeShapes => field ??= new();

	/// <summary>
	/// Gets a converter for the given type shape.
	/// An existing converter is reused if one is found in the cache.
	/// If a converter must be created, it is added to the cache for lookup next time.
	/// </summary>
	/// <typeparam name="T">The data type to convert.</typeparam>
	/// <param name="shape">The shape of the type to convert.</param>
	/// <returns>A msgpack converter.</returns>
	internal ConverterResult GetOrAddConverter<T>(ITypeShape<T> shape)
	{
		ConverterResult? lastConverter = this.lastConverter;
		if (lastConverter is not null && ReferenceEquals(lastConverter.Shape, shape))
		{
			return lastConverter;
		}

		lastConverter = this.lastConverters[TypeSlot<T>.Index];
		if (lastConverter is not null && ReferenceEquals(lastConverter.Shape, shape))
		{
			this.lastConverter = lastConverter;
			return lastConverter;
		}

		return this.AddConverter(shape);
	}

	/// <summary>
	/// Gets a successfully constructed converter for the given type shape.
	/// </summary>
	/// <typeparam name="T">The data type to convert.</typeparam>
	/// <param name="shape">The shape of the type to convert.</param>
	/// <returns>A msgpack converter.</returns>
	/// <exception cref="MessagePackSerializationException">Thrown if converter construction failed.</exception>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	internal MessagePackConverter<T> GetOrAddConverterValue<T>(ITypeShape<T> shape)
	{
		ConverterResult? lastConverter = this.lastConverter;
		if (lastConverter is not null && ReferenceEquals(lastConverter.Shape, shape))
		{
			return lastConverter.Value is { } converter
				? (MessagePackConverter<T>)converter
				: ThrowConverterError<T>(lastConverter);
		}

		return this.GetOrAddConverterValueSlow(shape);
	}

	/// <summary>
	/// Gets a converter for the given type shape.
	/// An existing converter is reused if one is found in the cache.
	/// If a converter must be created, it is added to the cache for lookup next time.
	/// </summary>
	/// <param name="shape">The shape of the type to convert.</param>
	/// <returns>A msgpack converter.</returns>
	internal ConverterResult GetOrAddConverter(ITypeShape shape)
		=> (ConverterResult)this.CachedConverters.GetOrAdd(shape)!;

	/// <summary>
	/// Gets a converter for the given type shape.
	/// An existing converter is reused if one is found in the cache.
	/// If a converter must be created, it is added to the cache for lookup next time.
	/// </summary>
	/// <typeparam name="T">The type to convert.</typeparam>
	/// <param name="provider">The type shape provider.</param>
	/// <returns>A msgpack converter.</returns>
	internal ConverterResult GetOrAddConverter<T>(ITypeShapeProvider provider)
		=> (ConverterResult)this.CachedConverters.GetOrAddOrThrow(typeof(T), provider);

	/// <summary>
	/// Gets a converter for the given type shape.
	/// An existing converter is reused if one is found in the cache.
	/// If a converter must be created, it is added to the cache for lookup next time.
	/// </summary>
	/// <param name="type">The type to convert.</param>
	/// <param name="provider">The type shape provider.</param>
	/// <returns>A msgpack converter.</returns>
	internal ConverterResult GetOrAddConverter(Type type, ITypeShapeProvider provider)
		=> (ConverterResult)this.CachedConverters.GetOrAddOrThrow(type, provider);

	/// <inheritdoc cref="TypeShapeResolver.ResolveDynamicOrThrow{T}()"/>
	internal ITypeShape<T> ResolveDynamicTypeShapeOrThrow<T>()
	{
		Type type = typeof(T);
		(Type, Type) key = (type, type);
		if (!this.CachedTypeShapes.TryGetValue(key, out ITypeShape? shape))
		{
			// We want to cache the result because TypeShapeResolver.ResolveDynamicOrThrow instantiates a new ITypeShapeProvider with each call,
			// and we want to be alloc-free after the first call. See https://github.com/eiriktsarpalis/PolyType/pull/432/changes#r3260136940
			shape = this.CachedTypeShapes.GetOrAdd(key, TypeShapeResolver.ResolveDynamicOrThrow<T>());
		}

		return (ITypeShape<T>)shape;
	}

	/// <inheritdoc cref="TypeShapeResolver.ResolveDynamicOrThrow{T, TProvider}()"/>
	internal ITypeShape<T> ResolveDynamicTypeShapeOrThrow<T, TProvider>()
	{
		(Type, Type) key = (typeof(T), typeof(TProvider));
		if (!this.CachedTypeShapes.TryGetValue(key, out ITypeShape? shape))
		{
			// We want to cache the result because TypeShapeResolver.ResolveDynamicOrThrow instantiates a new ITypeShapeProvider with each call,
			// and we want to be alloc-free after the first call. See https://github.com/eiriktsarpalis/PolyType/pull/432/changes#r3260136940
			shape = this.CachedTypeShapes.GetOrAdd(key, TypeShapeResolver.ResolveDynamicOrThrow<T, TProvider>());
		}

		return (ITypeShape<T>)shape;
	}

	/// <summary>
	/// Gets a user-defined converter for the specified type if one is available from
	/// converters the user has supplied <em>at runtime</em>.
	/// </summary>
	/// <param name="type">The type to be converted.</param>
	/// <param name="typeShape">The shape of the data type that requires a converter, if available.</param>
	/// <param name="shapeProvider">The shape provider used for this conversion overall (which may not have a shape available if <paramref name="typeShape" /> is <see langword="null" />.</param>
	/// <param name="converter">Receives the converter, if the user provided one.</param>
	/// <returns>A value indicating whether a customer converter exists.</returns>
	/// <remarks>
	/// <para>
	/// This method only searches <see cref="SerializerConfiguration.Converters"/>,
	/// <see cref="SerializerConfiguration.ConverterTypes"/> and <see cref="SerializerConfiguration.ConverterFactories"/>
	/// for matches.
	/// <see cref="MessagePackConverterAttribute"/> is <em>not</em> considered.
	/// </para>
	/// <para>
	/// A converter returned from this method will be wrapped with reference-preservation logic when appropriate.
	/// </para>
	/// </remarks>
	internal bool TryGetRuntimeProfferedConverter(Type type, ITypeShape? typeShape, ITypeShapeProvider shapeProvider, [NotNullWhen(true)] out MessagePackConverter? converter)
	{
		converter = null;
		if (!configuration.Converters.TryGetConverter(type, out converter))
		{
			if (configuration.ConverterTypes.TryGetConverterType(type, out Type? converterType) ||
				(type.IsGenericType && configuration.ConverterTypes.TryGetConverterType(type.GetGenericTypeDefinition(), out converterType)))
			{
				if ((typeShape?.GetAssociatedTypeShape(converterType) as IObjectTypeShape)?.GetDefaultConstructor() is Func<object> factory)
				{
					converter = (MessagePackConverter)factory();
				}
				else if (!converterType.IsGenericTypeDefinition)
				{
					// Try to find a constructor that takes a ConverterContext parameter
					ConstructorInfo? converterContextCtor = converterType.GetConstructor([typeof(ConverterContext)]);
					if (converterContextCtor is not null)
					{
						ConverterContext context = new(this, shapeProvider, this.PreserveReferences);
						converter = (MessagePackConverter)converterContextCtor.Invoke([context]);
					}
					else
					{
						// Fall back to parameterless constructor
						converter = (MessagePackConverter)Activator.CreateInstance(converterType)!;
					}
				}
				else
				{
					throw new MessagePackSerializationException($"Unable to activate converter {converterType} for {type}. Did you forget to define the attribute [assembly: {nameof(TypeShapeExtensionAttribute)}({nameof(TypeShapeExtensionAttribute.AssociatedTypes)} = [typeof(dataType<>), typeof(converterType<>)])]?");
				}
			}
			else
			{
				ConverterContext context = new(this, shapeProvider, this.PreserveReferences);
				foreach (IMessagePackConverterFactory factory in configuration.ConverterFactories)
				{
					if ((converter = factory.CreateConverter(type, typeShape, context)) is not null)
					{
						break;
					}
				}
			}
		}

		if (converter is not null && configuration.PreserveReferences != ReferencePreservationMode.Off)
		{
			converter = ((IMessagePackConverterInternal)converter).WrapWithReferencePreservation();
		}

		return converter is not null;
	}

	/// <inheritdoc cref="DerivedTypeUnionCollection.TryGetDerivedTypeUnion(Type, out DerivedTypeUnion?)"/>
	internal bool TryGetDynamicUnion(Type baseType, [NotNullWhen(true)] out DerivedTypeUnion? union) => configuration.DerivedTypeUnions.TryGetDerivedTypeUnion(baseType, out union);

	/// <summary>
	/// Gets the property name that should be used when serializing a property.
	/// </summary>
	/// <param name="name">The original property name as given by <see cref="IPropertyShape"/>.</param>
	/// <param name="attributeProvider">The attribute provider for the property.</param>
	/// <returns>The serialized property name to use.</returns>
	internal string GetSerializedPropertyName(string name, IGenericCustomAttributeProvider? attributeProvider)
	{
		if (this.PropertyNamingPolicy is null)
		{
			return name;
		}

		// If the property was decorated with [PropertyShape(Name = "...")], do *not* meddle with the property name.
		if (attributeProvider?.GetCustomAttributes<PropertyShapeAttribute>(inherit: false).FirstOrDefault() is PropertyShapeAttribute { Name: not null })
		{
			return name;
		}

		return this.PropertyNamingPolicy.ConvertName(name);
	}

	[DoesNotReturn]
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static MessagePackConverter<T> ThrowConverterError<T>(ConverterResult converter)
		=> throw converter.Error!.ThrowException();

	[MethodImpl(MethodImplOptions.NoInlining)]
	private MessagePackConverter<T> GetOrAddConverterValueSlow<T>(ITypeShape<T> shape)
	{
		ConverterResult converter = this.GetOrAddConverter(shape);
		return (MessagePackConverter<T>)converter.ValueOrThrow;
	}

	/// <summary>
	/// Looks up (and caches) the converter for a shape that was not found in either level of the last-converter cache.
	/// </summary>
	/// <typeparam name="T">The data type to convert.</typeparam>
	/// <param name="shape">The shape of the type to convert.</param>
	/// <returns>The converter result.</returns>
	[MethodImpl(MethodImplOptions.NoInlining)]
	private ConverterResult AddConverter<T>(ITypeShape<T> shape)
	{
		ConverterResult converter = (ConverterResult)this.CachedConverters.GetOrAdd(shape)!;

		// Only successful results may be cached by shape association, because failure results
		// may be shared instances (e.g. static singletons) that serve more than one shape or cache.
		if (converter.Success && !ProviderCaches.IsCollectible(shape.Type) && !ProviderCaches.IsCollectible(shape.Provider.GetType()))
		{
			converter.Shape = shape;
			this.lastConverters[TypeSlot<T>.Index] = converter;
			this.lastConverter = converter;
		}

		return converter;
	}

	/// <summary>
	/// Assigns a stable <see cref="lastConverters"/> slot to each data type.
	/// </summary>
	/// <typeparam name="T">The data type to be converted.</typeparam>
	/// <remarks>
	/// Slots are handed out by a monotonically increasing counter so that the types an application
	/// actually uses tend to land in distinct slots rather than colliding as hash codes may.
	/// A collision is harmless; it merely reduces the cache to a slower (but still correct) lookup.
	/// </remarks>
	private static class TypeSlot<T>
	{
		/// <summary>
		/// The index into <see cref="lastConverters"/> reserved for <typeparamref name="T"/>.
		/// </summary>
		internal static readonly int Index = (int)((uint)Interlocked.Increment(ref nextSlot) & (LastConverterSlotCount - 1));
	}

	/// <summary>
	/// Stores the converters built for each <see cref="ITypeShapeProvider"/> and <see cref="Type"/>.
	/// </summary>
	/// <remarks>
	/// See the remarks on <see cref="cachedConverters"/> for why this type exists instead of <see cref="MultiProviderTypeCache"/> or <see cref="TypeCache"/>.
	/// </remarks>
	private sealed class ProviderCaches(ConverterCache owner)
	{
#if !NET
		/// <summary>
		/// The <c>MemberInfo.IsCollectible</c> property, when running on a runtime that offers it.
		/// </summary>
		private static readonly PropertyInfo? IsCollectibleProperty = typeof(MemberInfo).GetProperty("IsCollectible", typeof(bool));
#endif

		private readonly ConverterCache owner = owner;
		private readonly DelayedConverterFactory delayedValueFactory = new();
		private readonly ConcurrentDictionary<ITypeShapeProvider, ProviderCache> strongCaches = new(ProviderReferenceComparer.Instance);
		private readonly ConditionalWeakTable<ITypeShapeProvider, WeakReference<ProviderCache>> collectibleCaches = new();

		/// <summary>
		/// Determines whether a type may be unloaded with its <c>AssemblyLoadContext</c>.
		/// </summary>
		/// <param name="type">The type to test.</param>
		/// <returns><see langword="true"/> if the type is (or may be) collectible.</returns>
		internal static bool IsCollectible(Type type)
		{
#if NET
			return type.IsCollectible;
#else
			return IsCollectibleProperty is not null ? (bool)IsCollectibleProperty.GetValue(type)! : ReferencesDynamicAssembly(type);

			// .NET Framework can only collect types defined in dynamic assemblies.
			static bool ReferencesDynamicAssembly(Type type)
			{
				if (type.HasElementType)
				{
					return ReferencesDynamicAssembly(type.GetElementType()!);
				}

				if (type.Assembly.IsDynamic)
				{
					return true;
				}

				return type.IsGenericType && type.GetGenericArguments().Any(ReferencesDynamicAssembly);
			}
#endif
		}

		/// <inheritdoc cref="MultiProviderTypeCache.GetOrAdd(ITypeShape)"/>
		internal object? GetOrAdd(ITypeShape typeShape) => this.GetProviderCache(typeShape.Provider).GetOrAdd(typeShape);

		/// <summary>
		/// Gets or adds a value keyed on the specified type, as resolved by the specified provider.
		/// </summary>
		/// <param name="type">The type representing the key type.</param>
		/// <param name="provider">The type shape provider used to resolve the type shape.</param>
		/// <returns>The final computed value.</returns>
		/// <exception cref="ArgumentException">Thrown when the provider has no shape for <paramref name="type"/>.</exception>
		internal object GetOrAddOrThrow(Type type, ITypeShapeProvider provider)
		{
			// This mirrors MultiProviderTypeCache.GetOrAdd(Type, ITypeShapeProvider), which this class replaces.
#pragma warning disable RS0030 // Banned API
			ITypeShape typeShape = provider.GetTypeShapeOrThrow(type);
#pragma warning restore RS0030 // Banned API
			return this.GetOrAdd(typeShape)
				?? throw new ArgumentException($"The {provider.GetType().FullName} provider had no type shape for {type.FullName}.", nameof(provider));
		}

		private static StandardVisitor CreateVisitor(ConverterCache owner, TypeGenerationContext context)
		{
			StandardVisitor standardVisitor = new(owner, context);
			if (owner.PreserveReferences != ReferencePreservationMode.Off)
			{
				standardVisitor.OutwardVisitor = new ReferencePreservingVisitor(standardVisitor);
			}

			return standardVisitor;
		}

		private ProviderCache GetProviderCache(ITypeShapeProvider provider)
		{
			if (this.strongCaches.TryGetValue(provider, out ProviderCache? cache))
			{
				return cache;
			}

			// Non-collectible providers are stored strongly, so that converters that (indirectly) reference this cache
			// do not form a cycle through a dependent handle with an immortal key.
			// Both key and value are weak: a live provider must not retain this cache through a dependent handle.
			// The provider cache may consequently be rebuilt after collection.
			if (!IsCollectible(provider.GetType()))
			{
				return this.strongCaches.GetOrAdd(provider, _ => new ProviderCache(this));
			}

			WeakReference<ProviderCache> reference = this.collectibleCaches.GetValue(provider, _ => new WeakReference<ProviderCache>(null!));
			lock (reference)
			{
				if (!reference.TryGetTarget(out cache))
				{
					cache = new ProviderCache(this);
					reference.SetTarget(cache);
				}

				return cache;
			}
		}

		/// <summary>
		/// The converters built from a particular <see cref="ITypeShapeProvider"/>.
		/// </summary>
		/// <param name="owner">The owning cache.</param>
		private sealed class ProviderCache(ProviderCaches owner)
		{
			/// <summary>
			/// Represents a cached null without retaining any serializer state.
			/// </summary>
			private static readonly object NullValue = new();

			/// <summary>
			/// Values for non-collectible types.
			/// </summary>
			/// <remarks>
			/// These are stored strongly rather than in a <see cref="ConditionalWeakTable{TKey, TValue}"/>,
			/// because a non-collectible type is never collected, and a dependent handle with a key that is never collected
			/// would keep any value that references this cache (e.g. a converter that references the serializer) alive forever.
			/// </remarks>
			private readonly ConcurrentDictionary<Type, object?> strongValues = new();

			/// <summary>
			/// Values for collectible types, which are held weakly so they may be unloaded with their AssemblyLoadContext.
			/// </summary>
			/// <remarks>
			/// Values are also weak, since a live type must not retain this cache through a dependent handle.
			/// Converters may be rebuilt after collection.
			/// </remarks>
			private readonly ConditionalWeakTable<Type, WeakReference<object>> collectibleValues = new();

			private object SyncObject => this.strongValues;

			/// <inheritdoc cref="TypeCache.GetOrAdd(ITypeShape)"/>
			internal object? GetOrAdd(ITypeShape typeShape)
			{
				if (!typeShape.IsContextual && this.TryGetValue(typeShape.Type, out object? value))
				{
					return value;
				}

				// Preserve generated factories only when a converter is actually constructed.
				// JIT runtimes discover encodings from generated metadata and do not need factory preservation.
				if (!DynamicCodeSupported)
				{
					GeneratedObjectConverterFacts.PreserveFactoriesForConstruction(typeShape);
				}

				// Uses optimistic concurrency when committing values to the cache, as TypeCache does.
				while (true)
				{
					ValueBuilder builder = new(this);
					TypeGenerationContext context = new()
					{
						ValueBuilder = builder,
						DelayedValueFactory = owner.delayedValueFactory,
					};
					builder.Visitor = CreateVisitor(owner.owner, context);

					value = typeShape.Invoke(context);
					if (this.TryCommitResults(context))
					{
						return value;
					}

					if (!typeShape.IsContextual && this.TryGetValue(typeShape.Type, out object? existing))
					{
						return existing;
					}
				}
			}

			internal bool TryGetValue(Type type, out object? value)
			{
				if (this.strongValues.TryGetValue(type, out value))
				{
					return true;
				}

				if (this.collectibleValues.TryGetValue(type, out WeakReference<object>? reference) && reference.TryGetTarget(out object? target))
				{
					value = ReferenceEquals(target, NullValue) ? null : target;
					return true;
				}

				value = null;
				return false;
			}

			private bool TryCommitResults(IReadOnlyDictionary<Type, object?> results)
			{
				lock (this.SyncObject)
				{
					// Validate first so we never commit partial results.
					foreach (KeyValuePair<Type, object?> result in results)
					{
						if (this.TryGetValue(result.Key, out object? conflict) && !ReferenceEquals(conflict, result.Value))
						{
							return false;
						}
					}

					foreach (KeyValuePair<Type, object?> result in results)
					{
						if (this.TryGetValue(result.Key, out _))
						{
							continue;
						}

						if (IsCollectible(result.Key))
						{
							this.collectibleValues.Remove(result.Key);
							this.collectibleValues.Add(result.Key, new WeakReference<object>(result.Value ?? NullValue));
						}
						else
						{
							this.strongValues.TryAdd(result.Key, result.Value);
						}
					}

					return true;
				}
			}
		}

		/// <summary>
		/// The value builder for a <see cref="TypeGenerationContext"/>, which reuses previously committed values
		/// before building new ones with the <see cref="StandardVisitor"/>.
		/// </summary>
		/// <param name="cache">The cache of previously committed values.</param>
		private sealed class ValueBuilder(ProviderCache cache) : ITypeShapeFunc
		{
			/// <summary>
			/// Gets or sets the visitor that builds new converters.
			/// </summary>
			internal ITypeShapeFunc? Visitor { get; set; }

			/// <inheritdoc/>
			public object? Invoke<T>(ITypeShape<T> typeShape, object? state = null)
			{
				if (!typeShape.IsContextual && cache.TryGetValue(typeShape.Type, out object? value))
				{
					return value;
				}

				if (!DynamicCodeSupported)
				{
					GeneratedObjectConverterFacts.PreserveFactory<T>();
					GeneratedObjectConverterFacts.PreserveProviderFactories(typeShape.Provider);
				}

				return typeShape.Invoke(this.Visitor!, state);
			}
		}

		/// <summary>
		/// Compares shape providers by reference, as <see cref="ConditionalWeakTable{TKey, TValue}"/> does.
		/// </summary>
		private sealed class ProviderReferenceComparer : IEqualityComparer<ITypeShapeProvider>
		{
			internal static readonly ProviderReferenceComparer Instance = new();

			public bool Equals(ITypeShapeProvider? x, ITypeShapeProvider? y) => ReferenceEquals(x, y);

			public int GetHashCode(ITypeShapeProvider obj) => RuntimeHelpers.GetHashCode(obj);
		}
	}
}
