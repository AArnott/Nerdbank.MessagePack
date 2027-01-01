// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Microsoft;

namespace Nerdbank.MessagePack;

/// <summary>
/// Context that flows through the serialization process.
/// </summary>
/// <example>
/// <para>The default values on this struct may be changed and the modified struct applied to <see cref="MessagePackSerializer.StartingContext"/>
/// in order to serialize with the updated settings.</para>
/// <code source="../../samples/cs/ApplyingSerializationContext.cs" region="ApplyingStartingContext" lang="C#" />
/// </example>
/// <example>
/// <para>To modify the starting context on an existing serializer, you can use the with keyword to create a new serializer with the updated context.</para>
/// <code source="../../samples/cs/ApplyingSerializationContext.cs" region="ModifyingStartingContext" lang="C#" />
/// </example>
/// <remarks>
/// A context may also be supplied for an individual (de)serialization operation by passing it to an overload that accepts one,
/// such as <see cref="MessagePackSerializer.Serialize{T}(ref MessagePackWriter, in T, ITypeShape{T}, SerializationContext)"/>.
/// </remarks>
[DebuggerDisplay($"Depth remaining = {{{nameof(MaxDepth)}}}")]
public record struct SerializationContext
{
	private ImmutableDictionary<object, object?> specialState = ImmutableDictionary<object, object?>.Empty;
	private ConverterCache? cache;
	private CancellationToken cancellationToken;
	private LibraryReservedMessagePackExtensionTypeCode? extensionTypeCodes;
	private ReferenceEqualityTracker? referenceEqualityTracker;
	private StringInterning? stringInterningCache;
	private ITypeShapeProvider? typeShapeProvider;

	/// <summary>
	/// Initializes a new instance of the <see cref="SerializationContext"/> struct.
	/// </summary>
	public SerializationContext()
	{
	}

	/// <summary>
	/// Gets or sets the remaining depth of the object graph to serialize or deserialize.
	/// </summary>
	/// <value>The default value is 64.</value>
	/// <remarks>
	/// <para>
	/// Exceeding this depth will result in a <see cref="MessagePackSerializationException"/> being thrown
	/// from <see cref="DepthStep"/>.
	/// </para>
	/// <para>
	/// This limit also serves to keep converter recursion within the available stack.
	/// Raising it substantially can allow a deeply nested payload to exhaust the stack, which terminates
	/// the process and cannot be caught. On a default 1 MB stack, values beyond a few hundred should be
	/// considered carefully, and should be accompanied by testing with representative deeply nested input.
	/// </para>
	/// </remarks>
	public int MaxDepth { get; set; } = 64;

	/// <summary>
	/// Gets or sets the security settings to apply to (de)serialization.
	/// </summary>
	/// <value>The default value is <see cref="SecuritySettings.UntrustedData"/>.</value>
	public SecuritySettings Security { get; set; } = SecuritySettings.UntrustedData;

	/// <summary>
	/// Gets a hint as to the number of bytes to write into the buffer before serialization will flush the output.
	/// </summary>
	/// <value>The default value is 64KB.</value>
	public int UnflushedBytesThreshold { get; init; } = 64 * 1024;

	/// <summary>
	/// Gets a cancellation token that can be used to cancel the serialization operation.
	/// </summary>
	/// <remarks>
	/// In <see cref="MessagePackConverter{T}.WriteAsync(MessagePackAsyncWriter, T, SerializationContext)" />
	/// or <see cref="MessagePackConverter{T}.ReadAsync(MessagePackAsyncReader, SerializationContext)"/> methods,
	/// this will tend to be equivalent to the cancellation token argument passed to those methods.
	/// </remarks>
	public CancellationToken CancellationToken
	{
		get => this.cancellationToken;
		init => this.cancellationToken = value;
	}

	/// <summary>
	/// Gets the type shape provider that applies to the serialization operation.
	/// </summary>
	public ITypeShapeProvider? TypeShapeProvider
	{
		get => this.typeShapeProvider;
		internal init => this.typeShapeProvider = value;
	}

