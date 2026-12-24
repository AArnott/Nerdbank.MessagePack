// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

// This file was originally derived from https://github.com/MessagePack-CSharp/MessagePack-CSharp/
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Nerdbank.MessagePack;

/// <summary>
/// A primitive types reader for the MessagePack format.
/// </summary>
/// <remarks>
/// <see href="https://github.com/msgpack/msgpack/blob/master/spec.md">The MessagePack spec.</see>.
/// </remarks>
/// <exception cref="MessagePackSerializationException">Thrown when reading methods fail due to invalid data.</exception>
/// <exception cref="EndOfStreamException">Thrown by reading methods when there are not enough bytes to read the required value.</exception>
public ref partial struct MessagePackReader
{
	/// <summary>
	/// The reader over the sequence.
	/// </summary>
	private MessagePackStreamingReader streamingReader;

	/// <inheritdoc cref="MessagePackReader(in ReadOnlySequence{byte})"/>
	public MessagePackReader(ReadOnlyMemory<byte> msgpack)
		: this()
	{
		// Array-backed memory is the common case, and constructing the sequence from the array avoids a type check for a MemoryManager.
		this.streamingReader.InitializeComplete(MemoryMarshal.TryGetArray(msgpack, out ArraySegment<byte> segment) ? new ReadOnlySequence<byte>(segment.Array!, segment.Offset, segment.Count) : new ReadOnlySequence<byte>(msgpack));
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="MessagePackReader"/> struct.
	/// </summary>
	/// <param name="msgpack">The sequence to read from.</param>
	public MessagePackReader(scoped in ReadOnlySequence<byte> msgpack)
		: this()
	{
		this.streamingReader.InitializeComplete(msgpack);
	}

	/// <summary>
	/// Gets the <see cref="ReadOnlySequence{T}"/> originally supplied to the constructor.
	/// </summary>
	public ReadOnlySequence<byte> Sequence => this.streamingReader.SequenceReader.Sequence;

	/// <summary>
	/// Gets the current position of the reader within <see cref="Sequence"/>.
	/// </summary>
	public SequencePosition Position => this.streamingReader.SequenceReader.Position;

	/// <summary>
	/// Gets the number of bytes consumed by the reader.
	/// </summary>
	public long Consumed => this.streamingReader.SequenceReader.Consumed;

	/// <summary>
	/// Gets a value indicating whether the reader is at the end of the sequence.
	/// </summary>
	public bool End => this.streamingReader.SequenceReader.End;

	/// <summary>
	/// Gets a value indicating whether the reader position is pointing at a nil value.
	/// </summary>
	/// <exception cref="EndOfStreamException">Thrown if the end of the sequence provided to the constructor is reached before the expected end of the data.</exception>
	public bool IsNil => this.NextCode == MessagePackCode.Nil;

	/// <summary>
	/// Gets the next message pack type to be read.
	/// </summary>
	public MessagePackType NextMessagePackType => MessagePackCode.ToMessagePackType(this.NextCode);

	/// <summary>
	/// Gets the type of the next MessagePack block.
	/// </summary>
	/// <exception cref="EndOfStreamException">Thrown if the end of the sequence provided to the constructor is reached before the expected end of the data.</exception>
	/// <remarks>
	/// See <see cref="MessagePackCode"/> for valid message pack codes and ranges.
	/// </remarks>
	public byte NextCode
	{
		get
		{
			return this.streamingReader.TryPeekNextCode(out byte code) switch
			{
				MessagePackPrimitives.DecodeResult.Success => code,
				MessagePackPrimitives.DecodeResult.EmptyBuffer or MessagePackPrimitives.DecodeResult.InsufficientBuffer => throw ThrowNotEnoughBytesException(),
				_ => throw ThrowUnreachable(),
			};
		}
	}

	/// <inheritdoc cref="MessagePackStreamingReader.ExpectedRemainingStructures"/>
	internal ulong ExpectedRemainingStructures
	{
		get => this.streamingReader.ExpectedRemainingStructures;
		set => this.streamingReader.ExpectedRemainingStructures = value;
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="MessagePackReader"/> struct,
	/// with the same settings as this one, but with its own buffer to read from.
	/// </summary>
	/// <param name="readOnlySequence">The sequence to read from.</param>
	/// <returns>The new reader.</returns>
	public MessagePackReader Clone(scoped in ReadOnlySequence<byte> readOnlySequence) => new MessagePackReader(readOnlySequence);

	/// <summary>
	/// Creates a new <see cref="MessagePackReader"/> at this reader's current position.
	/// The two readers may then be used independently without impacting each other.
	/// </summary>
	/// <returns>A new <see cref="MessagePackReader"/>.</returns>
	/// <devremarks>
	/// Since this is a struct, copying it completely is as simple as returning itself
	/// from a property that isn't a "ref return" property.
	/// </devremarks>
	public MessagePackReader CreatePeekReader() => this;

	/// <summary>
	/// Advances the reader to the next MessagePack structure to be read.
	/// </summary>
	/// <param name="context">Serialization context. Used for the stack guard.</param>
	/// <remarks>
	/// The entire structure is skipped, including content of maps or arrays, or any other type with payloads.
	/// To get the raw MessagePack sequence that was skipped, use <see cref="ReadRaw(SerializationContext)"/> instead.
	/// </remarks>
	public void Skip(SerializationContext context) => ThrowInsufficientBufferUnless(this.TrySkip(context));

	/// <summary>
	/// Reads a <see cref="MessagePackCode.Nil"/> value.
	/// </summary>
	/// <returns>
	/// Always a <see langword="null"/> value.
	/// </returns>
	public object? ReadNil()
	{
		switch (this.streamingReader.TryReadNil())
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return null;
			case MessagePackPrimitives.DecodeResult.TokenMismatch:
				throw ThrowInvalidCode(this.NextCode);
			default:
				throw ThrowNotEnoughBytesException();
		}
	}

	/// <summary>
	/// Reads nil if it is the next token.
	/// </summary>
	/// <returns><see langword="true"/> if the next token was nil; <see langword="false"/> otherwise.</returns>
	/// <exception cref="EndOfStreamException">Thrown if the end of the sequence provided to the constructor is reached before the expected end of the data.</exception>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool TryReadNil()
	{
		switch (this.streamingReader.TryReadNil())
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return true;
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
				throw ThrowNotEnoughBytesException();
			default:
				return false;
		}
	}

	/// <summary>
	/// Reads a sequence of bytes without any decoding.
	/// </summary>
	/// <param name="length"><inheritdoc cref="MessagePackStreamingReader.TryReadRaw(long, out RawMessagePack)" path="/param[@name='length']"/></param>
	/// <returns>
	/// The raw MessagePack sequence, taken as a slice from the <see cref="Sequence"/>.
	/// The caller should copy any data that must out-live its underlying buffers using <see cref="RawMessagePack.ToOwned()" />.
	/// </returns>
	public RawMessagePack ReadRaw(long length)
	{
		switch (this.streamingReader.TryReadRaw(length, out RawMessagePack result))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return result;
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				throw ThrowNotEnoughBytesException();
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Reads the next MessagePack structure.
	/// </summary>
	/// <param name="context">The serialization context. Used for the stack guard.</param>
	/// <returns>
	/// The raw MessagePack sequence, taken as a slice from the <see cref="Sequence"/>.
	/// The caller should copy any data that must out-live its underlying buffers using <see cref="RawMessagePack.ToOwned()" />.
	/// </returns>
	/// <remarks>
	/// The entire structure is read, including content of maps or arrays, or any other type with payloads.
	/// </remarks>
	public RawMessagePack ReadRaw(SerializationContext context)
	{
		SequencePosition initialPosition = this.Position;
		this.Skip(context);
		return (RawMessagePack)this.Sequence.Slice(initialPosition, this.Position);
	}

	/// <inheritdoc cref="ReadArrayHeaderUInt32"/>
	/// <exception cref="OverflowException">Thrown if the value exceeds <see cref="int.MaxValue"/>.</exception>
	public int ReadArrayHeader()
	{
		ThrowInsufficientBufferUnless(this.TryReadArrayHeader(out int count));

		// Protect against corrupted or mischievous data that may lead to allocating way too much memory.
		// We allow for each element to be the minimal 1 byte in size, and require that the buffer still
		// hold that many bytes beyond those already promised to containers we are nested within.
		// Formatters that know each element is larger can optionally add a stronger check.
		ThrowInsufficientBufferUnless(this.streamingReader.TryReserveMinimumChildBytes(count));
		return count;
	}

	/// <summary>
	/// Read an array header from
	/// <see cref="MessagePackCode.Array16"/>,
	/// <see cref="MessagePackCode.Array32"/>, or
	/// some built-in code between <see cref="MessagePackCode.MinFixArray"/> and <see cref="MessagePackCode.MaxFixArray"/>.
	/// </summary>
	/// <returns>The number of elements in the array.</returns>
	/// <exception cref="EndOfStreamException">
	/// Thrown if the header cannot be read in the bytes left in the <see cref="Sequence"/>
	/// or if it is clear that there are insufficient bytes remaining after the header to include all the elements the header claims to be there.
	/// </exception>
	/// <exception cref="MessagePackSerializationException">Thrown if a code other than an array header is encountered.</exception>
	/// <remarks>
	/// <para>
	/// The remaining-bytes check considers <em>all</em> containers whose headers have been read but whose
	/// contents have not yet been consumed, so the same trailing bytes cannot serve as evidence that the
	/// elements of several nested containers exist. This bounds the memory a malformed payload can cause
	/// to be allocated by the size of the payload itself.
	/// </para>
	/// <para>
	/// For better security, implementations of <see cref="MessagePackConverter.ReadObject(ref MessagePackReader, SerializationContext)"/>
	/// should consider capping initial memory allocation to <see cref="SecuritySettings.MaxCollectionPreallocation"/>,
	/// allowing the memory to grow as data is actually encountered in the msgpack stream to avoid memory amplification vulnerabilities.
	/// </para>
	/// </remarks>
	public uint ReadArrayHeaderUInt32()
	{
		ThrowInsufficientBufferUnless(this.TryReadArrayHeader(out uint count));

		// Protect against corrupted or mischievous data that may lead to allocating way too much memory.
		// We allow for each element to be the minimal 1 byte in size, and require that the buffer still
		// hold that many bytes beyond those already promised to containers we are nested within.
		// Formatters that know each element is larger can optionally add a stronger check.
		ThrowInsufficientBufferUnless(this.streamingReader.TryReserveMinimumChildBytes(count));

		return count;
	}

	/// <inheritdoc cref="TryReadArrayHeader(out uint)"/>
	/// <exception cref="OverflowException">Thrown if the value exceeds <see cref="int.MaxValue"/>.</exception>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public bool TryReadArrayHeader(out int count)
	{
		switch (this.streamingReader.TryReadArrayHeader(out count))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return true;
			case MessagePackPrimitives.DecodeResult.TokenMismatch:
				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				return false;
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Reads an array header from
	/// <see cref="MessagePackCode.Array16"/>,
	/// <see cref="MessagePackCode.Array32"/>, or
	/// some built-in code between <see cref="MessagePackCode.MinFixArray"/> and <see cref="MessagePackCode.MaxFixArray"/>
	/// if there is sufficient buffer to read it.
	/// </summary>
	/// <param name="count">Receives the number of elements in the array if the entire array header could be read.</param>
	/// <returns><see langword="true"/> if there was sufficient buffer and an array header was found; <see langword="false"/> if the buffer incompletely describes an array header.</returns>
	/// <exception cref="MessagePackSerializationException">Thrown if a code other than an array header is encountered.</exception>
	/// <remarks>
	/// Unlike <see cref="ReadArrayHeader()"/>, this method does <em>not</em> verify that the buffer could possibly
	/// contain the declared number of elements. Callers must not allocate storage proportional to
	/// <paramref name="count"/>, since a small payload can declare an arbitrarily large count.
	/// </remarks>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	[OverloadResolutionPriority(10)]
	public bool TryReadArrayHeader(out uint count)
	{
		switch (this.streamingReader.TryReadArrayHeader(out count))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return true;
			case MessagePackPrimitives.DecodeResult.TokenMismatch:
				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				return false;
			default:
				throw ThrowUnreachable();
		}
	}

	/// <inheritdoc cref="ReadMapHeaderUInt32"/>
	/// <exception cref="OverflowException">Thrown if the value exceeds <see cref="int.MaxValue"/>.</exception>
	public int ReadMapHeader()
	{
		ThrowInsufficientBufferUnless(this.TryReadMapHeader(out int count));

		// Protect against corrupted or mischievous data that may lead to allocating way too much memory.
		// We allow for each primitive to be the minimal 1 byte in size, and we have a key=value map, so that's 2 bytes.
		// The buffer must still hold that many bytes beyond those already promised to containers we are nested within.
		// Formatters that know each element is larger can optionally add a stronger check.
		ThrowInsufficientBufferUnless(this.streamingReader.TryReserveMinimumChildBytes((long)count * 2));
		return count;
	}

	/// <summary>
	/// Read a map header from
	/// <see cref="MessagePackCode.Map16"/>,
	/// <see cref="MessagePackCode.Map32"/>, or
	/// some built-in code between <see cref="MessagePackCode.MinFixMap"/> and <see cref="MessagePackCode.MaxFixMap"/>.
	/// </summary>
	/// <returns>The number of key=value pairs in the map.</returns>
	/// <exception cref="EndOfStreamException">
	/// Thrown if the header cannot be read in the bytes left in the <see cref="Sequence"/>
	/// or if it is clear that there are insufficient bytes remaining after the header to include all the elements the header claims to be there.
	/// </exception>
	/// <exception cref="MessagePackSerializationException">Thrown if a code other than an map header is encountered.</exception>
	/// <remarks>
	/// <para>
	/// The remaining-bytes check considers <em>all</em> containers whose headers have been read but whose
	/// contents have not yet been consumed, so the same trailing bytes cannot serve as evidence that the
	/// elements of several nested containers exist. This bounds the memory a malformed payload can cause
	/// to be allocated by the size of the payload itself.
	/// </para>
	/// <para>
	/// For better security, implementations of <see cref="MessagePackConverter.ReadObject(ref MessagePackReader, SerializationContext)"/>
	/// should consider capping initial memory allocation to <see cref="SecuritySettings.MaxCollectionPreallocation"/>,
	/// allowing the memory to grow as data is actually encountered in the msgpack stream to avoid memory amplification vulnerabilities.
	/// </para>
	/// </remarks>
	public uint ReadMapHeaderUInt32()
	{
		ThrowInsufficientBufferUnless(this.TryReadMapHeader(out uint count));

		// Protect against corrupted or mischievous data that may lead to allocating way too much memory.
		// We allow for each primitive to be the minimal 1 byte in size, and we have a key=value map, so that's 2 bytes.
		// The buffer must still hold that many bytes beyond those already promised to containers we are nested within.
		// Formatters that know each element is larger can optionally add a stronger check.
		ThrowInsufficientBufferUnless(this.streamingReader.TryReserveMinimumChildBytes(2L * count));

		return count;
	}

	/// <inheritdoc cref="TryReadMapHeader(out uint)"/>
	/// <exception cref="OverflowException">Thrown if the value exceeds <see cref="int.MaxValue"/>.</exception>
	public bool TryReadMapHeader(out int count)
	{
		switch (this.streamingReader.TryReadMapHeader(out count))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return true;
			case MessagePackPrimitives.DecodeResult.TokenMismatch:
				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				return false;
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Reads a map header from
	/// <see cref="MessagePackCode.Map16"/>,
	/// <see cref="MessagePackCode.Map32"/>, or
	/// some built-in code between <see cref="MessagePackCode.MinFixMap"/> and <see cref="MessagePackCode.MaxFixMap"/>
	/// if there is sufficient buffer to read it.
	/// </summary>
	/// <param name="count">Receives the number of key=value pairs in the map if the entire map header can be read.</param>
	/// <returns><see langword="true"/> if there was sufficient buffer and a map header was found; <see langword="false"/> if the buffer incompletely describes an map header.</returns>
	/// <exception cref="MessagePackSerializationException">Thrown if a code other than an map header is encountered.</exception>
	/// <remarks>
	/// Unlike <see cref="ReadMapHeader()"/>, this method does <em>not</em> verify that the buffer could possibly
	/// contain the declared number of entries. Callers must not allocate storage proportional to
	/// <paramref name="count"/>, since a small payload can declare an arbitrarily large count.
	/// </remarks>
	[OverloadResolutionPriority(10)]
	public bool TryReadMapHeader(out uint count)
	{
		switch (this.streamingReader.TryReadMapHeader(out count))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return true;
			case MessagePackPrimitives.DecodeResult.TokenMismatch:
				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				return false;
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Reads a boolean value from either a <see cref="MessagePackCode.False"/> or <see cref="MessagePackCode.True"/>.
	/// </summary>
	/// <returns>The value.</returns>
	public bool ReadBoolean()
	{
		switch (this.streamingReader.TryRead(out bool value))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return value;
			case MessagePackPrimitives.DecodeResult.TokenMismatch:
				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				throw ThrowNotEnoughBytesException();
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Reads a <see cref="char"/> from any of:
	/// <see cref="MessagePackCode.UInt8"/>,
	/// <see cref="MessagePackCode.UInt16"/>,
	/// or anything between <see cref="MessagePackCode.MinFixInt"/> and <see cref="MessagePackCode.MaxFixInt"/>.
	/// </summary>
	/// <returns>A character.</returns>
	public char ReadChar() => (char)this.ReadUInt16();

	/// <summary>
	/// Reads an <see cref="float"/> value from any value encoded with:
	/// <see cref="MessagePackCode.Float32"/>,
	/// <see cref="MessagePackCode.Int8"/>,
	/// <see cref="MessagePackCode.Int16"/>,
	/// <see cref="MessagePackCode.Int32"/>,
	/// <see cref="MessagePackCode.Int64"/>,
	/// <see cref="MessagePackCode.UInt8"/>,
	/// <see cref="MessagePackCode.UInt16"/>,
	/// <see cref="MessagePackCode.UInt32"/>,
	/// <see cref="MessagePackCode.UInt64"/>,
	/// or some value between <see cref="MessagePackCode.MinNegativeFixInt"/> and <see cref="MessagePackCode.MaxNegativeFixInt"/>,
	/// or some value between <see cref="MessagePackCode.MinFixInt"/> and <see cref="MessagePackCode.MaxFixInt"/>.
	/// </summary>
	/// <returns>The value.</returns>
	public unsafe float ReadSingle()
	{
		switch (this.streamingReader.TryRead(out float value))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return value;
				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				throw ThrowNotEnoughBytesException();
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Reads an <see cref="double"/> value from any value encoded with:
	/// <see cref="MessagePackCode.Float64"/>,
	/// <see cref="MessagePackCode.Float32"/>,
	/// <see cref="MessagePackCode.Int8"/>,
	/// <see cref="MessagePackCode.Int16"/>,
	/// <see cref="MessagePackCode.Int32"/>,
	/// <see cref="MessagePackCode.Int64"/>,
	/// <see cref="MessagePackCode.UInt8"/>,
	/// <see cref="MessagePackCode.UInt16"/>,
	/// <see cref="MessagePackCode.UInt32"/>,
	/// <see cref="MessagePackCode.UInt64"/>,
	/// or some value between <see cref="MessagePackCode.MinNegativeFixInt"/> and <see cref="MessagePackCode.MaxNegativeFixInt"/>,
	/// or some value between <see cref="MessagePackCode.MinFixInt"/> and <see cref="MessagePackCode.MaxFixInt"/>.
	/// </summary>
	/// <returns>The value.</returns>
	public unsafe double ReadDouble()
	{
		switch (this.streamingReader.TryRead(out double value))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return value;
				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				throw ThrowNotEnoughBytesException();
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Reads a <see cref="DateTime"/> from a value encoded with
	/// <see cref="MessagePackCode.FixExt4"/>,
	/// <see cref="MessagePackCode.FixExt8"/>, or
	/// <see cref="MessagePackCode.Ext8"/>.
	/// Expects extension type code <see cref="ReservedMessagePackExtensionTypeCode.DateTime"/>.
	/// </summary>
	/// <returns>The value.</returns>
	/// <exception cref="MessagePackSerializationException">
	/// Thrown when the next value is not a timestamp extension, or when the timestamp is outside the range
	/// <see cref="DateTime"/> can represent
	/// (<c>0001-01-01T00:00:00.0000000Z</c> through <c>9999-12-31T23:59:59.9999999Z</c>).
	/// </exception>
	public DateTime ReadDateTime()
	{
		switch (this.streamingReader.TryRead(out DateTime value))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return value;
			case MessagePackPrimitives.DecodeResult.TokenMismatch:
				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				throw ThrowNotEnoughBytesException();
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Reads a <see cref="DateTime"/> from a value encoded with
	/// <see cref="MessagePackCode.FixExt4"/>,
	/// <see cref="MessagePackCode.FixExt8"/>,
	/// <see cref="MessagePackCode.Ext8"/>.
	/// Expects extension type code <see cref="ReservedMessagePackExtensionTypeCode.DateTime"/>.
	/// </summary>
	/// <param name="header">The extension header that was already read.</param>
	/// <returns>The value.</returns>
	/// <exception cref="MessagePackSerializationException">
	/// Thrown when <paramref name="header"/> is not a timestamp extension, or when the timestamp is outside the range
	/// <see cref="DateTime"/> can represent
	/// (<c>0001-01-01T00:00:00.0000000Z</c> through <c>9999-12-31T23:59:59.9999999Z</c>).
	/// </exception>
	public DateTime ReadDateTime(ExtensionHeader header)
	{
		switch (this.streamingReader.TryRead(header, out DateTime value))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return value;
			case MessagePackPrimitives.DecodeResult.TokenMismatch:
				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				throw ThrowNotEnoughBytesException();
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Reads a span of bytes, whose length is determined by a header of one of these types:
	/// <see cref="MessagePackCode.Bin8"/>,
	/// <see cref="MessagePackCode.Bin16"/>,
	/// <see cref="MessagePackCode.Bin32"/>,
	/// or to support OldSpec compatibility:
	/// <see cref="MessagePackCode.Str16"/>,
	/// <see cref="MessagePackCode.Str32"/>,
	/// or something between <see cref="MessagePackCode.MinFixStr"/> and <see cref="MessagePackCode.MaxFixStr"/>.
	/// </summary>
	/// <returns>
	/// A sequence of bytes, or <see langword="null"/> if the read token is <see cref="MessagePackCode.Nil"/>.
	/// The data is a slice from the original sequence passed to this reader's constructor.
	/// </returns>
	public ReadOnlySequence<byte>? ReadBytes()
	{
		switch (this.streamingReader.TryReadBinary(out ReadOnlySequence<byte> value))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return value;
			case MessagePackPrimitives.DecodeResult.TokenMismatch:
				if (this.TryReadNil())
				{
					return null;
				}

				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				throw ThrowNotEnoughBytesException();
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Reads a string of bytes, whose length is determined by a header of one of these types:
	/// <see cref="MessagePackCode.Str8"/>,
	/// <see cref="MessagePackCode.Str16"/>,
	/// <see cref="MessagePackCode.Str32"/>,
	/// or a code between <see cref="MessagePackCode.MinFixStr"/> and <see cref="MessagePackCode.MaxFixStr"/>.
	/// </summary>
	/// <returns>
	/// The sequence of bytes, or <see langword="null"/> if the read token is <see cref="MessagePackCode.Nil"/>.
	/// The data is a slice from the original sequence passed to this reader's constructor.
	/// </returns>
	/// <remarks>
	/// This method never allocates memory.
	/// </remarks>
	public ReadOnlySequence<byte>? ReadStringSequence()
	{
		switch (this.streamingReader.TryReadStringSequence(out ReadOnlySequence<byte> value))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return value;
			case MessagePackPrimitives.DecodeResult.TokenMismatch:
				if (this.TryReadNil())
				{
					return null;
				}

				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				throw ThrowNotEnoughBytesException();
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Reads a string of bytes, whose length is determined by a header of one of these types:
	/// <see cref="MessagePackCode.Str8"/>,
	/// <see cref="MessagePackCode.Str16"/>,
	/// <see cref="MessagePackCode.Str32"/>,
	/// or a code between <see cref="MessagePackCode.MinFixStr"/> and <see cref="MessagePackCode.MaxFixStr"/>.
	/// </summary>
	/// <param name="span">Receives the span to the string.</param>
	/// <returns>
	/// <see langword="true"/> if the string is contiguous in memory such that it could be set as a single span.
	/// <see langword="false"/> if the read token is <see cref="MessagePackCode.Nil"/> or the string is not in a contiguous span.
	/// </returns>
	/// <remarks>
	/// Callers should generally be prepared for a <see langword="false"/> result and failover to calling <see cref="ReadStringSequence"/>
	/// which can represent a <see langword="null"/> result and handle strings that are not contiguous in memory.
	/// </remarks>
	/// <exception cref="EndOfStreamException">If the buffer does not contain enough bytes to read the next msgpack token.</exception>
	/// <exception cref="MessagePackSerializationException">Thrown if <see cref="NextCode"/> is neither a string nor a nil.</exception>
	public bool TryReadStringSpan(out ReadOnlySpan<byte> span)
	{
		switch (this.streamingReader.TryReadStringSpan(out bool contiguous, out span))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return contiguous;
			case MessagePackPrimitives.DecodeResult.TokenMismatch:
				if (this.streamingReader.TryPeekNextCode(out byte code) == MessagePackPrimitives.DecodeResult.Success
					&& code == MessagePackCode.Nil)
				{
					span = default;
					return false;
				}

				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				throw ThrowNotEnoughBytesException();
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Reads a string of bytes, whose length is determined by a header of one of these types:
	/// <see cref="MessagePackCode.Str8"/>,
	/// <see cref="MessagePackCode.Str16"/>,
	/// <see cref="MessagePackCode.Str32"/>,
	/// or a code between <see cref="MessagePackCode.MinFixStr"/> and <see cref="MessagePackCode.MaxFixStr"/>.
	/// </summary>
	/// <returns>
	/// The UTF-8 bytes of the string.
	/// </returns>
	/// <remarks>
	/// This method <em>may</em> allocate memory if the string is not contiguous in memory.
	/// Use <see cref="TryReadStringSpan(out ReadOnlySpan{byte})"/> to avoid allocating memory while reading strings that are contiguous
	/// or to avoid throwing when the value is null.
	/// </remarks>
	/// <exception cref="EndOfStreamException">If the buffer does not contain enough bytes to read the next msgpack token.</exception>
	/// <exception cref="MessagePackSerializationException">Thrown if <see cref="NextCode"/> is not a string.</exception>
	public ReadOnlySpan<byte> ReadStringSpan()
	{
		switch (this.streamingReader.TryReadStringSpan(out bool contiguous, out ReadOnlySpan<byte> span))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return contiguous ? span : this.ReadStringSequence()!.Value.ToArray();
			case MessagePackPrimitives.DecodeResult.TokenMismatch:
				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				throw ThrowNotEnoughBytesException();
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Reads a string, whose length is determined by a header of one of these types:
	/// <see cref="MessagePackCode.Str8"/>,
	/// <see cref="MessagePackCode.Str16"/>,
	/// <see cref="MessagePackCode.Str32"/>,
	/// or a code between <see cref="MessagePackCode.MinFixStr"/> and <see cref="MessagePackCode.MaxFixStr"/>.
	/// </summary>
	/// <returns>A string, or <see langword="null"/> if the current msgpack token is <see cref="MessagePackCode.Nil"/>.</returns>
	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	public string? ReadString()
	{
		switch (this.streamingReader.TryRead(out string? value))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return value;
			case MessagePackPrimitives.DecodeResult.TokenMismatch:
				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				throw ThrowNotEnoughBytesException();
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Reads an extension format header, based on one of these codes:
	/// <see cref="MessagePackCode.FixExt1"/>,
	/// <see cref="MessagePackCode.FixExt2"/>,
	/// <see cref="MessagePackCode.FixExt4"/>,
	/// <see cref="MessagePackCode.FixExt8"/>,
	/// <see cref="MessagePackCode.FixExt16"/>,
	/// <see cref="MessagePackCode.Ext8"/>,
	/// <see cref="MessagePackCode.Ext16"/>, or
	/// <see cref="MessagePackCode.Ext32"/>.
	/// </summary>
	/// <returns>The extension header.</returns>
	/// <remarks>
	/// This call should always be followed by a successful call to <see cref="ReadRaw(long)"/>,
	/// with the length of bytes specified by <see cref="ExtensionHeader.Length"/> (even if zero), so that the overall structure can be recorded as read.
	/// </remarks>
	/// <exception cref="EndOfStreamException">
	/// Thrown if the header cannot be read in the bytes left in the <see cref="Sequence"/>
	/// or if it is clear that there are insufficient bytes remaining after the header to include all the bytes the header claims to be there.
	/// </exception>
	/// <exception cref="MessagePackSerializationException">Thrown if a code other than an extension format header is encountered.</exception>
	public ExtensionHeader ReadExtensionHeader()
	{
		ThrowInsufficientBufferUnless(this.TryReadExtensionHeader(out ExtensionHeader header));

		// Protect against corrupted or mischievous data that may lead to allocating way too much memory.
		ThrowInsufficientBufferUnless(this.streamingReader.SequenceReader.Remaining >= header.Length);

		return header;
	}

	/// <summary>
	/// Reads an extension format header, based on one of these codes:
	/// <see cref="MessagePackCode.FixExt1"/>,
	/// <see cref="MessagePackCode.FixExt2"/>,
	/// <see cref="MessagePackCode.FixExt4"/>,
	/// <see cref="MessagePackCode.FixExt8"/>,
	/// <see cref="MessagePackCode.FixExt16"/>,
	/// <see cref="MessagePackCode.Ext8"/>,
	/// <see cref="MessagePackCode.Ext16"/>, or
	/// <see cref="MessagePackCode.Ext32"/>
	/// if there is sufficient buffer to read it.
	/// </summary>
	/// <param name="extensionHeader">Receives the extension header if the remaining bytes in the <see cref="Sequence"/> fully describe the header.</param>
	/// <returns>A value indicating whether an extension header is fully represented at the reader's position.</returns>
	/// <exception cref="MessagePackSerializationException">Thrown if a code other than an extension format header is encountered.</exception>
	/// <remarks>
	/// This call should always be followed by a successful call to <see cref="ReadRaw(long)"/>,
	/// with the length of bytes specified by <see cref="ExtensionHeader.Length"/> (even if zero), so that the overall structure can be recorded as read.
	/// </remarks>
	public bool TryReadExtensionHeader(out ExtensionHeader extensionHeader)
	{
		switch (this.streamingReader.TryRead(out extensionHeader))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return true;
			case MessagePackPrimitives.DecodeResult.TokenMismatch:
				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				return false;
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Reads an extension format header and data, based on one of these codes:
	/// <see cref="MessagePackCode.FixExt1"/>,
	/// <see cref="MessagePackCode.FixExt2"/>,
	/// <see cref="MessagePackCode.FixExt4"/>,
	/// <see cref="MessagePackCode.FixExt8"/>,
	/// <see cref="MessagePackCode.FixExt16"/>,
	/// <see cref="MessagePackCode.Ext8"/>,
	/// <see cref="MessagePackCode.Ext16"/>, or
	/// <see cref="MessagePackCode.Ext32"/>.
	/// </summary>
	/// <returns>
	/// The extension format.
	/// The data is a slice from the original sequence passed to this reader's constructor.
	/// </returns>
	public Extension ReadExtension()
	{
		switch (this.streamingReader.TryRead(out Extension value))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return value;
			case MessagePackPrimitives.DecodeResult.TokenMismatch:
				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				throw ThrowNotEnoughBytesException();
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Throws an <see cref="MessagePackSerializationException"/> explaining an unexpected code was encountered.
	/// </summary>
	/// <param name="code">The code that was encountered.</param>
	/// <returns>Nothing. This method always throws.</returns>
	[DoesNotReturn]
	internal static Exception ThrowInvalidCode(byte code)
	{
		throw new MessagePackSerializationException(string.Format("Unexpected msgpack code {0} ({1}) encountered.", code, MessagePackCode.ToFormatName(code)))
		{
			Code = MessagePackSerializationException.ErrorCode.UnexpectedToken,
		};
	}

	/// <inheritdoc cref="ReadArrayHeader()"/>
	/// <param name="expected">The expected array length.</param>
	/// <exception cref="MessagePackSerializationException">Thrown if the actual array length does not match the <paramref name="expected"/> value.</exception>
	internal void ReadArrayHeader(uint expected)
	{
		uint count = this.ReadArrayHeaderUInt32();
		if (count != expected)
		{
			Throw(expected, count);
		}

		[DoesNotReturn]
		static void Throw(uint expected, uint actual) => throw new MessagePackSerializationException($"Expected array of length {expected}, but got {actual}.");
	}

	/// <inheritdoc cref="ReadMapHeader()"/>
	/// <param name="expected">The expected number of elements in the map.</param>
	/// <exception cref="MessagePackSerializationException">Thrown if the actual map size does not match the <paramref name="expected"/> value.</exception>
	internal void ReadMapHeader(uint expected)
	{
		uint count = this.ReadMapHeaderUInt32();
		if (count != expected)
		{
			Throw(expected, count);
		}

		[DoesNotReturn]
		static void Throw(uint expected, uint actual) => throw new MessagePackSerializationException($"Expected map of length {expected}, but got {actual}.");
	}

	/// <summary>
	/// Reads an extension, asserting that it bears a particular type code.
	/// </summary>
	/// <param name="expectedTypeCode">The expected value of the <see cref="ExtensionHeader.TypeCode"/>.</param>
	/// <returns>The body of the extension, if the type code matches.</returns>
	/// <exception cref="MessagePackSerializationException">If the reader is not positioned at an extension with the expected type code.</exception>
	internal ReadOnlySequence<byte> ReadExtension(sbyte expectedTypeCode)
	{
		Extension ext = this.ReadExtension();
		if (ext.TypeCode != expectedTypeCode)
		{
			throw new MessagePackSerializationException(string.Format("Unexpected extension type code {0} encountered. Expected {1}.", ext.TypeCode, expectedTypeCode))
			{
				Code = MessagePackSerializationException.ErrorCode.UnexpectedExtensionTypeCode,
			};
		}

		return ext.Data;
	}

	/// <summary>
	/// Advances the reader to the next MessagePack structure to be read.
	/// </summary>
	/// <param name="context">The serialization context. Used for the stack guard.</param>
	/// <returns><see langword="true"/> if the entire structure beginning at the current <see cref="Position"/> is found in the <see cref="Sequence"/>; <see langword="false"/> otherwise.</returns>
	/// <remarks>
	/// The entire structure is skipped, including content of maps or arrays, or any other type with payloads.
	/// To get the raw MessagePack sequence that was skipped, use <see cref="ReadRaw(SerializationContext)"/> instead.
	/// </remarks>
	internal bool TrySkip(SerializationContext context)
	{
		switch (this.streamingReader.TrySkip(ref context))
		{
			case MessagePackPrimitives.DecodeResult.Success:
				return true;
			case MessagePackPrimitives.DecodeResult.TokenMismatch:
				throw ThrowInvalidCode(this.NextCode);
			case MessagePackPrimitives.DecodeResult.EmptyBuffer:
			case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
				return false;
			default:
				throw ThrowUnreachable();
		}
	}

	/// <summary>
	/// Throws <see cref="EndOfStreamException"/> indicating that there aren't enough bytes remaining in the buffer to store
	/// the promised data.
	/// </summary>
	private static EndOfStreamException ThrowNotEnoughBytesException() => throw new EndOfStreamException();

	/// <summary>
	/// Throws <see cref="EndOfStreamException"/> if a condition is false.
	/// </summary>
	/// <param name="condition">A boolean value.</param>
	/// <exception cref="EndOfStreamException">Thrown if <paramref name="condition"/> is <see langword="false"/>.</exception>
	private static void ThrowInsufficientBufferUnless(bool condition)
	{
		if (!condition)
		{
			ThrowNotEnoughBytesException();
		}
	}

	[DoesNotReturn]
	private static Exception ThrowUnreachable() => throw new UnreachableException();
}
