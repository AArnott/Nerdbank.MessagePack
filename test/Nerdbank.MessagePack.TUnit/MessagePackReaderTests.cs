// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using static SequenceBuilder;

public partial class MessagePackReaderTests
{
	private const sbyte ByteNegativeValue = -3;
	private const byte BytePositiveValue = 3;
	private static readonly ReadOnlySequence<byte> StringEncodedAsFixStr = Encode((ref MessagePackWriter w) => w.Write("hi"));

	private delegate void RangeChecker(ref MessagePackReader reader);

	private delegate void ReaderOperation(ref MessagePackReader reader);

	private delegate T ReadOperation<T>(ref MessagePackReader reader);

	private delegate void WriterEncoder(ref MessagePackWriter writer);

	[Test]
	[Arguments(0UL)]
	[Arguments(1UL)]
	[Arguments(1048575UL)]
	[Arguments(1048576UL)]
	[Arguments(1048577UL)]
	[Arguments((ulong)uint.MaxValue)]
	[Arguments(2UL * uint.MaxValue)]
	public void AddFiller_ReusesBackingBuffer(ulong bytes)
	{
		using Sequence<byte> sequence = new();
		byte[] prefix = [1, 2, 3];
		sequence.Append(prefix);

		AddFiller(sequence, bytes);

		Assert.Equal(prefix.Length + (long)bytes, sequence.Length);
		Assert.Equal(prefix, sequence.AsReadOnlySequence.Slice(0, prefix.Length).ToArray());
		ReadOnlySequence<byte> filler = sequence.AsReadOnlySequence.Slice(prefix.Length);
		ReadOnlyMemory<byte> buffer = filler.First;
		Assert.True(buffer.Length <= 1024 * 1024);
		foreach (ReadOnlyMemory<byte> segment in filler)
		{
			Assert.True(segment.Equals(buffer.Slice(0, segment.Length)));
		}
	}

	[Test]
	public void ReadSingle_ReadIntegersOfVariousLengthsAndMagnitudes()
	{
		foreach ((System.Numerics.BigInteger value, ReadOnlySequence<byte> encoded) in this.integersOfInterest)
		{
			Console.WriteLine("Decoding 0x{0:x} from {1}", value, MessagePackCode.ToFormatName(encoded.First.Span[0]));
			Assert.Equal((float)(double)value, new MessagePackReader(encoded).ReadSingle());
		}
	}

	[Test]
	public void ReadSingle_CanReadDouble()
	{
		var reader = new MessagePackReader(Encode((ref MessagePackWriter w) => w.Write(1.23)));
		Assert.Equal(1.23f, reader.ReadSingle());
	}

	[Test]
	public void ReadArrayHeader_MitigatesLargeAllocations()
	{
		var sequence = new Sequence<byte>();
		var writer = new MessagePackWriter(sequence);
		writer.WriteArrayHeader(9999);
		writer.Flush();

		Assert.Throws<EndOfStreamException>(() =>
		{
			var reader = new MessagePackReader(sequence);
			reader.ReadArrayHeader();
		});
	}

	[Test]
	public void TryReadArrayHeader()
	{
		var sequence = new Sequence<byte>();
		var writer = new MessagePackWriter(sequence);
		const int expectedCount = 100;
		writer.WriteArrayHeader(expectedCount);
		writer.Flush();

		var reader = new MessagePackReader(sequence.AsReadOnlySequence.Slice(0, sequence.Length - 1));
		Assert.False(reader.TryReadArrayHeader(out _));

		reader = new MessagePackReader(sequence);
		Assert.True(reader.TryReadArrayHeader(out int actualCount));
		Assert.Equal(expectedCount, actualCount);
	}

	[Test]
	public void ReadMapHeader_MitigatesLargeAllocations()
	{
		var sequence = new Sequence<byte>();
		var writer = new MessagePackWriter(sequence);
		writer.WriteMapHeader(9999);
		writer.Flush();

		Assert.Throws<EndOfStreamException>(() =>
		{
			var reader = new MessagePackReader(sequence);
			reader.ReadMapHeader();
		});
	}