	/// <summary>
	/// Gets the extension type codes to use for library-reserved extension types.
	/// </summary>
	internal LibraryReservedMessagePackExtensionTypeCode ExtensionTypeCodes
	{
		get => this.extensionTypeCodes ?? throw new InvalidOperationException();
		init => this.extensionTypeCodes = value;
	}

	/// <summary>
	/// Gets the <see cref="MessagePackSerializer"/> that owns this context.
	/// </summary>
	internal ConverterCache? Cache
	{
		get => this.cache;
		private init => this.cache = value;
	}

	/// <summary>
	/// Gets the string interning cache to use for this serialization.
	/// </summary>
	internal StringInterning? StringInterningCache
	{
		get => this.stringInterningCache;
		private init => this.stringInterningCache = value;
	}

	/// <summary>
	/// Gets or sets the index of the object being deserialized in the reference equality tracker.
	/// </summary>
	internal int ReferenceIndex { get; set; } = -1;

	/// <summary>
	/// Gets the reference equality tracker for this serialization operation.
	/// </summary>
	internal ReferenceEqualityTracker? ReferenceEqualityTracker
	{
		get => this.referenceEqualityTracker;
		private init => this.referenceEqualityTracker = value;
	}

	/// <summary>
	/// Gets or sets the number of elements that must still be skipped to complete a skip operation.
	/// </summary>
	/// <value>0 when no skip operation was suspended and is still incomplete.</value>
	internal ulong MidSkipRemainingCount { get; set; }

	/// <summary>Gets or sets a value indicating whether a present optional C# union should tag null payload cases.</summary>
	internal bool TagCSharpUnionNullPayload { get; set; }

	/// <summary>
	/// Gets or sets special state to be exposed to converters during serialization.
	/// </summary>
	/// <param name="key">Any object that can act as a key in a dictionary.</param>
	/// <returns>The value stored under the specified key, or <see langword="null" /> if no value has been stored under that key.</returns>
	/// <remarks>
	/// <para>A key-value pair is removed from the underlying dictionary by assigning a value of <see langword="null" /> for a given key.</para>
	/// <para>
	/// Strings can serve as convenient keys, but may collide with the same string used by another part of the data model for another purpose.
	/// Make your strings sufficiently unique to avoid collisions, or use a <c>static readonly object MyKey = new object()</c> field that you expose
	/// such that all interested parties can access the object for a key that is guaranteed to be unique.
	/// </para>
	/// </remarks>
	/// <example>
	/// To add, modify or remove a key in this state as applied to a <see cref="MessagePackSerializer.StartingContext"/>,
	/// capture and change the <see cref="SerializationContext"/> as a local variable, then reassign it to the serializer.
	/// <code source="../../samples/cs/ApplyingSerializationContext.cs" region="ModifyingStartingContextState" lang="C#" />
	/// </example>
	public object? this[object key]
	{
		get => this.specialState.TryGetValue(key, out object? value) ? value : null;
		set => this.specialState = value is not null ? this.specialState.SetItem(key, value) : this.specialState.Remove(key);
	}

	/// <summary>
	/// Decrements the depth remaining and checks the cancellation token.
	/// </summary>
	/// <remarks>
	/// Converters that (de)serialize nested objects should invoke this once <em>before</em> passing the context to nested (de)serializers.
	/// </remarks>
	/// <exception cref="MessagePackSerializationException">Thrown if the depth limit has been exceeded.</exception>
	/// <exception cref="OperationCanceledException">Thrown if <see cref="CancellationToken"/> has been canceled.</exception>
	public void DepthStep()
	{
		this.CancellationToken.ThrowIfCancellationRequested();
		if (--this.MaxDepth < 0)
		{
			Throw();
		}

		// Keep the throw helper method out of the main code path to improve inlining and reduce code size.
		[DoesNotReturn]
		static void Throw() => throw new MessagePackSerializationException("Exceeded maximum depth of object graph.");
	}

