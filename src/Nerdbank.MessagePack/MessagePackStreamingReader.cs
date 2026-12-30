// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO.Pipelines;
using System.Runtime.CompilerServices;
using DecodeResult = Nerdbank.MessagePack.MessagePackPrimitives.DecodeResult;

namespace Nerdbank.MessagePack;

/// <summary>
/// A msgpack decoder that returns error codes rather than throws exceptions
/// when the buffer is incomplete or the token type does not match expectations.
/// </summary>
/// <remarks>
/// All decoding methods on this struct return <see cref="DecodeResult"/>.
/// Callers <em>must</em> take care to observe this value and take appropriate action.
/// A common calling pattern is to call the decoding method within a <see langword="while"/> loop's expression
/// and use the <see cref="DecodeResultExtensions.NeedsMoreBytes(DecodeResult)"/>
/// extension method on the result.
/// The content of the loop should be a call to <see cref="FetchMoreBytesAsync"/> and to reconstruct
/// the reader using <see cref="MessagePackStreamingReader(in BufferRefresh)"/>.
/// </remarks>
/// <example>
/// <para>
/// The following snippet demonstrates a common pattern for properly reading with this type.
/// </para>
/// <code source="../../samples/cs/CustomConverters.cs" region="GetMoreBytesPattern" lang="C#" />
/// </example>
public ref partial struct MessagePackStreamingReader
{
	private readonly GetMoreBytesAsync? getMoreBytesAsync;
	private readonly object? getMoreBytesState;
	private SequenceReader<byte> reader;
	private ulong expectedRemainingStructures;

	/// <summary>
	/// The minimum number of encoded child bytes promised by container headers that have already been
	/// read but which have not yet been satisfied by actual consumption of the buffer.
	/// </summary>
	private long outstandingMinimumChildBytes;

	/// <summary>
	/// The value of <see cref="SequenceReader{T}.Consumed"/> when <see cref="outstandingMinimumChildBytes"/>
	/// was last reconciled.
	/// </summary>
	private long childBytesAccountingCheckpoint;

	/// <summary>
	/// A value indicating whether no more bytes can be expected once we reach the end of the current buffer.
	/// </summary>
	private bool eof;

	/// <summary>
	/// Initializes a new instance of the <see cref="MessagePackStreamingReader"/> struct
	/// that decodes from a complete buffer.
	/// </summary>
	/// <param name="sequence">The buffer to decode msgpack from. This buffer should be complete.</param>
	public MessagePackStreamingReader(scoped in ReadOnlySequence<byte> sequence)
		: this(sequence, null, null)
	{
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="MessagePackStreamingReader"/> struct
	/// that decodes from a buffer that may be initially incomplete.
	/// </summary>
	/// <param name="sequence">The buffer we have so far.</param>
	/// <param name="additionalBytesSource">A means to obtain more msgpack bytes when necessary.</param>
	/// <param name="getMoreBytesState">
	/// A value to provide to the <paramref name="getMoreBytesState"/> delegate.
	/// This facilitates reuse of a particular delegate across deserialization operations.
	/// </param>
	public MessagePackStreamingReader(scoped in ReadOnlySequence<byte> sequence, GetMoreBytesAsync? additionalBytesSource, object? getMoreBytesState)
	{
		this.reader = new SequenceReader<byte>(sequence);
		this.getMoreBytesAsync = additionalBytesSource;
		this.getMoreBytesState = getMoreBytesState;
		this.eof = additionalBytesSource is null;
	}

	/// <summary>
	/// Initializes a new instance of the <see cref="MessagePackStreamingReader"/> struct
	/// that resumes after an <see langword="await" /> operation.
	/// </summary>
	/// <param name="refresh">The data to reinitialize this ref struct.</param>
	public MessagePackStreamingReader(scoped in BufferRefresh refresh)
		: this(refresh.Buffer, refresh.GetMoreBytes, refresh.GetMoreBytesState)
	{
		this.CancellationToken = refresh.CancellationToken;
		this.eof = refresh.EndOfStream;
	}

	/// <summary>
	/// A delegate that can be used to get more bytes to complete the operation.
	/// </summary>
	/// <param name="state">A state object.</param>
	/// <param name="consumed">
	/// The position after the last consumed byte (i.e. the last byte from the original buffer that is not expected to be included to the new buffer).
	/// Any bytes at or following this position that were in the original buffer must be included to the buffer returned from this method.
	/// </param>
	/// <param name="examined">
	/// The position of the last examined byte.
	/// This should be passed to <see cref="PipeReader.AdvanceTo(SequencePosition, SequencePosition)"/>
	/// when applicable to ensure that the request to get more bytes is filled with actual more bytes rather than the existing buffer.
	/// </param>
	/// <param name="cancellationToken">A cancellation token.</param>
	/// <returns>The available buffer, which must contain more bytes than remained after <paramref name="consumed"/> if there are any more bytes to be had.</returns>
	public delegate ValueTask<ReadResult> GetMoreBytesAsync(object? state, SequencePosition consumed, SequencePosition examined, CancellationToken cancellationToken);

	/// <summary>
	/// Gets a token that may cancel deserialization.
	/// </summary>
	public CancellationToken CancellationToken { get; init; }

	/// <summary>
	/// Gets the reader's position within the current buffer.
	/// </summary>
	public SequencePosition Position => this.SequenceReader.Position;

	/// <summary>
	/// Gets the underlying <see cref="SequenceReader{T}"/>.
	/// </summary>
	[UnscopedRef]
	internal ref SequenceReader<byte> SequenceReader => ref this.reader;

	/// <summary>
	/// Gets or sets the number of structures that have been announced but not yet read.
	/// </summary>
	/// <remarks>
	/// At any point, skipping this number of structures should advance the reader to the end of the top-level structure it started at.
	/// </remarks>
	internal ulong ExpectedRemainingStructures
	{
		get => this.expectedRemainingStructures;
		set => this.expectedRemainingStructures = value;
	}

	/// <summary>
	/// Gets the error code to return when the buffer has insufficient bytes to finish a decode request.
	/// </summary>
	private DecodeResult InsufficientBytes => this.eof && this.SequenceReader.Sequence.IsEmpty ? DecodeResult.EmptyBuffer : DecodeResult.InsufficientBuffer;

	/// <summary>
	/// Peeks at the next msgpack byte without advancing the reader.
	/// </summary>
	/// <param name="code">When successful, receives the next msgpack byte.</param>
	/// <returns>The success or error code.</returns>
	public DecodeResult TryPeekNextCode(out byte code)
	{
		return this.reader.TryPeek(out code) ? DecodeResult.Success : this.InsufficientBytes;
	}

	/// <summary>
	/// Peeks at the next msgpack token type without advancing the reader.
	/// </summary>
	/// <param name="type">When successful, receives the next msgpack token type.</param>
	/// <returns>The success or error code.</returns>
	public DecodeResult TryPeekNextMessagePackType(out MessagePackType type)
	{
		if (this.reader.TryPeek(out byte code))
		{
			type = MessagePackCode.ToMessagePackType(code);
			return DecodeResult.Success;
		}

		type = default;
		return this.InsufficientBytes;
	}

	/// <summary>
	/// Reads the next token if it is <see cref="MessagePackType.Nil"/>.
	/// </summary>
	/// <returns>
	/// <see cref="DecodeResult.Success"/> if the token was nil and was read,
	/// <see cref="DecodeResult.TokenMismatch"/> if the token was not nil,
	/// or other error codes if the buffer is incomplete.
	/// </returns>
	public DecodeResult TryReadNil()
	{
		if (this.reader.TryPeek(out byte next))
		{
			if (next == MessagePackCode.Nil)
			{
				this.Advance(1);
				return DecodeResult.Success;
			}

			return DecodeResult.TokenMismatch;
		}
		else
		{
			return this.InsufficientBytes;
		}
	}

	/// <summary>
	/// Reads the next token if it is <see cref="MessagePackType.Nil"/>.
	/// </summary>
	/// <param name="isNil">A value indicating whether the next token was nil.</param>
	/// <returns>
	/// <see cref="DecodeResult.Success"/> if the next token can be decoded whether or not it was nil,
	/// or other error codes if the buffer is incomplete.
	/// </returns>
	public DecodeResult TryReadNil(out bool isNil)
	{
		DecodeResult result = this.TryReadNil();
		isNil = result == DecodeResult.Success;
		return result == DecodeResult.TokenMismatch ? DecodeResult.Success : result;
	}

	/// <summary>
	/// Reads a <see cref="bool"/> value from the msgpack stream.
	/// </summary>
	/// <param name="value">The decoded value if the read was successful.</param>
	/// <returns>The success or error code.</returns>
	public DecodeResult TryRead(out bool value)
	{
		if (this.reader.TryPeek(out byte next))
		{
			switch (next)
			{
				case MessagePackCode.True:
					value = true;
					break;
				case MessagePackCode.False:
					value = false;
					break;
				default:
					value = false;
					return DecodeResult.TokenMismatch;
			}

			this.Advance(1);
			return DecodeResult.Success;
		}
		else
		{
			value = false;
			return this.InsufficientBytes;
		}
	}

	/// <summary>
	/// Reads a <see cref="float"/> value from the msgpack stream.
	/// </summary>
	/// <param name="value">The decoded value if the read was successful.</param>
	/// <returns>The success or error code.</returns>
	public DecodeResult TryRead(out float value)
	{
		DecodeResult readResult = MessagePackPrimitives.TryRead(this.reader.UnreadSpan, out value, out int tokenSize);
		if (readResult == MessagePackPrimitives.DecodeResult.Success)
		{
			this.Advance(tokenSize);
			return DecodeResult.Success;
		}

		return SlowPath(ref this, readResult, ref value, ref tokenSize);

		static DecodeResult SlowPath(ref MessagePackStreamingReader self, DecodeResult readResult, ref float value, ref int tokenSize)
		{
			switch (readResult)
			{
				case MessagePackPrimitives.DecodeResult.Success:
					self.Advance(tokenSize);
					return DecodeResult.Success;
				case MessagePackPrimitives.DecodeResult.TokenMismatch:
					return DecodeResult.TokenMismatch;
				case MessagePackPrimitives.DecodeResult.EmptyBuffer:
				case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
					Span<byte> buffer = stackalloc byte[tokenSize];
					if (self.reader.TryCopyTo(buffer))
					{
						readResult = MessagePackPrimitives.TryRead(buffer, out value, out tokenSize);
						return SlowPath(ref self, readResult, ref value, ref tokenSize);
					}
					else
					{
						return self.InsufficientBytes;
					}

				default:
					return ThrowUnreachable();
			}
		}
	}

	/// <summary>
	/// Reads a <see cref="double"/> value from the msgpack stream.
	/// </summary>
	/// <param name="value">The decoded value if the read was successful.</param>
	/// <returns>The success or error code.</returns>
	public DecodeResult TryRead(out double value)
	{
		DecodeResult readResult = MessagePackPrimitives.TryRead(this.reader.UnreadSpan, out value, out int tokenSize);
		if (readResult == MessagePackPrimitives.DecodeResult.Success)
		{
			this.Advance(tokenSize);
			return DecodeResult.Success;
		}

		return SlowPath(ref this, readResult, ref value, ref tokenSize);

		static DecodeResult SlowPath(ref MessagePackStreamingReader self, DecodeResult readResult, ref double value, ref int tokenSize)
		{
			switch (readResult)
			{
				case MessagePackPrimitives.DecodeResult.Success:
					self.Advance(tokenSize);
					return DecodeResult.Success;
				case MessagePackPrimitives.DecodeResult.TokenMismatch:
					return DecodeResult.TokenMismatch;
				case MessagePackPrimitives.DecodeResult.EmptyBuffer:
				case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
					Span<byte> buffer = stackalloc byte[tokenSize];
					if (self.reader.TryCopyTo(buffer))
					{
						readResult = MessagePackPrimitives.TryRead(buffer, out value, out tokenSize);
						return SlowPath(ref self, readResult, ref value, ref tokenSize);
					}
					else
					{
						return self.InsufficientBytes;
					}

				default:
					return ThrowUnreachable();
			}
		}
	}

	/// <summary>
	/// Reads a <see cref="string"/> or <see langword="null" /> value from the msgpack stream.
	/// </summary>
	/// <param name="value">The decoded value if the read was successful.</param>
	/// <returns>The success or error code.</returns>
	public DecodeResult TryRead(out string? value)
	{
		// Fast path: the header and the entire string are in the current span, so no rewind snapshot is needed.
		ReadOnlySpan<byte> unreadSpan = this.reader.UnreadSpan;
		if (MessagePackPrimitives.TryReadStringHeader(unreadSpan, out uint byteLength, out int headerSize) == DecodeResult.Success
			&& byteLength <= (uint)(unreadSpan.Length - headerSize))
		{
			value = StringEncoding.UTF8.GetString(unreadSpan.Slice(headerSize, (int)byteLength));
			this.Advance(headerSize + byteLength);
			return DecodeResult.Success;
		}

		return SlowPath(ref this, out value);

		static DecodeResult SlowPath(ref MessagePackStreamingReader self, out string? value)
		{
			SequenceReader<byte> originalPosition = self.reader;

			DecodeResult result = self.TryReadNil();
			if (result != DecodeResult.TokenMismatch)
			{
				value = null;
				return result;
			}

			result = self.TryReadStringHeader(out uint byteLength);
			if (result != DecodeResult.Success)
			{
				value = null;
				return result;
			}

			ReadOnlySpan<byte> unreadSpan = self.reader.UnreadSpan;
			if (unreadSpan.Length >= byteLength)
			{
				// All bytes to decode appear in the same span.
				value = StringEncoding.UTF8.GetString(unreadSpan.Slice(0, checked((int)byteLength)));
				self.Advance(byteLength);
				return DecodeResult.Success;
			}
			else
			{
				result = self.ReadStringSlow(byteLength, out value);
				if (result == DecodeResult.InsufficientBuffer)
				{
					// Rewind the header so we can try it again.
					self.reader = originalPosition;
				}

				return result;
			}
		}
	}

	/// <summary>
	/// Reads a <see cref="DateTime"/> value from the msgpack stream.
	/// </summary>
	/// <param name="value">The decoded value if the read was successful.</param>
	/// <returns>The success or error code.</returns>
	/// <exception cref="MessagePackSerializationException">
	/// Thrown when the next value is a timestamp extension whose length is not 4, 8, or 12 bytes,
	/// or whose value is outside the range <see cref="DateTime"/> can represent
	/// (<c>0001-01-01T00:00:00.0000000Z</c> through <c>9999-12-31T23:59:59.9999999Z</c>).
	/// </exception>
	public DecodeResult TryRead(out DateTime value)
	{
		DecodeResult readResult = MessagePackPrimitives.TryRead(this.reader.UnreadSpan, out value, out int tokenSize);
		if (readResult == DecodeResult.Success)
		{
			this.Advance(tokenSize);
			return DecodeResult.Success;
		}

		return SlowPath(ref this, readResult, ref value, ref tokenSize);

		static DecodeResult SlowPath(ref MessagePackStreamingReader self, DecodeResult readResult, ref DateTime value, ref int tokenSize)
		{
			switch (readResult)
			{
				case DecodeResult.Success:
					self.Advance(tokenSize);
					return DecodeResult.Success;
				case DecodeResult.TokenMismatch:
					return DecodeResult.TokenMismatch;
				case DecodeResult.EmptyBuffer:
				case DecodeResult.InsufficientBuffer:
					Span<byte> buffer = stackalloc byte[tokenSize];
					if (self.reader.TryCopyTo(buffer))
					{
						readResult = MessagePackPrimitives.TryRead(buffer, out value, out tokenSize);
						return SlowPath(ref self, readResult, ref value, ref tokenSize);
					}
					else
					{
						return self.InsufficientBytes;
					}

				default:
					return ThrowUnreachable();
			}
		}
	}

	/// <summary>
	/// Reads a <see cref="DateTime"/> value from the msgpack stream,
	/// assuming the given <see cref="ExtensionHeader"/>.
	/// </summary>
	/// <param name="extensionHeader">The extension header that was previously read.</param>
	/// <param name="value">The decoded value if the read was successful.</param>
	/// <returns>The success or error code.</returns>
	/// <exception cref="MessagePackSerializationException">
	/// Thrown when <paramref name="extensionHeader"/> describes a timestamp whose length is not 4, 8, or 12 bytes,
	/// or whose value is outside the range <see cref="DateTime"/> can represent
	/// (<c>0001-01-01T00:00:00.0000000Z</c> through <c>9999-12-31T23:59:59.9999999Z</c>).
	/// </exception>
	public DecodeResult TryRead(ExtensionHeader extensionHeader, out DateTime value)
	{
		DecodeResult readResult = MessagePackPrimitives.TryRead(this.reader.UnreadSpan, extensionHeader, out value, out int tokenSize);
		if (readResult == DecodeResult.Success)
		{
			this.Advance(tokenSize);
			return DecodeResult.Success;
		}

		return SlowPath(ref this, extensionHeader, readResult, ref value, ref tokenSize);

		static DecodeResult SlowPath(ref MessagePackStreamingReader self, ExtensionHeader header, DecodeResult readResult, ref DateTime value, ref int tokenSize)
		{
			switch (readResult)
			{
				case DecodeResult.Success:
					self.Advance(tokenSize);
					return DecodeResult.Success;
				case DecodeResult.TokenMismatch:
					return DecodeResult.TokenMismatch;
				case DecodeResult.EmptyBuffer:
				case DecodeResult.InsufficientBuffer:
					Span<byte> buffer = stackalloc byte[tokenSize];
					if (self.reader.TryCopyTo(buffer))
					{
						readResult = MessagePackPrimitives.TryRead(buffer, header, out value, out tokenSize);
						return SlowPath(ref self, header, readResult, ref value, ref tokenSize);
					}
					else
					{
						return self.InsufficientBytes;
					}

				default:
					return ThrowUnreachable();
			}
		}
	}

	/// <inheritdoc cref="TryReadArrayHeader(out uint)"/>
	/// <exception cref="OverflowException">Thrown if the value exceeds <see cref="int.MaxValue"/>.</exception>
	public DecodeResult TryReadArrayHeader(out int count)
	{
		DecodeResult result = this.TryReadArrayHeader(signedCount: true, out uint uintCount);
		count = checked((int)uintCount);
		return result;
	}

	/// <summary>
	/// Reads an array header from the msgpack stream.
	/// </summary>
	/// <param name="count">The number of elements in the array, if the read was successful.</param>
	/// <returns>The success or error code.</returns>
	[OverloadResolutionPriority(10)]
	public DecodeResult TryReadArrayHeader(out uint count) => this.TryReadArrayHeader(signedCount: false, out count);

	/// <inheritdoc cref="TryReadMapHeader(out uint)"/>
	/// <exception cref="OverflowException">Thrown if the value exceeds <see cref="int.MaxValue"/>.</exception>
	public DecodeResult TryReadMapHeader(out int count)
	{
		DecodeResult result = this.TryReadMapHeader(signedCount: true, out uint uintCount);
		count = checked((int)uintCount);
		return result;
	}

	/// <summary>
	/// Reads a map header from the msgpack stream.
	/// </summary>
	/// <param name="count">The number of elements in the map, if the read was successful.</param>
	/// <returns>The success or error code.</returns>
	[OverloadResolutionPriority(10)]
	public DecodeResult TryReadMapHeader(out uint count) => this.TryReadMapHeader(signedCount: false, out count);

	/// <summary>
	/// Reads a given number of bytes from the msgpack stream without decoding them.
	/// </summary>
	/// <param name="length">The number of bytes to read. This should always be the length of exactly one msgpack structure.</param>
	/// <param name="value">The bytes if the read was successful.</param>
	/// <returns>The success or error code.</returns>
	public DecodeResult TryReadRaw(long length, out RawMessagePack value)
	{
		if (this.reader.Remaining >= length)
		{
			value = (RawMessagePack)this.reader.Sequence.Slice(this.reader.Position, length);
			this.Advance(length);
			return DecodeResult.Success;
		}

		value = default;
		return this.InsufficientBytes;
	}

	/// <summary>
	/// Reads the next MessagePack structure.
	/// </summary>
	/// <param name="context">The serialization context. Used for the stack guard.</param>
	/// <param name="value">The bytes if the read was successful.</param>
	/// <returns>
	/// The raw MessagePack sequence, taken as a slice from the underlying buffers.
	/// The caller should copy any data that must out-live its underlying buffers.
	/// </returns>
	/// <remarks>
	/// The entire structure is read, including content of maps or arrays, or any other type with payloads.
	/// </remarks>
	public DecodeResult TryReadRaw(ref SerializationContext context, out RawMessagePack value)
	{
		SequencePosition initialPosition = this.Position;
		DecodeResult result = this.TrySkip(ref context);
		if (result != DecodeResult.Success)
		{
			value = default;
			return result;
		}

		value = (RawMessagePack)this.reader.Sequence.Slice(initialPosition, this.Position);

		return result;
	}

	/// <summary>
	/// Reads a binary sequence with an appropriate msgpack header from the msgpack stream.
	/// </summary>
	/// <param name="value">The byte sequence if the read was successful.</param>
	/// <returns>The success or error code.</returns>
	public DecodeResult TryReadBinary(out ReadOnlySequence<byte> value)
	{
		// Fast path: the header and the entire payload are in the current span, so no rewind snapshot is needed.
		ReadOnlySpan<byte> unreadSpan = this.reader.UnreadSpan;
		if (MessagePackPrimitives.TryReadBinHeader(unreadSpan, out uint length, out int headerSize) == DecodeResult.Success
			&& length <= (uint)(unreadSpan.Length - headerSize))
		{
			this.Advance(headerSize, 0);
			value = this.reader.Sequence.Slice(this.reader.Position, length);
			this.Advance(length);
			return DecodeResult.Success;
		}

		return SlowPath(ref this, out value);

		static DecodeResult SlowPath(ref MessagePackStreamingReader self, out ReadOnlySequence<byte> value)
		{
			SequenceReader<byte> originalPosition = self.reader;
			DecodeResult result = self.TryReadBinHeader(out uint length);
			if (result != DecodeResult.Success)
			{
				value = default;
				return result;
			}

			if (self.reader.Remaining < length)
			{
				// Rewind the header so we can try it again.
				self.reader = originalPosition;
				value = default;
				return self.InsufficientBytes;
			}

			value = self.reader.Sequence.Slice(self.reader.Position, length);
			self.Advance(length);
			return DecodeResult.Success;
		}
	}

	/// <summary>
	/// Reads a byte sequence backing a UTF-8 encoded string with an appropriate msgpack header from the msgpack stream.
	/// </summary>
	/// <param name="value">The byte sequence if the read was successful.</param>
	/// <returns>The success or error code.</returns>
	public DecodeResult TryReadStringSequence(out ReadOnlySequence<byte> value)
	{
		// Fast path: the header and the entire string are in the current span, so no rewind snapshot is needed.
		ReadOnlySpan<byte> unreadSpan = this.reader.UnreadSpan;
		if (MessagePackPrimitives.TryReadStringHeader(unreadSpan, out uint length, out int headerSize) == DecodeResult.Success
			&& length <= (uint)(unreadSpan.Length - headerSize))
		{
			this.Advance(headerSize, 0);
			value = this.reader.Sequence.Slice(this.reader.Position, length);
			this.Advance(length);
			return DecodeResult.Success;
		}

		return SlowPath(ref this, out value);

		static DecodeResult SlowPath(ref MessagePackStreamingReader self, out ReadOnlySequence<byte> value)
		{
			SequenceReader<byte> originalPosition = self.reader;
			DecodeResult result = self.TryReadStringHeader(out uint length);
			if (result != DecodeResult.Success)
			{
				value = default;
				return result;
			}

			if (self.reader.Remaining < length)
			{
				// Rewind the header so we can try it again.
				self.reader = originalPosition;

				value = default;
				return self.InsufficientBytes;
			}

			value = self.reader.Sequence.Slice(self.reader.Position, length);
			self.Advance(length);
			return DecodeResult.Success;
		}
	}

	/// <summary>
	/// Reads a span backing a UTF-8 encoded string with an appropriate msgpack header from the msgpack stream,
	/// if the string is contiguous in memory.
	/// </summary>
	/// <param name="contiguous">Receives a value indicating whether the string was present and contiguous in memory.</param>
	/// <param name="value">The span of bytes if the read was successful.</param>
	/// <returns>The success or error code.</returns>
	public DecodeResult TryReadStringSpan(out bool contiguous, out ReadOnlySpan<byte> value)
	{
		// Fast path: the header and the entire string are in the current span, so no rewind snapshot is needed.
		ReadOnlySpan<byte> unreadSpan = this.reader.UnreadSpan;
		if (MessagePackPrimitives.TryReadStringHeader(unreadSpan, out uint length, out int headerSize) == DecodeResult.Success
			&& length <= (uint)(unreadSpan.Length - headerSize))
		{
			value = unreadSpan.Slice(headerSize, (int)length);
			this.Advance(headerSize + length);
			contiguous = true;
			return DecodeResult.Success;
		}

		return SlowPath(ref this, out contiguous, out value);

		static DecodeResult SlowPath(scoped ref MessagePackStreamingReader self, out bool contiguous, out ReadOnlySpan<byte> value)
		{
			SequenceReader<byte> oldReader = self.reader;
			DecodeResult result = self.TryReadStringHeader(out uint length);
			if (result != DecodeResult.Success)
			{
				value = default;
				contiguous = false;
				return result;
			}

			if (self.reader.Remaining < length)
			{
				self.reader = oldReader;
				value = default;
				contiguous = false;
				return self.InsufficientBytes;
			}

			if (self.reader.CurrentSpanIndex + length <= self.reader.CurrentSpan.Length)
			{
				value = self.reader.CurrentSpan.Slice(self.reader.CurrentSpanIndex, checked((int)length));
				self.Advance(length);
				contiguous = true;
				return DecodeResult.Success;
			}
			else
			{
				self.reader = oldReader;
				value = default;
				contiguous = false;
				return DecodeResult.Success;
			}
		}
	}

	/// <summary>
	/// Reads an extension header from the msgpack stream.
	/// </summary>
	/// <param name="extensionHeader">Receives the extension header if the read was successful.</param>
	/// <returns>The success or error code.</returns>
	/// <remarks>
	/// A successful call should always be followed by a successful call to <see cref="TryReadRaw(long, out RawMessagePack)"/>,
	/// with the length of bytes specified by <see cref="ExtensionHeader.Length"/> (even if zero), so that the overall structure can be recorded as read.
	/// </remarks>
	public DecodeResult TryRead(out ExtensionHeader extensionHeader)
	{
		DecodeResult readResult = MessagePackPrimitives.TryReadExtensionHeader(this.reader.UnreadSpan, out extensionHeader, out int tokenSize);
		if (readResult == DecodeResult.Success)
		{
			this.Advance(tokenSize, 0);
			return DecodeResult.Success;
		}

		return SlowPath(ref this, readResult, ref extensionHeader, ref tokenSize);

		static DecodeResult SlowPath(ref MessagePackStreamingReader self, DecodeResult readResult, ref ExtensionHeader extensionHeader, ref int tokenSize)
		{
			switch (readResult)
			{
				case DecodeResult.Success:
					self.Advance(tokenSize, 0);
					return DecodeResult.Success;
				case DecodeResult.TokenMismatch:
					return DecodeResult.TokenMismatch;
				case DecodeResult.EmptyBuffer:
				case DecodeResult.InsufficientBuffer:
					Span<byte> buffer = stackalloc byte[tokenSize];
					if (self.reader.TryCopyTo(buffer))
					{
						readResult = MessagePackPrimitives.TryReadExtensionHeader(buffer, out extensionHeader, out tokenSize);
						return SlowPath(ref self, readResult, ref extensionHeader, ref tokenSize);
					}
					else
					{
						extensionHeader = default;
						return self.InsufficientBytes;
					}

				default:
					return ThrowUnreachable();
			}
		}
	}

	/// <summary>
	/// Reads an extension from the msgpack stream.
	/// </summary>
	/// <param name="extension">Receives the extension if the read was successful.</param>
	/// <returns>The success or error code.</returns>
	public DecodeResult TryRead(out Extension extension)
	{
		// Fast path: the header and the entire payload are in the current span, so no rewind snapshot is needed.
		ReadOnlySpan<byte> unreadSpan = this.reader.UnreadSpan;
		if (MessagePackPrimitives.TryReadExtensionHeader(unreadSpan, out ExtensionHeader header, out int headerSize) == DecodeResult.Success
			&& header.Length <= (uint)(unreadSpan.Length - headerSize))
		{
			this.Advance(headerSize, 0);
			ReadOnlySequence<byte> data = this.reader.Sequence.Slice(this.reader.Position, header.Length);
			this.Advance(header.Length);
			extension = new Extension(header.TypeCode, data);
			return DecodeResult.Success;
		}

		return SlowPath(ref this, out extension);

		static DecodeResult SlowPath(ref MessagePackStreamingReader self, out Extension extension)
		{
			SequenceReader<byte> originalPosition = self.reader;
			DecodeResult result = self.TryRead(out ExtensionHeader header);
			if (result != DecodeResult.Success)
			{
				extension = default;
				return result;
			}

			if (self.reader.Remaining < header.Length)
			{
				// Rewind the header so we can try it again.
				self.reader = originalPosition;
				extension = default;
				return self.InsufficientBytes;
			}

			ReadOnlySequence<byte> data = self.reader.Sequence.Slice(self.reader.Position, header.Length);
			self.Advance(header.Length);
			extension = new Extension(header.TypeCode, data);
			return DecodeResult.Success;
		}
	}

	/// <summary>
	/// Advances the reader past the next msgpack structure.
	/// </summary>
	/// <param name="context">The context of the deserialization operation.</param>
	/// <returns>The success or error code.</returns>
	/// <remarks>
	/// The reader position is changed when the return value is <see cref="DecodeResult.Success"/>.
	/// The reader position and the <paramref name="context"/> may also be changed when the return value is <see cref="DecodeResult.InsufficientBuffer"/>,
	/// such that after fetching more bytes, a follow-up call to this method can resume skipping.
	/// </remarks>
	public DecodeResult TrySkip(ref SerializationContext context)
	{
		ulong originalCount = Math.Max(1, context.MidSkipRemainingCount);
		ulong count = originalCount;

		// Skip as many structures as we have already predicted we must skip to complete this or a previously suspended skip operation.
		for (ulong i = 0; i < count; i++)
		{
			switch (TrySkipOne(ref this, out ulong skipMore))
			{
				case DecodeResult.Success:
					count += skipMore;
					break;
				case DecodeResult.InsufficientBuffer:
					context.MidSkipRemainingCount = count - i;
					this.DecrementRemainingStructures((long)originalCount - (long)context.MidSkipRemainingCount);
					return DecodeResult.InsufficientBuffer;
				case DecodeResult other:
					return other;
			}
		}

		this.DecrementRemainingStructures((long)originalCount);
		context.MidSkipRemainingCount = 0;
		return DecodeResult.Success;

		static DecodeResult TrySkipOne(ref MessagePackStreamingReader self, out ulong skipMore)
		{
			skipMore = 0;
			DecodeResult result = self.TryPeekNextCode(out byte code);
			if (result != DecodeResult.Success)
			{
				return result;
			}

			switch (code)
			{
				case byte x when MessagePackCode.IsPositiveFixInt(x) || MessagePackCode.IsNegativeFixInt(x):
				case MessagePackCode.Nil:
				case MessagePackCode.True:
				case MessagePackCode.False:
					return self.reader.TryAdvance(1) ? DecodeResult.Success : self.InsufficientBytes;
				case MessagePackCode.Int8:
				case MessagePackCode.UInt8:
					return self.reader.TryAdvance(2) ? DecodeResult.Success : self.InsufficientBytes;
				case MessagePackCode.Int16:
				case MessagePackCode.UInt16:
					return self.reader.TryAdvance(3) ? DecodeResult.Success : self.InsufficientBytes;
				case MessagePackCode.Int32:
				case MessagePackCode.UInt32:
				case MessagePackCode.Float32:
					return self.reader.TryAdvance(5) ? DecodeResult.Success : self.InsufficientBytes;
				case MessagePackCode.Int64:
				case MessagePackCode.UInt64:
				case MessagePackCode.Float64:
					return self.reader.TryAdvance(9) ? DecodeResult.Success : self.InsufficientBytes;
				case byte x when MessagePackCode.IsFixMap(x):
				case MessagePackCode.Map16:
				case MessagePackCode.Map32:
					result = self.TryReadMapHeader(out uint count);
					if (result == DecodeResult.Success)
					{
						skipMore = 2UL * count;
					}

					return result;
				case byte x when MessagePackCode.IsFixArray(x):
				case MessagePackCode.Array16:
				case MessagePackCode.Array32:
					result = self.TryReadArrayHeader(out count);
					if (result == DecodeResult.Success)
					{
						skipMore = count;
					}

					return result;
				case byte x when MessagePackCode.IsFixStr(x):
				case MessagePackCode.Str8:
				case MessagePackCode.Str16:
				case MessagePackCode.Str32:
					SequenceReader<byte> peekBackup = self.SequenceReader;
					result = self.TryReadStringHeader(out uint length);
					if (result != DecodeResult.Success)
					{
						return result;
					}

					if (self.reader.TryAdvance(length))
					{
						return DecodeResult.Success;
					}
					else
					{
						// Rewind so we can read the string header again next time.
						self.reader = peekBackup;
						return self.InsufficientBytes;
					}

				case MessagePackCode.Bin8:
				case MessagePackCode.Bin16:
				case MessagePackCode.Bin32:
					peekBackup = self.SequenceReader;
					result = self.TryReadBinHeader(out length);
					if (result != DecodeResult.Success)
					{
						return result;
					}

					if (self.reader.TryAdvance(length))
					{
						return DecodeResult.Success;
					}
					else
					{
						// Rewind so we can read the string header again next time.
						self.reader = peekBackup;
						return self.InsufficientBytes;
					}

				case MessagePackCode.FixExt1:
				case MessagePackCode.FixExt2:
				case MessagePackCode.FixExt4:
				case MessagePackCode.FixExt8:
				case MessagePackCode.FixExt16:
				case MessagePackCode.Ext8:
				case MessagePackCode.Ext16:
				case MessagePackCode.Ext32:
					peekBackup = self.SequenceReader;
					result = self.TryRead(out ExtensionHeader header);
					if (result != DecodeResult.Success)
					{
						return result;
					}

					if (self.reader.TryAdvance(header.Length))
					{
						return DecodeResult.Success;
					}
					else
					{
						// Rewind so we can read the string header again next time.
						self.reader = peekBackup;
						return self.InsufficientBytes;
					}

				case MessagePackCode.NeverUsed:
					throw MessagePackReader.ThrowInvalidCode(code);
				default:
					// We don't actually expect to ever hit this point, since every code is supported.
					Debug.Fail("Missing handler for code: " + code);
					throw MessagePackReader.ThrowInvalidCode(code);
			}
		}
	}

	/// <summary>
	/// Gets the information to return from an async method that has been using this reader
	/// so that the caller knows how to resume reading.
	/// </summary>
	/// <returns>The value to pass to <see cref="MessagePackStreamingReader(in BufferRefresh)"/>.</returns>
	public readonly BufferRefresh GetExchangeInfo() => new()
	{
		CancellationToken = this.CancellationToken,
		Buffer = this.reader.UnreadSequence,
		GetMoreBytes = this.getMoreBytesAsync,
		GetMoreBytesState = this.getMoreBytesState,
		EndOfStream = this.eof,
	};

	/// <summary>
	/// Adds more bytes to the buffer being decoded, if they are available.
	/// </summary>
	/// <param name="minimumLength">The minimum number of bytes to fetch before returning.</param>
	/// <returns>The value to pass to <see cref="MessagePackStreamingReader(in BufferRefresh)"/>.</returns>
	/// <exception cref="EndOfStreamException">Thrown if no more bytes are available.</exception>
	/// <remarks>
	/// This is a destructive operation to this <see cref="MessagePackStreamingReader"/> value.
	/// It must not be used after calling this method.
	/// Instead, the result can use the result of this method to recreate a new <see cref="MessagePackStreamingReader"/> value.
	/// </remarks>
	public ValueTask<BufferRefresh> FetchMoreBytesAsync(uint minimumLength = 1)
	{
		if (this.getMoreBytesAsync is null || this.eof)
		{
			throw new EndOfStreamException($"Additional bytes are required to complete the operation and no means to get more was provided.");
		}

		this.CancellationToken.ThrowIfCancellationRequested();
		ValueTask<BufferRefresh> result = HelperAsync(this.getMoreBytesAsync, this.getMoreBytesState, this.reader.Position, this.reader.Sequence.End, minimumLength, this.CancellationToken);

		// Having made the call to request more bytes, our caller can no longer use this struct because the buffers it had are assumed to have been recycled.
		this.reader = default;
		return result;

		static async ValueTask<BufferRefresh> HelperAsync(GetMoreBytesAsync getMoreBytes, object? getMoreBytesState, SequencePosition consumed, SequencePosition examined, uint minimumLength, CancellationToken cancellationToken)
		{
			ReadResult moreBuffer = await getMoreBytes(getMoreBytesState, consumed, examined, cancellationToken).ConfigureAwait(false);
			while (moreBuffer.Buffer.Length < minimumLength && !(moreBuffer.IsCompleted || moreBuffer.IsCanceled))
			{
				// We haven't got enough bytes. Try again.
				moreBuffer = await getMoreBytes(getMoreBytesState, consumed, moreBuffer.Buffer.End, cancellationToken).ConfigureAwait(false);
			}

			return new BufferRefresh
			{
				CancellationToken = cancellationToken,
				Buffer = moreBuffer.Buffer,
				GetMoreBytes = getMoreBytes,
				GetMoreBytesState = getMoreBytesState,
				EndOfStream = moreBuffer.IsCompleted,
			};
		}
	}

	/// <summary>
	/// Tries to read the header of binary data.
	/// </summary>
	/// <param name="length">Receives the length of the binary data, when successful.</param>
	/// <returns>The result classification of the read operation.</returns>
	/// <inheritdoc cref="MessagePackPrimitives.TryReadBinHeader(ReadOnlySpan{byte}, out uint, out int)" path="/remarks" />
	/// <remarks>
	/// A successful call should always be followed by a successful call to <see cref="TryReadRaw(long, out RawMessagePack)"/>,
	/// with the length specified by <paramref name="length"/> (even if zero), so that the overall structure can be recorded as read.
	/// </remarks>
	public DecodeResult TryReadBinHeader(out uint length)
	{
		bool usingBinaryHeader = true;
		MessagePackPrimitives.DecodeResult readResult = MessagePackPrimitives.TryReadBinHeader(this.reader.UnreadSpan, out length, out int tokenSize);
		if (readResult == MessagePackPrimitives.DecodeResult.Success)
		{
			this.Advance(tokenSize, 0);
			return DecodeResult.Success;
		}

		return SlowPath(ref this, readResult, usingBinaryHeader, ref length, ref tokenSize);

		static DecodeResult SlowPath(ref MessagePackStreamingReader self, MessagePackPrimitives.DecodeResult readResult, bool usingBinaryHeader, ref uint length, ref int tokenSize)
		{
			switch (readResult)
			{
				case MessagePackPrimitives.DecodeResult.Success:
					self.Advance(tokenSize, 0);
					return DecodeResult.Success;
				case MessagePackPrimitives.DecodeResult.TokenMismatch:
					if (usingBinaryHeader)
					{
						usingBinaryHeader = false;
						readResult = MessagePackPrimitives.TryReadStringHeader(self.reader.UnreadSpan, out length, out tokenSize);
						return SlowPath(ref self, readResult, usingBinaryHeader, ref length, ref tokenSize);
					}
					else
					{
						return DecodeResult.TokenMismatch;
					}

				case MessagePackPrimitives.DecodeResult.EmptyBuffer:
				case MessagePackPrimitives.DecodeResult.InsufficientBuffer:
					Span<byte> buffer = stackalloc byte[tokenSize];
					if (self.reader.TryCopyTo(buffer))
					{
						readResult = usingBinaryHeader
							? MessagePackPrimitives.TryReadBinHeader(buffer, out length, out tokenSize)
							: MessagePackPrimitives.TryReadStringHeader(buffer, out length, out tokenSize);
						return SlowPath(ref self, readResult, usingBinaryHeader, ref length, ref tokenSize);
					}
					else
					{
						length = default;
						return self.InsufficientBytes;
					}

				default:
					return ThrowUnreachable();
			}
		}
	}

	/// <summary>
	/// Tries to read the header of a string.
	/// </summary>
	/// <param name="length">Receives the length of the next string, when successful.</param>
	/// <returns>The result classification of the read operation.</returns>
	/// <remarks>
	/// A successful call should always be followed by a successful call to <see cref="TryReadRaw(long, out RawMessagePack)"/>,
	/// with the length of bytes specified by the extension (even if zero), so that the overall structure can be recorded as read.
	/// </remarks>
	/// <inheritdoc cref="MessagePackPrimitives.TryReadStringHeader(ReadOnlySpan{byte}, out uint, out int)" path="/remarks" />
	public DecodeResult TryReadStringHeader(out uint length)
	{
		DecodeResult readResult = MessagePackPrimitives.TryReadStringHeader(this.reader.UnreadSpan, out length, out int tokenSize);
		if (readResult == DecodeResult.Success)
		{
			this.Advance(tokenSize, 0);
			return DecodeResult.Success;
		}

		return SlowPath(ref this, readResult, ref length, ref tokenSize);

		static DecodeResult SlowPath(ref MessagePackStreamingReader self, DecodeResult readResult, ref uint length, ref int tokenSize)
		{
			switch (readResult)
			{
				case DecodeResult.Success:
					self.Advance(tokenSize, 0);
					return DecodeResult.Success;
				case DecodeResult.TokenMismatch:
					return DecodeResult.TokenMismatch;
				case DecodeResult.EmptyBuffer:
				case DecodeResult.InsufficientBuffer:
					Span<byte> buffer = stackalloc byte[tokenSize];
					if (self.reader.TryCopyTo(buffer))
					{
						readResult = MessagePackPrimitives.TryReadStringHeader(buffer, out length, out tokenSize);
						return SlowPath(ref self, readResult, ref length, ref tokenSize);
					}
					else
					{
						length = default;
						return DecodeResult.InsufficientBuffer;
					}

				default:
					return ThrowUnreachable();
			}
		}
	}

	/// <summary>
	/// Initializes this (default) instance in place to decode from a complete buffer.
	/// </summary>
	/// <param name="sequence">The buffer to decode msgpack from.</param>
	/// <remarks>
	/// This is equivalent to assigning the result of <see cref="MessagePackStreamingReader(in ReadOnlySequence{byte})"/>,
	/// but avoids constructing a temporary copy of this large struct.
	/// </remarks>
	internal void InitializeComplete(scoped in ReadOnlySequence<byte> sequence)
	{
		this.reader = new SequenceReader<byte>(sequence);
		this.eof = true;
	}

	/// <summary>
	/// Reserves a minimum number of bytes that the buffer must still contain in order to satisfy
	/// the contents of a container whose header was just read.
	/// </summary>
	/// <param name="requiredMinimumBytes">
	/// The fewest bytes the container's contents can possibly occupy.
	/// This is one byte per element for an array, and two bytes per entry for a map.
	/// </param>
	/// <returns>
	/// <see langword="true" /> if the buffer contains enough bytes to satisfy this container
	/// in addition to every container that is already outstanding; otherwise <see langword="false" />.
	/// </returns>
	/// <remarks>
	/// <para>
	/// Checking each container header against the unread byte count in isolation is not sufficient,
	/// because nested containers would each count the same trailing bytes as evidence that their
	/// elements exist. A small payload could then declare many large nested containers, each of which
	/// would be allocated before the payload was discovered to be malformed.
	/// </para>
	/// <para>
	/// This method instead tracks the aggregate obligation created by all containers read so far.
	/// The obligation is retired only as bytes are actually consumed from the buffer, so a given byte
	/// can only ever serve as evidence for one container's contents.
	/// </para>
	/// <para>
	/// This must be called <em>after</em> the container's header has been consumed, so that the header's
	/// own bytes count toward retiring its parent's obligation rather than its own.
	/// </para>
	/// </remarks>
	internal bool TryReserveMinimumChildBytes(long requiredMinimumBytes)
	{
		// Retire the portion of the outstanding obligation that has been satisfied by bytes
		// consumed since the last time we reconciled.
		long consumed = this.reader.Consumed;

		// This accounting requires that consumption never move backwards across a checkpoint.
		// Reads that fail partway through do restore an earlier SequenceReader, but the copy they
		// restore was captured after the most recent checkpoint, so the invariant holds.
		// Fail loudly rather than silently forgiving the outstanding obligation if that ever changes:
		// discarding the obligation is precisely what reopens the allocation amplification hole
		// that this accounting exists to close. See SequenceReader{T}.Rewind.
		if (consumed < this.childBytesAccountingCheckpoint)
		{
			throw new UnreachableException("The reader moved backwards across a container header, which invalidates allocation accounting.");
		}

		long outstanding = this.outstandingMinimumChildBytes - (consumed - this.childBytesAccountingCheckpoint);
		if (outstanding < 0)
		{
			outstanding = 0;
		}

		this.childBytesAccountingCheckpoint = consumed;
		this.outstandingMinimumChildBytes = outstanding;

		// The bytes already committed to outstanding containers are not available to this one.
		long unread = this.reader.Remaining;
		if (requiredMinimumBytes < 0 || outstanding > unread || requiredMinimumBytes > unread - outstanding)
		{
			return false;
		}

		// No overflow check is required here: the tests above establish that
		// requiredMinimumBytes <= unread - outstanding, so the sum cannot exceed the buffer length.
		this.outstandingMinimumChildBytes = outstanding + requiredMinimumBytes;
		return true;
	}

	[DoesNotReturn]
	private static DecodeResult ThrowUnreachable() => throw new UnreachableException();

	[DoesNotReturn]
	private static void ThrowUnsignedIntegerOverflow(uint value) => throw new OverflowException($"The value {value} exceeds the allowable maximum of {int.MaxValue}.");

	/// <summary>
	/// Reads a map header from the msgpack stream.
	/// </summary>
	/// <param name="signedCount"><see langword="true" /> if the caller will interpret the count as a signed integer.</param>
	/// <param name="count">The number of elements in the map, if the read was successful.</param>
	/// <returns>The success or error code.</returns>
	private DecodeResult TryReadMapHeader(bool signedCount, out uint count)
	{
		DecodeResult readResult = MessagePackPrimitives.TryReadMapHeader(this.reader.UnreadSpan, out count, out int tokenSize);
		if (readResult == DecodeResult.Success)
		{
			if (signedCount && count > int.MaxValue)
			{
				ThrowUnsignedIntegerOverflow(count);
			}

			this.Advance(tokenSize, added: 2UL * count);
			return DecodeResult.Success;
		}

		return SlowPath(ref this, readResult, signedCount, ref count, ref tokenSize);

		static DecodeResult SlowPath(ref MessagePackStreamingReader self, DecodeResult readResult, bool signedCount, ref uint count, ref int tokenSize)
		{
			switch (readResult)
			{
				case DecodeResult.Success:
					if (signedCount && count > int.MaxValue)
					{
						ThrowUnsignedIntegerOverflow(count);
					}

					self.Advance(tokenSize, added: 2UL * count);
					return DecodeResult.Success;
				case DecodeResult.TokenMismatch:
					return DecodeResult.TokenMismatch;
				case DecodeResult.EmptyBuffer:
				case DecodeResult.InsufficientBuffer:
					Span<byte> buffer = stackalloc byte[tokenSize];
					if (self.reader.TryCopyTo(buffer))
					{
						readResult = MessagePackPrimitives.TryReadMapHeader(buffer, out count, out tokenSize);
						return SlowPath(ref self, readResult, signedCount, ref count, ref tokenSize);
					}
					else
					{
						count = 0;
						return self.InsufficientBytes;
					}

				default:
					return ThrowUnreachable();
			}
		}
	}

	/// <summary>
	/// Reads an array header from the msgpack stream.
	/// </summary>
	/// <param name="signedCount"><see langword="true" /> if the caller will interpret the count as a signed integer.</param>
	/// <param name="count">The number of elements in the array, if the read was successful.</param>
	/// <returns>The success or error code.</returns>
	private DecodeResult TryReadArrayHeader(bool signedCount, out uint count)
	{
		DecodeResult readResult = MessagePackPrimitives.TryReadArrayHeader(this.reader.UnreadSpan, out count, out int tokenSize);
		if (readResult == DecodeResult.Success)
		{
			if (signedCount && count > int.MaxValue)
			{
				ThrowUnsignedIntegerOverflow(count);
			}

			this.Advance(tokenSize, added: count);
			return DecodeResult.Success;
		}

		return SlowPath(ref this, readResult, signedCount, ref count, ref tokenSize);

		static DecodeResult SlowPath(ref MessagePackStreamingReader self, DecodeResult readResult, bool signedCount, ref uint count, ref int tokenSize)
		{
			switch (readResult)
			{
				case DecodeResult.Success:
					if (signedCount && count > int.MaxValue)
					{
						ThrowUnsignedIntegerOverflow(count);
					}

					self.Advance(tokenSize, added: count);
					return DecodeResult.Success;
				case DecodeResult.TokenMismatch:
					return DecodeResult.TokenMismatch;
				case DecodeResult.EmptyBuffer:
				case DecodeResult.InsufficientBuffer:
					Span<byte> buffer = stackalloc byte[tokenSize];
					if (self.reader.TryCopyTo(buffer))
					{
						readResult = MessagePackPrimitives.TryReadArrayHeader(buffer, out count, out tokenSize);
						return SlowPath(ref self, readResult, signedCount, ref count, ref tokenSize);
					}
					else
					{
						count = 0;
						return self.InsufficientBytes;
					}

				default:
					return ThrowUnreachable();
			}
		}
	}

	/// <summary>
	/// Reads a string assuming that it is spread across multiple spans in the <see cref="ReadOnlySequence{T}"/>.
	/// </summary>
	/// <param name="byteLength">The length of the string to be decoded, in bytes.</param>
	/// <param name="value">Receives the decoded string.</param>
	/// <returns>The result of the operation.</returns>
	private DecodeResult ReadStringSlow(uint byteLength, out string? value)
	{
		if (this.reader.Remaining < byteLength)
		{
			value = null;
			return this.InsufficientBytes;
		}

		// We need to decode bytes incrementally across multiple spans.
		int remainingByteLength = checked((int)byteLength);
		int maxCharLength = StringEncoding.UTF8.GetMaxCharCount(remainingByteLength);
		char[] charArray = ArrayPool<char>.Shared.Rent(maxCharLength);
		System.Text.Decoder decoder = StringEncoding.UTF8.GetDecoder();

		int initializedChars = 0;
		while (remainingByteLength > 0)
		{
			int bytesRead = Math.Min(remainingByteLength, this.reader.UnreadSpan.Length);
			remainingByteLength -= bytesRead;
			bool flush = remainingByteLength == 0;
#if NET
			initializedChars += decoder.GetChars(this.reader.UnreadSpan.Slice(0, bytesRead), charArray.AsSpan(initializedChars), flush);
#else
			unsafe
			{
				fixed (byte* pUnreadSpan = this.reader.UnreadSpan)
				{
					fixed (char* pCharArray = &charArray[initializedChars])
					{
						initializedChars += decoder.GetChars(pUnreadSpan, bytesRead, pCharArray, charArray.Length - initializedChars, flush);
					}
				}
			}
#endif
			this.Advance(bytesRead, consumed: 0);
		}

		this.Advance(0);

		value = new string(charArray, 0, initializedChars);
		ArrayPool<char>.Shared.Return(charArray);
		return DecodeResult.Success;
	}

	/// <summary>
	/// Advances the reader past the specified number of bytes.
	/// </summary>
	/// <param name="bytes">The number of bytes to advance.</param>
	/// <param name="consumed">The number of msgpack structures that has been read. Typically 1, sometimes 0.</param>
	/// <param name="added">The number of msgpack structures added to the expected count. Typically 0, but for array/map headers will be non-zero.</param>
	private void Advance(long bytes, uint consumed = 1, ulong added = 0)
	{
		this.reader.Advance(bytes);

		// Never let the expected remaining structures go negative.
		// If we're reading simple top-level values, we start at 0 and should remain there.
		ulong expectedRemainingStructures = this.expectedRemainingStructures;
		if (consumed > expectedRemainingStructures)
		{
			expectedRemainingStructures = 0;
		}
		else
		{
			expectedRemainingStructures -= consumed;
		}

		this.expectedRemainingStructures = checked(expectedRemainingStructures + added);
	}

	/// <summary>
	/// Decrements the expected remaining structures by a given number.
	/// </summary>
	/// <param name="count">Any value to decrement by. Even negative numbers (to increment) are allowed.</param>
	/// <remarks>
	/// The <see cref="expectedRemainingStructures"/> field will never go below zero or be allowed to overflow, even if <paramref name="count"/> is larger than the current value.
	/// In such a case, the field will be set to zero.
	/// </remarks>
	private void DecrementRemainingStructures(long count)
	{
		if (count < 0)
		{
			// Avoid -count overflow for long.MinValue.
			ulong add = (ulong)(-(count + 1)) + 1;
			this.expectedRemainingStructures = checked(this.expectedRemainingStructures + add);
		}
		else
		{
			// count >= 0
			ulong countUL = (ulong)count;
			if (this.expectedRemainingStructures > countUL)
			{
				this.expectedRemainingStructures -= countUL;
			}
			else
			{
				this.expectedRemainingStructures = 0;
			}
		}
	}

	/// <summary>
	/// A non-<see langword="ref" /> structure that can be used to recreate a <see cref="MessagePackStreamingReader"/> after
	/// an <see langword="await" /> expression.
	/// </summary>
	public struct BufferRefresh
	{
		/// <inheritdoc cref="MessagePackStreamingReader.CancellationToken" />
		internal CancellationToken CancellationToken { get; init; }

		/// <summary>
		/// Gets the buffer of msgpack already obtained.
		/// </summary>
		internal ReadOnlySequence<byte> Buffer { get; init; }

		/// <summary>
		/// Gets the delegate that can obtain more bytes.
		/// </summary>
		internal GetMoreBytesAsync? GetMoreBytes { get; init; }

		/// <summary>
		/// Gets the state object to supply to the <see cref="GetMoreBytes"/> delegate.
		/// </summary>
		internal object? GetMoreBytesState { get; init; }

		/// <summary>
		/// Gets a value indicating whether the <see cref="Buffer"/> contains all remaining bytes and <see cref="GetMoreBytes"/> will not provide more.
		/// </summary>
		internal bool EndOfStream { get; init; }
	}
}