	[Test]
	public void ReadMapHeader_MitigatesLargeAllocations_WithOverflowingCount()
	{
		byte[] msgpack = [MessagePackCode.Map32, 0x40, 0x00, 0x00, 0x00];

		Assert.Throws<EndOfStreamException>(() =>
		{
			var reader = new MessagePackReader(msgpack);
			reader.ReadMapHeader();
		});
	}

	[Test]
	public void TryReadMapHeader()
	{
		var sequence = new Sequence<byte>();
		var writer = new MessagePackWriter(sequence);
		const int expectedCount = 100;
		writer.WriteMapHeader(expectedCount);
		writer.Flush();

		var reader = new MessagePackReader(sequence.AsReadOnlySequence.Slice(0, sequence.Length - 1));
		Assert.False(reader.TryReadMapHeader(out _));

		reader = new MessagePackReader(sequence);
		Assert.True(reader.TryReadMapHeader(out int actualCount));
		Assert.Equal(expectedCount, actualCount);
	}

	[Test]
	public void TryReadMapHeader_Ranges()
	{
		this.AssertCodeRange((ref MessagePackReader r) => r.TryReadMapHeader(out _), c => c is >= MessagePackCode.MinFixMap and <= MessagePackCode.MaxFixMap, c => c is MessagePackCode.Map16 or MessagePackCode.Map32);
	}

	[Test]
	public void TryReadArrayHeader_Ranges()
	{
		this.AssertCodeRange((ref MessagePackReader r) => r.TryReadArrayHeader(out _), c => c is >= MessagePackCode.MinFixArray and <= MessagePackCode.MaxFixArray, c => c is MessagePackCode.Array16 or MessagePackCode.Array32);
	}

	[Test]
	public void TryReadString_Ranges()
	{
		this.AssertCodeRange((ref MessagePackReader r) => r.TryReadStringSpan(out _), c => c is MessagePackCode.Nil, c => c is (>= MessagePackCode.MinFixStr and <= MessagePackCode.MaxFixStr) or MessagePackCode.Str8 or MessagePackCode.Str16 or MessagePackCode.Str32);
	}

	[Test]
	public void TryReadInt_Ranges()
	{
		this.AssertCodeRange((ref MessagePackReader r) => r.ReadInt32(), c => c is (>= MessagePackCode.MinFixInt and <= MessagePackCode.MaxFixInt) or (>= MessagePackCode.MinNegativeFixInt and <= MessagePackCode.MaxNegativeFixInt), c => c is MessagePackCode.Int64 or MessagePackCode.Int32 or MessagePackCode.Int16 or MessagePackCode.Int8 or MessagePackCode.UInt64 or MessagePackCode.UInt32 or MessagePackCode.UInt16 or MessagePackCode.UInt8);
	}

	[Test]
	public void ReadExtensionHeader_MitigatesLargeAllocations()
	{
		var sequence = new Sequence<byte>();
		var writer = new MessagePackWriter(sequence);
		writer.Write(new ExtensionHeader(3, 1));
		writer.WriteRaw(new byte[1]);
		writer.Flush();

		Assert.Throws<EndOfStreamException>(() =>
		{
			var truncatedReader = new MessagePackReader(sequence.AsReadOnlySequence.Slice(0, sequence.Length - 1));
			truncatedReader.ReadExtensionHeader();
		});

		var reader = new MessagePackReader(sequence);
		reader.ReadExtensionHeader();
	}