	/// <summary>
	/// Shares the reference to an object as soon as it is constructed during deserialization.
	/// </summary>
	/// <param name="value">The constructed object.</param>
	/// <remarks>
	/// <para>
	/// This method should never be called with a boxed value type.
	/// The caller may use <see cref="Type.IsValueType"/> to determine if the value is a value type
	/// and call this method only if this property is <see langword="false" />.
	/// </para>
	/// <para>
	/// Converters are not required to call this method, and there is no point in calling it just before
	/// the <see cref="MessagePackConverter{T}.Read(ref MessagePackReader, SerializationContext)"/>
	/// method returns the object to its caller.
	/// But if such a method activates the object and is about to start deserializing its properties,
	/// calling this method first can help provide support for reference cycles that involve the
	/// object being deserialized.
	/// </para>
	/// </remarks>
	public void ReportObjectConstructed(object? value)
	{
		if (this.ReferenceIndex >= 0)
		{
			this.ReferenceEqualityTracker?.ReportObjectConstructed(value, this.ReferenceIndex);
		}
	}

#if NET
	/// <inheritdoc cref="GetConverter{T, TProvider}()"/>
	public MessagePackConverter<T> GetConverter<T>()
		where T : IShapeable<T>
	{
		Verify.Operation(this.Cache is not null, "No serialization operation is in progress.");
		GeneratedObjectConverterFacts.PreserveObjectFactory<T>();
		MessagePackConverter result = this.Cache.GetOrAddConverter(T.GetTypeShape()).ValueOrThrow;
		return (MessagePackConverter<T>)this.SelectForContext(result);
	}

	/// <summary>
	/// Gets a converter for a specific type.
	/// </summary>
	/// <typeparam name="T">The type to be converted.</typeparam>
	/// <typeparam name="TProvider">The type that provides the shape of the type to be converted.</typeparam>
	/// <returns>The converter.</returns>
	/// <exception cref="InvalidOperationException">Thrown if no serialization operation is in progress.</exception>
	/// <remarks>
	/// This method is intended only for use by custom converters in order to delegate conversion of sub-values.
	/// </remarks>
	public MessagePackConverter<T> GetConverter<T, TProvider>()
		where TProvider : IShapeable<T>
	{
		Verify.Operation(this.Cache is not null, "No serialization operation is in progress.");
		GeneratedObjectConverterFacts.PreserveObjectProviderFactories<TProvider>();
		MessagePackConverter result = this.Cache.GetOrAddConverter(TProvider.GetTypeShape()).ValueOrThrow;
		return (MessagePackConverter<T>)this.SelectForContext(result);
	}
#endif

	/// <summary>
	/// Gets a converter for a specific type.
	/// </summary>
	/// <typeparam name="T">The type to be converted.</typeparam>
	/// <param name="provider">
	/// <inheritdoc cref="MessagePackSerializer.CreateSerializationContext(ITypeShapeProvider, CancellationToken)" path="/param[@name='provider']"/>
	/// It can also come from <see cref="TypeShapeProvider"/>.
	/// A <see langword="null" /> value will be filled in with <see cref="TypeShapeProvider"/>.
	/// </param>
	/// <returns>The converter.</returns>
	/// <exception cref="InvalidOperationException">Thrown if no serialization operation is in progress.</exception>
	/// <remarks>
	/// This method is intended only for use by custom converters in order to delegate conversion of sub-values.
	/// </remarks>
	[OverloadResolutionPriority(1)] // for null values, prefer this method over the one that takes ITypeShape.
	public MessagePackConverter<T> GetConverter<T>(ITypeShapeProvider? provider)
	{
		Verify.Operation(this.Cache is not null, "No serialization operation is in progress.");
		GeneratedObjectConverterFacts.PreserveObjectFactory<T>();
		MessagePackConverter result = this.Cache.GetOrAddConverter<T>(provider ?? this.TypeShapeProvider ?? throw new UnreachableException()).ValueOrThrow;
		return (MessagePackConverter<T>)this.SelectForContext(result);
	}

