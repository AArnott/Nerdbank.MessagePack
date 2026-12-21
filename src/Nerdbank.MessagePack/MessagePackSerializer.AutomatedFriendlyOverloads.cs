// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402 // File may only contain a single type
#pragma warning disable SA1601 // Partial elements should be documented
#pragma warning disable RS0026 // optional parameter on a method with overloads

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.IO.Pipelines;
using Microsoft;

namespace Nerdbank.MessagePack;

#if NET

public partial record MessagePackSerializer
{
	/// <inheritdoc cref="Serialize{T}(ref MessagePackWriter, in T, ITypeShape{T}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public void Serialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(ref MessagePackWriter writer, in T? value, CancellationToken cancellationToken = default)
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		this.Serialize(ref writer, value, T.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="Serialize{T}(in T, ITypeShape{T}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public byte[] Serialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(in T? value, CancellationToken cancellationToken = default)
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return this.Serialize(value, T.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="Serialize{T}(IBufferWriter{byte}, in T, ITypeShape{T}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public void Serialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(IBufferWriter<byte> writer, in T? value, CancellationToken cancellationToken = default)
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		this.Serialize(writer, value, T.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="Serialize{T}(Stream, in T, ITypeShape{T}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public void Serialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(Stream stream, in T? value, CancellationToken cancellationToken = default)
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		this.Serialize(stream, value, T.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="Deserialize{T}(ref MessagePackReader, ITypeShape{T}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public T? Deserialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(ref MessagePackReader reader, CancellationToken cancellationToken = default)
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return this.Deserialize(ref reader, T.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="Deserialize{T}(ReadOnlyMemory{byte}, ITypeShape{T}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public T? Deserialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return this.Deserialize(bytes, T.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="Deserialize{T}(in ReadOnlySequence{byte}, ITypeShape{T}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public T? Deserialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(scoped in ReadOnlySequence<byte> bytes, CancellationToken cancellationToken = default)
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return this.Deserialize(bytes, T.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="Deserialize{T}(Stream, ITypeShape{T}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public T? Deserialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(Stream stream, CancellationToken cancellationToken = default)
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return this.Deserialize(stream, T.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="DeserializeAsync{T}(PipeReader, ITypeShape{T}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public ValueTask<T?> DeserializeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(PipeReader reader, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return this.DeserializeAsync(reader, T.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="DeserializeEnumerableAsync{T}(PipeReader, ITypeShape{T}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public IAsyncEnumerable<T?> DeserializeEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(PipeReader reader, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return this.DeserializeEnumerableAsync(reader, T.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="DeserializePathEnumerableAsync{T, TElement}(PipeReader, ITypeShape{T}, StreamingEnumerationOptions{T, TElement}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public IAsyncEnumerable<TElement?> DeserializePathEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement>(PipeReader reader, StreamingEnumerationOptions<T, TElement> options, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return this.DeserializePathEnumerableAsync(reader, T.GetTypeShape(), options, cancellationToken);
	}

	/// <inheritdoc cref="DeserializeAsync{T}(Stream, ITypeShape{T}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public ValueTask<T?> DeserializeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(Stream stream, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return this.DeserializeAsync(stream, T.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="DeserializeEnumerableAsync{T}(Stream, ITypeShape{T}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public IAsyncEnumerable<T?> DeserializeEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(Stream stream, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return this.DeserializeEnumerableAsync(stream, T.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="DeserializePathEnumerableAsync{T, TElement}(Stream, ITypeShape{T}, StreamingEnumerationOptions{T, TElement}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public IAsyncEnumerable<TElement?> DeserializePathEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement>(Stream stream, StreamingEnumerationOptions<T, TElement> options, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return this.DeserializePathEnumerableAsync(stream, T.GetTypeShape(), options, cancellationToken);
	}

	/// <inheritdoc cref="DeserializePath{T, TElement}(ref MessagePackReader, ITypeShape{T}, in DeserializePathOptions{T, TElement}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public TElement? DeserializePath<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement>(ref MessagePackReader reader, in DeserializePathOptions<T, TElement> options, CancellationToken cancellationToken = default)
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return this.DeserializePath(ref reader, T.GetTypeShape(), options, cancellationToken);
	}

	/// <inheritdoc cref="DeserializePath{T, TElement}(ReadOnlyMemory{byte}, ITypeShape{T}, in DeserializePathOptions{T, TElement}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public TElement? DeserializePath<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement>(ReadOnlyMemory<byte> bytes, in DeserializePathOptions<T, TElement> options, CancellationToken cancellationToken = default)
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return this.DeserializePath(bytes, T.GetTypeShape(), options, cancellationToken);
	}

	/// <inheritdoc cref="DeserializePath{T, TElement}(in ReadOnlySequence{byte}, ITypeShape{T}, in DeserializePathOptions{T, TElement}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public TElement? DeserializePath<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement>(scoped in ReadOnlySequence<byte> bytes, in DeserializePathOptions<T, TElement> options, CancellationToken cancellationToken = default)
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return this.DeserializePath(bytes, T.GetTypeShape(), options, cancellationToken);
	}

	/// <inheritdoc cref="DeserializePath{T, TElement}(Stream, ITypeShape{T}, in DeserializePathOptions{T, TElement}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public TElement? DeserializePath<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement>(Stream stream, in DeserializePathOptions<T, TElement> options, CancellationToken cancellationToken = default)
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return this.DeserializePath(stream, T.GetTypeShape(), options, cancellationToken);
	}

	/// <inheritdoc cref="SerializeAsync{T}(PipeWriter, T, ITypeShape{T}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public ValueTask SerializeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(PipeWriter writer, in T? value, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return this.SerializeAsync(writer, value, T.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="SerializeAsync{T}(Stream, T, ITypeShape{T}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public ValueTask SerializeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(Stream stream, in T? value, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return this.SerializeAsync(stream, value, T.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="SerializeEnumerableAsync{T}(PipeWriter, IAsyncEnumerable{T}, ITypeShape{T}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public ValueTask SerializeEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(PipeWriter writer, IAsyncEnumerable<T?> values, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return this.SerializeEnumerableAsync(writer, values, T.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="SerializeEnumerableAsync{T}(Stream, IAsyncEnumerable{T}, ITypeShape{T}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public ValueTask SerializeEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(Stream stream, IAsyncEnumerable<T?> values, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where T : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return this.SerializeEnumerableAsync(stream, values, T.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="Serialize{T}(ref MessagePackWriter, in T, ITypeShape{T}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public void Serialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(ref MessagePackWriter writer, in T? value, CancellationToken cancellationToken = default)
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		this.Serialize(ref writer, value, TProvider.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="Serialize{T}(in T, ITypeShape{T}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public byte[] Serialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(in T? value, CancellationToken cancellationToken = default)
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return this.Serialize(value, TProvider.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="Serialize{T}(IBufferWriter{byte}, in T, ITypeShape{T}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public void Serialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(IBufferWriter<byte> writer, in T? value, CancellationToken cancellationToken = default)
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		this.Serialize(writer, value, TProvider.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="Serialize{T}(Stream, in T, ITypeShape{T}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public void Serialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(Stream stream, in T? value, CancellationToken cancellationToken = default)
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		this.Serialize(stream, value, TProvider.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="Deserialize{T}(ref MessagePackReader, ITypeShape{T}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public T? Deserialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(ref MessagePackReader reader, CancellationToken cancellationToken = default)
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return this.Deserialize(ref reader, TProvider.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="Deserialize{T}(ReadOnlyMemory{byte}, ITypeShape{T}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public T? Deserialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return this.Deserialize(bytes, TProvider.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="Deserialize{T}(in ReadOnlySequence{byte}, ITypeShape{T}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public T? Deserialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(scoped in ReadOnlySequence<byte> bytes, CancellationToken cancellationToken = default)
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return this.Deserialize(bytes, TProvider.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="Deserialize{T}(Stream, ITypeShape{T}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public T? Deserialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(Stream stream, CancellationToken cancellationToken = default)
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return this.Deserialize(stream, TProvider.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="DeserializeAsync{T}(PipeReader, ITypeShape{T}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public ValueTask<T?> DeserializeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(PipeReader reader, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return this.DeserializeAsync(reader, TProvider.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="DeserializeEnumerableAsync{T}(PipeReader, ITypeShape{T}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public IAsyncEnumerable<T?> DeserializeEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(PipeReader reader, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return this.DeserializeEnumerableAsync(reader, TProvider.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="DeserializePathEnumerableAsync{T, TElement}(PipeReader, ITypeShape{T}, StreamingEnumerationOptions{T, TElement}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public IAsyncEnumerable<TElement?> DeserializePathEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(PipeReader reader, StreamingEnumerationOptions<T, TElement> options, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return this.DeserializePathEnumerableAsync(reader, TProvider.GetTypeShape(), options, cancellationToken);
	}

	/// <inheritdoc cref="DeserializeAsync{T}(Stream, ITypeShape{T}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public ValueTask<T?> DeserializeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(Stream stream, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return this.DeserializeAsync(stream, TProvider.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="DeserializeEnumerableAsync{T}(Stream, ITypeShape{T}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public IAsyncEnumerable<T?> DeserializeEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(Stream stream, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return this.DeserializeEnumerableAsync(stream, TProvider.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="DeserializePathEnumerableAsync{T, TElement}(Stream, ITypeShape{T}, StreamingEnumerationOptions{T, TElement}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public IAsyncEnumerable<TElement?> DeserializePathEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(Stream stream, StreamingEnumerationOptions<T, TElement> options, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return this.DeserializePathEnumerableAsync(stream, TProvider.GetTypeShape(), options, cancellationToken);
	}

	/// <inheritdoc cref="DeserializePath{T, TElement}(ref MessagePackReader, ITypeShape{T}, in DeserializePathOptions{T, TElement}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public TElement? DeserializePath<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(ref MessagePackReader reader, in DeserializePathOptions<T, TElement> options, CancellationToken cancellationToken = default)
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return this.DeserializePath(ref reader, TProvider.GetTypeShape(), options, cancellationToken);
	}

	/// <inheritdoc cref="DeserializePath{T, TElement}(ReadOnlyMemory{byte}, ITypeShape{T}, in DeserializePathOptions{T, TElement}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public TElement? DeserializePath<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(ReadOnlyMemory<byte> bytes, in DeserializePathOptions<T, TElement> options, CancellationToken cancellationToken = default)
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return this.DeserializePath(bytes, TProvider.GetTypeShape(), options, cancellationToken);
	}

	/// <inheritdoc cref="DeserializePath{T, TElement}(in ReadOnlySequence{byte}, ITypeShape{T}, in DeserializePathOptions{T, TElement}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public TElement? DeserializePath<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(scoped in ReadOnlySequence<byte> bytes, in DeserializePathOptions<T, TElement> options, CancellationToken cancellationToken = default)
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return this.DeserializePath(bytes, TProvider.GetTypeShape(), options, cancellationToken);
	}

	/// <inheritdoc cref="DeserializePath{T, TElement}(Stream, ITypeShape{T}, in DeserializePathOptions{T, TElement}, CancellationToken)" />
	[ExcludeFromCodeCoverage]
	public TElement? DeserializePath<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(Stream stream, in DeserializePathOptions<T, TElement> options, CancellationToken cancellationToken = default)
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return this.DeserializePath(stream, TProvider.GetTypeShape(), options, cancellationToken);
	}

	/// <inheritdoc cref="SerializeAsync{T}(PipeWriter, T, ITypeShape{T}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public ValueTask SerializeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(PipeWriter writer, in T? value, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return this.SerializeAsync(writer, value, TProvider.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="SerializeAsync{T}(Stream, T, ITypeShape{T}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public ValueTask SerializeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(Stream stream, in T? value, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return this.SerializeAsync(stream, value, TProvider.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="SerializeEnumerableAsync{T}(PipeWriter, IAsyncEnumerable{T}, ITypeShape{T}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public ValueTask SerializeEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(PipeWriter writer, IAsyncEnumerable<T?> values, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return this.SerializeEnumerableAsync(writer, values, TProvider.GetTypeShape(), cancellationToken);
	}

	/// <inheritdoc cref="SerializeEnumerableAsync{T}(Stream, IAsyncEnumerable{T}, ITypeShape{T}, CancellationToken)" />
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
	public ValueTask SerializeEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(Stream stream, IAsyncEnumerable<T?> values, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
		where TProvider : IShapeable<T>
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return this.SerializeEnumerableAsync(stream, values, TProvider.GetTypeShape(), cancellationToken);
	}
}

#endif

public static partial class MessagePackSerializerExtensions
{
	/// <inheritdoc cref="MessagePackSerializer.Serialize{T}(ref MessagePackWriter, in T, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="Serialize{T, TProvider}(MessagePackSerializer, ref MessagePackWriter, in T, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static void Serialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(this MessagePackSerializer self, ref MessagePackWriter writer, in T? value, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		Requires.NotNull(self).Serialize(ref writer, value, ResolveTypeShapeOrThrow<T>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.Serialize{T}(in T, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="Serialize{T, TProvider}(MessagePackSerializer, in T, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static byte[] Serialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(this MessagePackSerializer self, in T? value, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return Requires.NotNull(self).Serialize(value, ResolveTypeShapeOrThrow<T>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.Serialize{T}(IBufferWriter{byte}, in T, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="Serialize{T, TProvider}(MessagePackSerializer, IBufferWriter{byte}, in T, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static void Serialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(this MessagePackSerializer self, IBufferWriter<byte> writer, in T? value, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		Requires.NotNull(self).Serialize(writer, value, ResolveTypeShapeOrThrow<T>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.Serialize{T}(Stream, in T, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="Serialize{T, TProvider}(MessagePackSerializer, Stream, in T, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static void Serialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(this MessagePackSerializer self, Stream stream, in T? value, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		Requires.NotNull(self).Serialize(stream, value, ResolveTypeShapeOrThrow<T>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.Deserialize{T}(ref MessagePackReader, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="Deserialize{T, TProvider}(MessagePackSerializer, ref MessagePackReader, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static T? Deserialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(this MessagePackSerializer self, ref MessagePackReader reader, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return Requires.NotNull(self).Deserialize(ref reader, ResolveTypeShapeOrThrow<T>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.Deserialize{T}(ReadOnlyMemory{byte}, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="Deserialize{T, TProvider}(MessagePackSerializer, ReadOnlyMemory{byte}, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static T? Deserialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(this MessagePackSerializer self, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return Requires.NotNull(self).Deserialize(bytes, ResolveTypeShapeOrThrow<T>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.Deserialize{T}(in ReadOnlySequence{byte}, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="Deserialize{T, TProvider}(MessagePackSerializer, in ReadOnlySequence{byte}, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static T? Deserialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(this MessagePackSerializer self, scoped in ReadOnlySequence<byte> bytes, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return Requires.NotNull(self).Deserialize(bytes, ResolveTypeShapeOrThrow<T>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.Deserialize{T}(Stream, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="Deserialize{T, TProvider}(MessagePackSerializer, Stream, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static T? Deserialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(this MessagePackSerializer self, Stream stream, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return Requires.NotNull(self).Deserialize(stream, ResolveTypeShapeOrThrow<T>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializeAsync{T}(PipeReader, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="DeserializeAsync{T, TProvider}(MessagePackSerializer, PipeReader, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static ValueTask<T?> DeserializeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(this MessagePackSerializer self, PipeReader reader, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return Requires.NotNull(self).DeserializeAsync(reader, ResolveTypeShapeOrThrow<T>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializeEnumerableAsync{T}(PipeReader, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="DeserializeEnumerableAsync{T, TProvider}(MessagePackSerializer, PipeReader, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static IAsyncEnumerable<T?> DeserializeEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(this MessagePackSerializer self, PipeReader reader, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return Requires.NotNull(self).DeserializeEnumerableAsync(reader, ResolveTypeShapeOrThrow<T>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializePathEnumerableAsync{T, TElement}(PipeReader, ITypeShape{T}, MessagePackSerializer.StreamingEnumerationOptions{T, TElement}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="DeserializePathEnumerableAsync{T, TElement, TProvider}(MessagePackSerializer, PipeReader, MessagePackSerializer.StreamingEnumerationOptions{T, TElement}, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static IAsyncEnumerable<TElement?> DeserializePathEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement>(this MessagePackSerializer self, PipeReader reader, MessagePackSerializer.StreamingEnumerationOptions<T, TElement> options, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return Requires.NotNull(self).DeserializePathEnumerableAsync(reader, ResolveTypeShapeOrThrow<T>(self.ConverterCache), options, cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializeAsync{T}(Stream, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="DeserializeAsync{T, TProvider}(MessagePackSerializer, Stream, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static ValueTask<T?> DeserializeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(this MessagePackSerializer self, Stream stream, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return Requires.NotNull(self).DeserializeAsync(stream, ResolveTypeShapeOrThrow<T>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializeEnumerableAsync{T}(Stream, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="DeserializeEnumerableAsync{T, TProvider}(MessagePackSerializer, Stream, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static IAsyncEnumerable<T?> DeserializeEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(this MessagePackSerializer self, Stream stream, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return Requires.NotNull(self).DeserializeEnumerableAsync(stream, ResolveTypeShapeOrThrow<T>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializePathEnumerableAsync{T, TElement}(Stream, ITypeShape{T}, MessagePackSerializer.StreamingEnumerationOptions{T, TElement}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="DeserializePathEnumerableAsync{T, TElement, TProvider}(MessagePackSerializer, Stream, MessagePackSerializer.StreamingEnumerationOptions{T, TElement}, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static IAsyncEnumerable<TElement?> DeserializePathEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement>(this MessagePackSerializer self, Stream stream, MessagePackSerializer.StreamingEnumerationOptions<T, TElement> options, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return Requires.NotNull(self).DeserializePathEnumerableAsync(stream, ResolveTypeShapeOrThrow<T>(self.ConverterCache), options, cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializePath{T, TElement}(ref MessagePackReader, ITypeShape{T}, in MessagePackSerializer.DeserializePathOptions{T, TElement}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="DeserializePath{T, TElement, TProvider}(MessagePackSerializer, ref MessagePackReader, in MessagePackSerializer.DeserializePathOptions{T, TElement}, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static TElement? DeserializePath<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement>(this MessagePackSerializer self, ref MessagePackReader reader, in MessagePackSerializer.DeserializePathOptions<T, TElement> options, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return Requires.NotNull(self).DeserializePath(ref reader, ResolveTypeShapeOrThrow<T>(self.ConverterCache), options, cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializePath{T, TElement}(ReadOnlyMemory{byte}, ITypeShape{T}, in MessagePackSerializer.DeserializePathOptions{T, TElement}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="DeserializePath{T, TElement, TProvider}(MessagePackSerializer, ReadOnlyMemory{byte}, in MessagePackSerializer.DeserializePathOptions{T, TElement}, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static TElement? DeserializePath<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement>(this MessagePackSerializer self, ReadOnlyMemory<byte> bytes, in MessagePackSerializer.DeserializePathOptions<T, TElement> options, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return Requires.NotNull(self).DeserializePath(bytes, ResolveTypeShapeOrThrow<T>(self.ConverterCache), options, cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializePath{T, TElement}(in ReadOnlySequence{byte}, ITypeShape{T}, in MessagePackSerializer.DeserializePathOptions{T, TElement}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="DeserializePath{T, TElement, TProvider}(MessagePackSerializer, in ReadOnlySequence{byte}, in MessagePackSerializer.DeserializePathOptions{T, TElement}, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static TElement? DeserializePath<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement>(this MessagePackSerializer self, scoped in ReadOnlySequence<byte> bytes, in MessagePackSerializer.DeserializePathOptions<T, TElement> options, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return Requires.NotNull(self).DeserializePath(bytes, ResolveTypeShapeOrThrow<T>(self.ConverterCache), options, cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializePath{T, TElement}(Stream, ITypeShape{T}, in MessagePackSerializer.DeserializePathOptions{T, TElement}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="DeserializePath{T, TElement, TProvider}(MessagePackSerializer, Stream, in MessagePackSerializer.DeserializePathOptions{T, TElement}, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static TElement? DeserializePath<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement>(this MessagePackSerializer self, Stream stream, in MessagePackSerializer.DeserializePathOptions<T, TElement> options, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return Requires.NotNull(self).DeserializePath(stream, ResolveTypeShapeOrThrow<T>(self.ConverterCache), options, cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.SerializeAsync{T}(PipeWriter, T, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="SerializeAsync{T, TProvider}(MessagePackSerializer, PipeWriter, in T, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static ValueTask SerializeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(this MessagePackSerializer self, PipeWriter writer, in T? value, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return Requires.NotNull(self).SerializeAsync(writer, value, ResolveTypeShapeOrThrow<T>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.SerializeAsync{T}(Stream, T, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="SerializeAsync{T, TProvider}(MessagePackSerializer, Stream, in T, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static ValueTask SerializeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(this MessagePackSerializer self, Stream stream, in T? value, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return Requires.NotNull(self).SerializeAsync(stream, value, ResolveTypeShapeOrThrow<T>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.SerializeEnumerableAsync{T}(PipeWriter, IAsyncEnumerable{T}, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="SerializeEnumerableAsync{T, TProvider}(MessagePackSerializer, PipeWriter, IAsyncEnumerable{T}, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static ValueTask SerializeEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(this MessagePackSerializer self, PipeWriter writer, IAsyncEnumerable<T?> values, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return Requires.NotNull(self).SerializeEnumerableAsync(writer, values, ResolveTypeShapeOrThrow<T>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.SerializeEnumerableAsync{T}(Stream, IAsyncEnumerable{T}, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="T"/> is decorated with the <see cref="GenerateShapeAttribute"/>.
	/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="SerializeEnumerableAsync{T, TProvider}(MessagePackSerializer, Stream, IAsyncEnumerable{T}, CancellationToken)"/> instead,
	/// or use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static ValueTask SerializeEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(this MessagePackSerializer self, Stream stream, IAsyncEnumerable<T?> values, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		return Requires.NotNull(self).SerializeEnumerableAsync(stream, values, ResolveTypeShapeOrThrow<T>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.Serialize{T}(ref MessagePackWriter, in T, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static void Serialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, ref MessagePackWriter writer, in T? value, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		Requires.NotNull(self).Serialize(ref writer, value, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.Serialize{T}(in T, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static byte[] Serialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, in T? value, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return Requires.NotNull(self).Serialize(value, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.Serialize{T}(IBufferWriter{byte}, in T, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static void Serialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, IBufferWriter<byte> writer, in T? value, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		Requires.NotNull(self).Serialize(writer, value, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.Serialize{T}(Stream, in T, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static void Serialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, Stream stream, in T? value, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		Requires.NotNull(self).Serialize(stream, value, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.Deserialize{T}(ref MessagePackReader, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static T? Deserialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, ref MessagePackReader reader, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return Requires.NotNull(self).Deserialize(ref reader, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.Deserialize{T}(ReadOnlyMemory{byte}, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static T? Deserialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return Requires.NotNull(self).Deserialize(bytes, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.Deserialize{T}(in ReadOnlySequence{byte}, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static T? Deserialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, scoped in ReadOnlySequence<byte> bytes, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return Requires.NotNull(self).Deserialize(bytes, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.Deserialize{T}(Stream, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static T? Deserialize<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, Stream stream, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return Requires.NotNull(self).Deserialize(stream, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializeAsync{T}(PipeReader, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static ValueTask<T?> DeserializeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, PipeReader reader, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return Requires.NotNull(self).DeserializeAsync(reader, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializeEnumerableAsync{T}(PipeReader, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static IAsyncEnumerable<T?> DeserializeEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, PipeReader reader, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return Requires.NotNull(self).DeserializeEnumerableAsync(reader, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializePathEnumerableAsync{T, TElement}(PipeReader, ITypeShape{T}, MessagePackSerializer.StreamingEnumerationOptions{T, TElement}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static IAsyncEnumerable<TElement?> DeserializePathEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, PipeReader reader, MessagePackSerializer.StreamingEnumerationOptions<T, TElement> options, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return Requires.NotNull(self).DeserializePathEnumerableAsync(reader, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), options, cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializeAsync{T}(Stream, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static ValueTask<T?> DeserializeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, Stream stream, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return Requires.NotNull(self).DeserializeAsync(stream, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializeEnumerableAsync{T}(Stream, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static IAsyncEnumerable<T?> DeserializeEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, Stream stream, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return Requires.NotNull(self).DeserializeEnumerableAsync(stream, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializePathEnumerableAsync{T, TElement}(Stream, ITypeShape{T}, MessagePackSerializer.StreamingEnumerationOptions{T, TElement}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static IAsyncEnumerable<TElement?> DeserializePathEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, Stream stream, MessagePackSerializer.StreamingEnumerationOptions<T, TElement> options, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return Requires.NotNull(self).DeserializePathEnumerableAsync(stream, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), options, cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializePath{T, TElement}(ref MessagePackReader, ITypeShape{T}, in MessagePackSerializer.DeserializePathOptions{T, TElement}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static TElement? DeserializePath<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, ref MessagePackReader reader, in MessagePackSerializer.DeserializePathOptions<T, TElement> options, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return Requires.NotNull(self).DeserializePath(ref reader, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), options, cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializePath{T, TElement}(ReadOnlyMemory{byte}, ITypeShape{T}, in MessagePackSerializer.DeserializePathOptions{T, TElement}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static TElement? DeserializePath<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, ReadOnlyMemory<byte> bytes, in MessagePackSerializer.DeserializePathOptions<T, TElement> options, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return Requires.NotNull(self).DeserializePath(bytes, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), options, cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializePath{T, TElement}(in ReadOnlySequence{byte}, ITypeShape{T}, in MessagePackSerializer.DeserializePathOptions{T, TElement}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static TElement? DeserializePath<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, scoped in ReadOnlySequence<byte> bytes, in MessagePackSerializer.DeserializePathOptions<T, TElement> options, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return Requires.NotNull(self).DeserializePath(bytes, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), options, cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.DeserializePath{T, TElement}(Stream, ITypeShape{T}, in MessagePackSerializer.DeserializePathOptions{T, TElement}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static TElement? DeserializePath<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TElement, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, Stream stream, in MessagePackSerializer.DeserializePathOptions<T, TElement> options, CancellationToken cancellationToken = default)
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		GeneratedObjectConverterFacts.PreserveFactory<TElement>();
		return Requires.NotNull(self).DeserializePath(stream, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), options, cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.SerializeAsync{T}(PipeWriter, T, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static ValueTask SerializeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, PipeWriter writer, in T? value, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return Requires.NotNull(self).SerializeAsync(writer, value, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.SerializeAsync{T}(Stream, T, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static ValueTask SerializeAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, Stream stream, in T? value, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return Requires.NotNull(self).SerializeAsync(stream, value, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.SerializeEnumerableAsync{T}(PipeWriter, IAsyncEnumerable{T}, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static ValueTask SerializeEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, PipeWriter writer, IAsyncEnumerable<T?> values, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return Requires.NotNull(self).SerializeEnumerableAsync(writer, values, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), cancellationToken);
	}

	/// <inheritdoc cref="MessagePackSerializer.SerializeEnumerableAsync{T}(Stream, IAsyncEnumerable{T}, ITypeShape{T}, CancellationToken)" />
	/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
	/// <remarks>
	/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
	/// Use an overload that accepts a <see cref="ITypeShape{T}"/> for an option that does not require source generation.
	/// </remarks>
#pragma warning disable RS0027 // optional parameter on a method with overloads
	[ExcludeFromCodeCoverage]
#if NET
	[PreferDotNetAlternativeApi(MessagePackSerializer.PreferTypeConstrainedInstanceOverloads)]
	[EditorBrowsable(EditorBrowsableState.Never)]
#endif
	public static ValueTask SerializeEnumerableAsync<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>(this MessagePackSerializer self, Stream stream, IAsyncEnumerable<T?> values, CancellationToken cancellationToken = default)
#pragma warning restore RS0027 // optional parameter on a method with overloads
	{
		GeneratedObjectConverterFacts.PreserveFactory<T>();
		GeneratedObjectConverterFacts.PreserveProviderFactories<TProvider>();
		return Requires.NotNull(self).SerializeEnumerableAsync(stream, values, ResolveTypeShapeOrThrow<T, TProvider>(self.ConverterCache), cancellationToken);
	}
}