	[Test]
	public void TryReadExtensionHeader()
	{
		var sequence = new Sequence<byte>();
		var writer = new MessagePackWriter(sequence);
		var expectedExtensionHeader = new ExtensionHeader(4, 100);
		writer.Write(expectedExtensionHeader);
		writer.Flush();

		var reader = new MessagePackReader(sequence.AsReadOnlySequence.Slice(0, sequence.Length - 1));
		Assert.False(reader.TryReadExtensionHeader(out _));

		reader = new MessagePackReader(sequence);
		Assert.True(reader.TryReadExtensionHeader(out ExtensionHeader actualExtensionHeader));
		Assert.Equal(expectedExtensionHeader, actualExtensionHeader);
	}

	[Test]
	public void TryReadStringSpan_Fragmented()
	{
		var contiguousSequence = new Sequence<byte>();
		var writer = new MessagePackWriter(contiguousSequence);
		byte[] expected = [0x1, 0x2, 0x3];
		writer.WriteString(expected);
		writer.Flush();
		ReadOnlySequence<byte> fragmentedSequence = InsertFragmentBreak(contiguousSequence.AsReadOnlySequence, 2);

		var reader = new MessagePackReader(fragmentedSequence);
		Assert.False(reader.TryReadStringSpan(out ReadOnlySpan<byte> span));
		Assert.Equal(0, span.Length);

		// After failing to read the span, a caller should still be able to read it as a sequence.
		ReadOnlySequence<byte>? actualSequence = reader.ReadStringSequence();
		Assert.True(actualSequence.HasValue);
		Assert.False(actualSequence.Value.IsSingleSegment);
		Assert.Equal([1, 2, 3], actualSequence.Value.ToArray());
	}

	[Test]
	public void TryReadStringSpan_Contiguous()
	{
		var sequence = new Sequence<byte>();
		var writer = new MessagePackWriter(sequence);
		byte[] expected = new byte[] { 0x1, 0x2, 0x3 };
		writer.WriteString(expected);
		writer.Flush();

		var reader = new MessagePackReader(sequence);
		Assert.True(reader.TryReadStringSpan(out ReadOnlySpan<byte> span));
		Assert.Equal(expected, span.ToArray());
		Assert.True(reader.End);
	}

	[Test]
	public void TryReadStringSpan_Nil()
	{
		var sequence = new Sequence<byte>();
		var writer = new MessagePackWriter(sequence);
		writer.WriteNil();
		writer.Flush();

		var reader = new MessagePackReader(sequence);
		Assert.False(reader.TryReadStringSpan(out ReadOnlySpan<byte> span));
		Assert.Equal(0, span.Length);
		Assert.Equal(sequence.AsReadOnlySequence.Start, reader.Position);
	}

	[Test]
	public void TryReadStringSpan_WrongType()
	{
		var sequence = new Sequence<byte>();
		var writer = new MessagePackWriter(sequence);
		writer.Write(3);
		writer.Flush();

		Assert.Throws<MessagePackSerializationException>(() =>
		{
			var reader = new MessagePackReader(sequence);
			reader.TryReadStringSpan(out ReadOnlySpan<byte> span);
		});
	}

	[Test]
	public void ReadStringSpan_Fragmented()
	{
		var contiguousSequence = new Sequence<byte>();
		var writer = new MessagePackWriter(contiguousSequence);
		byte[] expected = [0x1, 0x2, 0x3];
		writer.WriteString(expected);
		writer.Flush();
		ReadOnlySequence<byte> fragmentedSequence = InsertFragmentBreak(contiguousSequence.AsReadOnlySequence, 2);

		var reader = new MessagePackReader(fragmentedSequence);
		ReadOnlySpan<byte> span = reader.ReadStringSpan();
		Assert.Equal([1, 2, 3], span.ToArray());
	}

	[Test]
	public void ReadStringSpan_Contiguous()
	{
		var sequence = new Sequence<byte>();
		var writer = new MessagePackWriter(sequence);
		byte[] expected = [0x1, 0x2, 0x3];
		writer.WriteString(expected);
		writer.Flush();

		var reader = new MessagePackReader(sequence);
		ReadOnlySpan<byte> span = reader.ReadStringSpan();
		Assert.Equal(expected, span.ToArray());
		Assert.True(reader.End);
	}