	/// <summary>
	/// Gets a converter for a given type shape.
	/// </summary>
	/// <param name="typeShape">The shape of the type to be converted.</param>
	/// <returns>The converter.</returns>
	/// <exception cref="InvalidOperationException">Thrown if no serialization operation is in progress.</exception>
	/// <remarks>
	/// This method is intended only for use by custom converters in order to delegate conversion of sub-values.
	/// </remarks>
	public MessagePackConverter GetConverter(ITypeShape typeShape)
	{
		Requires.NotNull(typeShape);
		Verify.Operation(this.Cache is not null, "No serialization operation is in progress.");
		MessagePackConverter result = this.Cache.GetOrAddConverter(typeShape).ValueOrThrow;
		return this.SelectForContext(result);
	}

	/// <summary>
	/// Gets a converter for a given type shape.
	/// </summary>
	/// <typeparam name="T">The type to be converted.</typeparam>
	/// <param name="typeShape">The shape of the type to be converted.</param>
	/// <returns>The converter.</returns>
	/// <exception cref="InvalidOperationException">Thrown if no serialization operation is in progress.</exception>
	/// <remarks>
	/// This method is intended only for use by custom converters in order to delegate conversion of sub-values.
	/// </remarks>
	public MessagePackConverter<T> GetConverter<T>(ITypeShape<T> typeShape)
	{
		Requires.NotNull(typeShape);
		Verify.Operation(this.Cache is not null, "No serialization operation is in progress.");
		GeneratedObjectConverterFacts.PreserveObjectFactory<T>();
		MessagePackConverter result = this.Cache.GetOrAddConverter(typeShape).ValueOrThrow;
		return (MessagePackConverter<T>)this.SelectForContext(result);
	}

	/// <summary>
	/// Gets a converter for a given type shape.
	/// </summary>
	/// <param name="type">The type to be converted.</param>
	/// <param name="provider"><inheritdoc cref="GetConverter{T}(ITypeShapeProvider?)" path="/param[@name='provider']"/></param>
	/// <returns>The converter.</returns>
	/// <exception cref="InvalidOperationException">Thrown if no serialization operation is in progress.</exception>
	/// <remarks>
	/// This method is intended only for use by custom converters in order to delegate conversion of sub-values.
	/// </remarks>
	public MessagePackConverter GetConverter(Type type, ITypeShapeProvider? provider = null)
	{
		Requires.NotNull(type);
		Verify.Operation(this.Cache is not null, "No serialization operation is in progress.");
		IMessagePackConverterInternal result = (IMessagePackConverterInternal)this.Cache.GetOrAddConverter(type, provider ?? this.TypeShapeProvider ?? throw new UnreachableException()).ValueOrThrow;
		return this.SelectForContext((MessagePackConverter)result);
	}

	/// <summary>
	/// Creates a context that can encode a value while a converter is being built.
	/// </summary>
	/// <param name="cache">The converter cache.</param>
	/// <param name="provider">The shape provider for nested converters, when the value has one.</param>
	/// <returns>A context with the cache, extension type codes, and the default depth budget.</returns>
	/// <remarks>
	/// This context does not carry <see cref="MessagePackSerializer.StartingContext"/>.
	/// Converter construction has no caller-supplied context.
	/// </remarks>
	internal static SerializationContext ForConstruction(ConverterCache cache, ITypeShapeProvider? provider)
		=> new()
		{
			Cache = cache,
			ExtensionTypeCodes = cache.LibraryExtensionTypeCodes,
			TypeShapeProvider = provider,
		};

	/// <summary>
	/// Starts a new serialization operation.
	/// </summary>
	/// <param name="owner">The owning serializer.</param>
	/// <param name="cache">The converter cache.</param>
	/// <param name="provider"><inheritdoc cref="MessagePackSerializer.CreateSerializationContext(ITypeShapeProvider, CancellationToken)" path="/param[@name='provider']"/></param>
	/// <param name="cancellationToken">A cancellation token to associate with this serialization operation.</param>
	/// <returns>The new context for the operation.</returns>
	internal SerializationContext Start(MessagePackSerializer owner, ConverterCache cache, ITypeShapeProvider provider, CancellationToken cancellationToken)
	{
		SerializationContext result = this;
		result.Initialize(owner, cache, provider, cancellationToken);
		return result;
	}