	[Test]
	public void ReadStringSpan_Nil()
	{
		var sequence = new Sequence<byte>();
		var writer = new MessagePackWriter(sequence);
		writer.WriteNil();
		writer.Flush();

		Assert.Throws<MessagePackSerializationException>(() =>
		{
			var reader = new MessagePackReader(sequence);
			reader.ReadStringSpan();
		});
	}

	[Test]
	public void ReadStringSpan_WrongType()
	{
		var sequence = new Sequence<byte>();
		var writer = new MessagePackWriter(sequence);
		writer.Write(3);
		writer.Flush();

		Assert.Throws<MessagePackSerializationException>(() =>
		{
			var reader = new MessagePackReader(sequence);
			reader.ReadStringSpan();
		});
	}

	[Test]
	public void ReadString_MultibyteChars()
	{
		var reader = new MessagePackReader(TestConstants.MsgPackEncodedMultibyteCharString);
		string? actual = reader.ReadString();
		Assert.Equal(TestConstants.MultibyteCharString, actual);
	}

	[Test]
	public void ReadRaw()
	{
		var sequence = new Sequence<byte>();
		var writer = new MessagePackWriter(sequence);
		writer.Write(3);
		writer.WriteArrayHeader(2);
		writer.Write(1);
		writer.Write("Hi");
		writer.Write(5);
		writer.Flush();

		var reader = new MessagePackReader(sequence.AsReadOnlySequence);

		ReadOnlySequence<byte> first = reader.ReadRaw(new SerializationContext());
		Assert.Equal(1, first.Length);
		Assert.Equal(3, new MessagePackReader(first).ReadInt32());

		ReadOnlySequence<byte> second = reader.ReadRaw(new SerializationContext());
		Assert.Equal(5, second.Length);

		ReadOnlySequence<byte> third = reader.ReadRaw(new SerializationContext());
		Assert.Equal(1, third.Length);

		Assert.True(reader.End);
	}

	[Test]
	public void Read_CheckOperations_WithNoBytesLeft()
	{
		ReadOnlySequence<byte> partialMessage = default;

		AssertThrowsEndOfStreamException(partialMessage, (ref MessagePackReader reader) => reader.NextCode);
		AssertThrowsEndOfStreamException(partialMessage, (ref MessagePackReader reader) => reader.NextMessagePackType);

		// These Try methods are meant to return false when it's not a matching code. End of stream when calling these methods is still unexpected.
		AssertThrowsEndOfStreamException(partialMessage, (ref MessagePackReader reader) => reader.TryReadNil());
		AssertThrowsEndOfStreamException(partialMessage, (ref MessagePackReader reader) => reader.TryReadStringSpan(out _));
		AssertThrowsEndOfStreamException(partialMessage, (ref MessagePackReader reader) => reader.IsNil);
	}

	[Test]
	public void Read_WithInsufficientBytesLeft()
	{
		void AssertIncomplete<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(WriterEncoder encoder, ReadOperation<T> decoder, bool validMsgPack = true)
		{
			ReadOnlySequence<byte> sequence = Encode(encoder);

			// Test with every possible truncated length.
			for (long len = sequence.Length - 1; len >= 0; len--)
			{
				ReadOnlySequence<byte> truncated = sequence.Slice(0, len);
				AssertThrowsEndOfStreamException<T>(truncated, decoder);

				if (validMsgPack)
				{
					AssertThrowsEndOfStreamException(truncated, (ref MessagePackReader reader) => reader.Skip(new SerializationContext()));
				}
			}
		}

		AssertIncomplete((ref MessagePackWriter writer) => writer.WriteArrayHeader(0xfffffff), (ref MessagePackReader reader) => reader.ReadArrayHeader());
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write(true), (ref MessagePackReader reader) => reader.ReadBoolean());
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write(0xff), (ref MessagePackReader reader) => reader.ReadByte());
		AssertIncomplete((ref MessagePackWriter writer) => writer.WriteString(Encoding.UTF8.GetBytes("hi")), (ref MessagePackReader reader) => reader.ReadBytes());
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write('c'), (ref MessagePackReader reader) => reader.ReadChar());
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write(DateTime.Now), (ref MessagePackReader reader) => reader.ReadDateTime());
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write(double.MaxValue), (ref MessagePackReader reader) => reader.ReadDouble());
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write(new Extension(5, new byte[3])), (ref MessagePackReader reader) => reader.ReadExtension());
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write(new ExtensionHeader(5, 3)), (ref MessagePackReader reader) => reader.ReadExtensionHeader());
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write(0xff), (ref MessagePackReader reader) => reader.ReadInt16());
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write(0xff), (ref MessagePackReader reader) => reader.ReadInt32());
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write(0xff), (ref MessagePackReader reader) => reader.ReadInt64());
		AssertIncomplete((ref MessagePackWriter writer) => writer.WriteMapHeader(0xfffffff), (ref MessagePackReader reader) => reader.ReadMapHeader());
#pragma warning disable SA1107 // Code should not contain multiple statements on one line
		AssertIncomplete((ref MessagePackWriter writer) => writer.WriteNil(), (ref MessagePackReader reader) => { reader.ReadNil(); return MessagePackCode.Nil; });
#pragma warning restore SA1107 // Code should not contain multiple statements on one line
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write("hi"), (ref MessagePackReader reader) => reader.ReadRaw(new SerializationContext()));
		AssertIncomplete((ref MessagePackWriter writer) => writer.WriteRaw(new byte[10]), (ref MessagePackReader reader) => reader.ReadRaw(10), validMsgPack: false);
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write(0xff), (ref MessagePackReader reader) => reader.ReadSByte());
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write(0xff), (ref MessagePackReader reader) => reader.ReadSingle());
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write("hi"), (ref MessagePackReader reader) => reader.ReadString());
		AssertIncomplete((ref MessagePackWriter writer) => writer.WriteString(Encoding.UTF8.GetBytes("hi")), (ref MessagePackReader reader) => reader.ReadStringSequence());
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write(0xff), (ref MessagePackReader reader) => reader.ReadUInt16());
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write(0xff), (ref MessagePackReader reader) => reader.ReadUInt32());
		AssertIncomplete((ref MessagePackWriter writer) => writer.Write(0xff), (ref MessagePackReader reader) => reader.ReadUInt64());
	}

	[Test]
	public void CreatePeekReader()
	{
		var reader = new MessagePackReader(StringEncodedAsFixStr);
		reader.ReadRaw(1); // advance to test that the peek reader starts from a non-initial position.
		MessagePackReader peek = reader.CreatePeekReader();

		// Verify equivalence
		Assert.Equal(reader.Position, peek.Position);
		Assert.Equal(reader.Sequence, peek.Sequence);

		// Verify that advancing the peek reader does not advance the original.
		SequencePosition originalPosition = reader.Position;
		peek.ReadRaw(1);
		Assert.NotEqual(originalPosition, peek.Position);
		Assert.Equal(originalPosition, reader.Position);
	}

	private static void AssertThrowsEndOfStreamException(ReadOnlySequence<byte> sequence, ReaderOperation readOperation)
	{
		Assert.Throws<EndOfStreamException>(() =>
		{
			var reader = new MessagePackReader(sequence);
			readOperation(ref reader);
		});
	}

	private static void AssertThrowsEndOfStreamException<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(ReadOnlySequence<byte> sequence, ReadOperation<T> readOperation)
	{
		Assert.Throws<EndOfStreamException>(() =>
		{
			Decode(sequence, readOperation);
		});
	}

	private static T Decode<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(ReadOnlySequence<byte> sequence, ReadOperation<T> readOperation)
	{
		var reader = new MessagePackReader(sequence);
		return readOperation(ref reader);
	}

	private static ReadOnlySequence<byte> Encode(WriterEncoder cb)
	{
		var sequence = new Sequence<byte>();
		var writer = new MessagePackWriter(sequence);
		cb(ref writer);
		writer.Flush();
		return sequence.AsReadOnlySequence;
	}

	/// <summary>
	/// Extend a sequence by a given number of bytes.
	/// </summary>
	/// <param name="seq">The sequence to extend.</param>
	/// <param name="bytes">The number of bytes to append.</param>
	/// <remarks>
	/// This can be useful to exercise code paths beyond a minimal length remaining check.
	/// Segments share a single backing buffer so large logical lengths do not require large allocations.
	/// </remarks>
	private static void AddFiller(Sequence<byte> seq, ulong bytes)
	{
		byte[] buffer = new byte[1024 * 1024];
		while (bytes > 0)
		{
			int len = (int)Math.Min(bytes, (ulong)buffer.Length);
			seq.Append(buffer.AsMemory(0, len));
			bytes -= (ulong)len;
		}
	}

	private void AssertCodeRange(RangeChecker predicate, Func<byte, bool> isOneByteRepresentation, Func<byte, bool> isIntroductoryByte)
	{
		bool mismatch = false;
		byte[] buffer = new byte[1];
		foreach (byte code in Enumerable.Range(byte.MinValue, byte.MaxValue))
		{
			try
			{
				bool expectedOneByte = isOneByteRepresentation(code);
				bool expectedLeadingByte = isIntroductoryByte(code);
				if (expectedLeadingByte && expectedOneByte)
				{
					throw new Exception("Byte cannot be both a leading byte and a one-byte representation.");
				}

				bool expectedMatch = expectedOneByte || expectedLeadingByte;
				buffer[0] = code;
				MessagePackReader reader = new(buffer);
				bool actual;
				try
				{
					predicate(ref reader);
					actual = true;
				}
				catch (MessagePackSerializationException)
				{
					actual = false;
				}
				catch (EndOfStreamException) when (expectedLeadingByte)
				{
					actual = true;
				}

				if (expectedMatch != actual)
				{
					Console.WriteLine($"Byte 0x{code:x2} was {actual} but was expected to be {expectedMatch}.");
					mismatch = true;
				}
			}
			catch (Exception ex)
			{
				mismatch = true;
				Console.WriteLine($"Byte 0x{code:x2} threw an exception: {ex}");
			}
		}

		if (mismatch)
		{
			throw new Exception("One or more byte values did not match the expected range.");
		}
	}

	/// <summary>
	/// Verifies that a ref struct can create and store a MessagePackReader given a short-lived copy of a
	/// <see cref="ReadOnlySequence{T}"/>.
	/// </summary>
	/// <remarks>
	/// This is a 'test' simply by being declared, since C# won't compile it if it's not valid.
	/// </remarks>
	private ref partial struct MySequenceReader
	{
		private MessagePackReader reader;

		public MySequenceReader(ReadOnlySequence<byte> seq)
		{
			this.reader = new MessagePackReader(seq);
		}
	}

	public partial class LargeValue
	{
		[Test, MatrixDataSource]
		public void TryReadArrayHeader_Int32(bool fragmented)
		{
			Sequence<byte> sequence = new();
			MessagePackWriter writer = new(sequence);
			writer.WriteArrayHeader(int.MaxValue);
			writer.Flush();

			ReadOnlySequence<byte> ros = fragmented ? InsertFragmentBreak<byte>(sequence, 2) : sequence;

			MessagePackReader reader = new(ros);
			Assert.True(reader.TryReadArrayHeader(out int actualCount));
			Assert.Equal(int.MaxValue, actualCount);
		}

		[Test, MatrixDataSource]
		public void TryReadArrayHeader_UInt32(bool fragmented)
		{
			Sequence<byte> sequence = new();
			MessagePackWriter writer = new(sequence);
			writer.WriteArrayHeader(uint.MaxValue);
			writer.Flush();

			ReadOnlySequence<byte> ros = fragmented ? InsertFragmentBreak<byte>(sequence, 2) : sequence;

			MessagePackReader reader = new(ros);
			Assert.True(reader.TryReadArrayHeader(out uint actualCount));
			Assert.Equal(uint.MaxValue, actualCount);

			reader = new(ros);
			try
			{
				reader.TryReadArrayHeader(out int _);
				Assert.Fail("Expected an OverflowException to be thrown.");
			}
			catch (OverflowException)
			{
			}

			Assert.Equal(0, reader.Consumed);
		}

		[Test, MatrixDataSource]
		public void ReadArrayHeader_UInt32(bool fragmented)
		{
			Sequence<byte> sequence = new();
			MessagePackWriter writer = new(sequence);
			writer.WriteArrayHeader(uint.MaxValue);
			writer.Flush();
			AddFiller(sequence, uint.MaxValue);

			ReadOnlySequence<byte> ros = fragmented ? InsertFragmentBreak<byte>(sequence, 2) : sequence;
			MessagePackReader reader = new(ros);
			Assert.Equal(uint.MaxValue, reader.ReadArrayHeaderUInt32());

			reader = new(ros);
			try
			{
				reader.ReadArrayHeader();
				Assert.Fail("Expected an OverflowException to be thrown.");
			}
			catch (OverflowException)
			{
			}

			Assert.Equal(0, reader.Consumed);
		}

		[Test, MatrixDataSource]
		public void TryReadMapHeader_Int32(bool fragmented)
		{
			Sequence<byte> sequence = new();
			MessagePackWriter writer = new(sequence);
			writer.WriteMapHeader(int.MaxValue);
			writer.Flush();

			ReadOnlySequence<byte> ros = fragmented ? InsertFragmentBreak<byte>(sequence, 2) : sequence;

			MessagePackReader reader = new(ros);
			Assert.True(reader.TryReadMapHeader(out int actualCount));
			Assert.Equal(int.MaxValue, actualCount);
		}

		[Test, MatrixDataSource]
		public void TryReadMapHeader_UInt32(bool fragmented)
		{
			Sequence<byte> sequence = new();
			MessagePackWriter writer = new(sequence);
			writer.WriteMapHeader(uint.MaxValue);
			writer.Flush();

			ReadOnlySequence<byte> ros = fragmented ? InsertFragmentBreak<byte>(sequence, 2) : sequence;
			MessagePackReader reader = new(ros);
			Assert.True(reader.TryReadMapHeader(out uint actualCount));
			Assert.Equal(uint.MaxValue, actualCount);

			reader = new(ros);
			try
			{
				reader.TryReadMapHeader(out int _);
				Assert.Fail("Expected an OverflowException to be thrown.");
			}
			catch (OverflowException)
			{
			}

			Assert.Equal(0, reader.Consumed);
		}

		[Test, MatrixDataSource]
		public void ReadMapHeader_UInt32(bool fragmented)
		{
			Sequence<byte> sequence = new();
			MessagePackWriter writer = new(sequence);
			writer.WriteMapHeader(uint.MaxValue);
			writer.Flush();
			AddFiller(sequence, 2UL * uint.MaxValue);

			ReadOnlySequence<byte> ros = fragmented ? InsertFragmentBreak<byte>(sequence, 2) : sequence;
			MessagePackReader reader = new(ros);
			Assert.Equal(uint.MaxValue, reader.ReadMapHeaderUInt32());

			reader = new(ros);
			try
			{
				reader.ReadMapHeader();
				Assert.Fail("Expected an OverflowException to be thrown.");
			}
			catch (OverflowException)
			{
			}

			Assert.Equal(0, reader.Consumed);
		}
	}

	private partial class ExactArrayPool<T> : ArrayPool<T>
	{
		public override T[] Rent(int minimumLength) => new T[minimumLength];

		public override void Return(T[] array, bool clearArray = false)
		{
		}
	}
}