	/// <summary>
	/// Initializes this context for a new serialization operation.
	/// </summary>
	/// <inheritdoc cref="Start(MessagePackSerializer, ConverterCache, ITypeShapeProvider, CancellationToken)"/>
	/// <remarks>
	/// This method is like <see cref="Start" /> except that it doesn't require copying the return value (a large struct).
	/// </remarks>
	internal void Initialize(MessagePackSerializer owner, ConverterCache cache, ITypeShapeProvider provider, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		this.cache = cache;
		this.extensionTypeCodes = owner.LibraryExtensionTypeCodes;
		this.referenceEqualityTracker = cache.PreserveReferences != ReferencePreservationMode.Off ? ReusableObjectPool<ReferenceEqualityTracker>.Take(owner) : null;
		this.stringInterningCache = cache.InternStrings ? ReusableObjectPool<StringInterning>.Take(owner) : null;
		this.typeShapeProvider = provider;
		this.cancellationToken = cancellationToken;
		this.referenceEqualityTracker?.SetSerializationContext(this);
	}

	/// <summary>
	/// Throws if this context belongs to a serialization operation that has already started.
	/// </summary>
	/// <param name="paramName">The name of the parameter that supplied this context.</param>
	/// <exception cref="ArgumentException">Thrown if this context has already been initialized for a serialization operation.</exception>
	/// <remarks>
	/// A context that a converter receives has already been initialized and cannot be used to start another operation.
	/// Converters should use <see cref="GetConverter{T}(ITypeShapeProvider?)"/> to (de)serialize nested values, passing along the context they received.
	/// </remarks>
	internal readonly void ThrowIfInitialized(string paramName)
	{
		if (this.cache is not null || this.typeShapeProvider is not null || this.referenceEqualityTracker is not null || this.stringInterningCache is not null || this.MidSkipRemainingCount != 0)
		{
			Throw(paramName);
		}

		[DoesNotReturn]
		static void Throw(string paramName) => throw new ArgumentException(
			"This context has already been initialized for a serialization operation and cannot be used as a starting context. Custom converters should use SerializationContext.GetConverter to (de)serialize nested values, passing along the context they were given.",
			paramName);
	}

	/// <summary>
	/// Responds to the conclusion of a serialization operation by recycling any relevant objects.
	/// </summary>
	internal void End()
	{
		ReusableObjectPool<ReferenceEqualityTracker>.Return(this.ReferenceEqualityTracker);
		ReusableObjectPool<StringInterning>.Return(this.StringInterningCache);
	}

	/// <summary>
	/// Returns the converter that can run with this context.
	/// </summary>
	/// <param name="converter">The cached converter, which may preserve references.</param>
	/// <returns>The converter that matches this context's reference-preservation state.</returns>
	/// <remarks>
	/// A serialization operation with reference preservation has a tracker, and the cached converter is already wrapped.
	/// Converter construction has no tracker. When the cache stores wrapped converters, construction unwraps them so a nested lookup can write the value.
	/// An operation with preservation off returns the cached converter unchanged.
	/// </remarks>
	private MessagePackConverter SelectForContext(MessagePackConverter converter)
	{
		if (this.ReferenceEqualityTracker is not null)
		{
			return ((IMessagePackConverterInternal)converter).WrapWithReferencePreservation();
		}

		// Construction runs with a cache and no tracker. The cache wraps converters when preservation is on.
		if (this.Cache is { PreserveReferences: not ReferencePreservationMode.Off })
		{
			return ((IMessagePackConverterInternal)converter).UnwrapReferencePreservation();
		}

		return converter;
	}
}
