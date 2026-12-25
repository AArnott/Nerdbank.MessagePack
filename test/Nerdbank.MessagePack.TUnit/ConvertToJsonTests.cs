// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;

public partial class ConvertToJsonTests : MessagePackSerializerTestBase
{
	[Test]
	public void Null() => this.AssertConvertToJson<Primitives>("null", null);

	[Test]
	public void Simple() => this.AssertConvertToJson(@"{""Seeds"":3,""Is"":true,""Number"":1.2}", new Primitives(3, true, 1.2));

	[Test]
	public void Simple2() => this.AssertConvertToJson(@"{""Seeds"":-3,""Is"":true,""Number"":-0.3}", new Primitives(-3, true, -0.3));

	[Test]
	public void Array() => this.AssertConvertToJson(@"{""IntArray"":[1,2,3]}", new ArrayWrapper(1, 2, 3));

	/// <summary>
	/// Verifies the behavior of the simpler method that takes a buffer and returns a string.
	/// </summary>
	[Test]
	public void Sequence() => Assert.Equal("null", this.Serializer.ConvertToJson(new([0xc0])));

	[Test]
	public void StackGuard_Array()
	{
		byte[] payload = this.FormatNestedArrays(this.Serializer.StartingContext.MaxDepth + 1);

		MessagePackSerializationException ex = Assert.Throws<MessagePackSerializationException>(() => this.Serializer.ConvertToJson(payload));
		Console.WriteLine(ex.ToString());
	}

	[Test]
	public void StackGuard_Array_Streaming()
	{
		byte[] payload = this.FormatNestedArrays(this.Serializer.StartingContext.MaxDepth + 1);
		using StringWriter jsonWriter = new();

		MessagePackSerializationException ex = Assert.Throws<MessagePackSerializationException>(() => this.ConvertPayloadToJson(payload, jsonWriter));
		Console.WriteLine(ex.ToString());
	}

	[Test]
	public void StackGuard_Array_WithinLimit()
	{
		int depth = this.Serializer.StartingContext.MaxDepth;
		byte[] payload = this.FormatNestedArrays(depth);

		Assert.Equal(new string('[', depth) + "null" + new string(']', depth), this.Serializer.ConvertToJson(payload));
	}

	[Test]
	public void Guid_LittleEndian()
	{
		Guid guid = Guid.NewGuid();
		this.AssertConvertToJson(
			$$"""
			{"Value":"{{guid:D}}"}
			""",
			new GuidWrapper(guid));
	}

	[Test]
	public void BigInteger()
	{
		BigInteger value = new BigInteger(ulong.MaxValue) * 3;
		this.AssertConvertToJson(
			$$"""
			{"Value":{{value}}}
			""",
			new BigIntegerWrapper(value));
	}

	[Test]
	public void Decimal()
	{
		decimal value = new decimal(ulong.MaxValue) * 3;
		this.AssertConvertToJson(
			$$"""
			{"Value":{{value}}}
			""",
			new DecimalWrapper(value));
	}

#if NET
	[Test]
	public void Int128()
	{
		foreach (Int128 value in new[] { System.Int128.MinValue, 0, System.Int128.MaxValue })
		{
			this.AssertConvertToJson(
				$$"""
			{"Value":{{value.ToString(CultureInfo.InvariantCulture)}}}
			""",
				new Int128Wrapper(value));
		}
	}

	[Test]
	public void UInt128()
	{
		foreach (UInt128 value in new[] { System.UInt128.MinValue, System.UInt128.MaxValue })
		{
			this.AssertConvertToJson(
				$$"""
			{"Value":{{value.ToString(CultureInfo.InvariantCulture)}}}
			""",
				new UInt128Wrapper(value));
		}
	}
#endif

	[Test]
	public void Indented_Object_Tabs()
	{
		this.AssertConvertToJson(
			"""
			{
				"Seeds": 3,
				"Is": true,
				"Number": 1.2
			}
			""",
			new Primitives(3, true, 1.2),
			new() { Indentation = "\t" });
	}

	[Test]
	public void Indented_Object_Spaces()
	{
		this.AssertConvertToJson(
			"""
			{
			  "Seeds": 3,
			  "Is": true,
			  "Number": 1.2
			}
			""",
			new Primitives(3, true, 1.2),
			new() { Indentation = "  " });
	}

	[Test]
	public void Indented_Array()
	{
		this.AssertConvertToJson(
			"""
			{
				"IntArray": [
					1,
					2,
					3
				]
			}
			""",
			new ArrayWrapper([1, 2, 3]),
			new() { Indentation = "\t" });
	}

	[Test]
	public void Indented_TrailingCommas_Array()
	{
		this.AssertConvertToJson5(
			"""
			{
				"IntArray": [
					1,
					2,
					3,
				],
			}
			""",
			new ArrayWrapper([1, 2, 3]),
			new() { Indentation = "\t", TrailingCommas = true });
	}

	/// <summary>
	/// Asserts that trailing commas are not added when we're not using newlines anyway.
	/// </summary>
	[Test]
	public void TrailingCommas_IgnoredWithoutIndentation()
	{
		this.AssertConvertToJson(
			"""
			{"Seeds":3,"Is":true,"Number":1.2}
			""",
			new Primitives(3, true, 1.2),
			new() { TrailingCommas = true });
	}

	[Test]
	public void Indented_TrailingCommas()
	{
		this.AssertConvertToJson5(
			"""
			{
				"Seeds": 3,
				"Is": true,
				"Number": 1.2,
			}
			""",
			new Primitives(3, true, 1.2),
			new() { Indentation = "\t", TrailingCommas = true });
	}

	[Test]
	public void Indented_NestingObject()
	{
		this.Serializer = this.Serializer with { SerializeDefaultValues = SerializeDefaultValuesPolicy.Required };

		this.AssertConvertToJson5(
			"""
			{
				"Nested": {
					"Array": [
						{},
						{
							"Value": "Hi",
						},
						{
							"Array": [],
						},
					],
				},
			}
			""",
			new NestingObject(new NestingObject(Array: [new NestingObject(), new NestingObject(Value: "Hi"), new NestingObject(Array: [])])),
			new() { Indentation = "\t", TrailingCommas = true });
	}

	private void AssertConvertToJson<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>([StringSyntax("json")] string expected, T? value, MessagePackSerializer.JsonOptions? options = null)
#if NET
		where T : IShapeable<T>
#endif
	{
		string json = this.ConvertToJson(value, options);
		Console.WriteLine(json);
		Assert.Equal(expected, json);
	}

	private void AssertConvertToJson5<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>([StringSyntax("json5")] string expected, T? value, MessagePackSerializer.JsonOptions? options = null)
#if NET
		where T : IShapeable<T>
#endif
	{
		string json = this.ConvertToJson(value, options);
		Console.WriteLine(json);
		Assert.Equal(expected, json);
	}

	private string ConvertToJson<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T>(T? value, MessagePackSerializer.JsonOptions? options)
#if NET
		where T : IShapeable<T>
#endif
	{
		Sequence<byte> sequence = new();
#if NET
		this.Serializer.Serialize(sequence, value);
#else
		this.Serializer.Serialize(sequence, value, Witness.GeneratedTypeShapeProvider.GetTypeShapeOrThrow<T>());
#endif
		using StringWriter jsonWriter = new();
		MessagePackReader reader = new(sequence);
		this.Serializer.ConvertToJson(ref reader, jsonWriter, options);
		return jsonWriter.ToString();
	}

	private byte[] FormatNestedArrays(int depth) => Enumerable.Repeat((byte)0x91, depth).Append((byte)0xc0).ToArray();

	private void ConvertPayloadToJson(byte[] payload, TextWriter jsonWriter)
	{
		MessagePackReader reader = new(payload);
		this.Serializer.ConvertToJson(ref reader, jsonWriter);
	}

	[GenerateShape]
	public partial record Primitives(int Seeds, bool Is, double Number);

	[GenerateShape]
	public partial record ArrayWrapper(params int[] IntArray);

	[GenerateShape]
	public partial record GuidWrapper(Guid Value);

	[GenerateShape]
	public partial record BigIntegerWrapper(BigInteger Value);

	[GenerateShape]
	public partial record DecimalWrapper(decimal Value);

#if NET
	[GenerateShape]
	public partial record Int128Wrapper(Int128 Value);

	[GenerateShape]
	public partial record UInt128Wrapper(UInt128 Value);
#endif

	[GenerateShape]
	public partial record NestingObject(NestingObject? Nested = null, NestingObject[]? Array = null, string? Value = null);

	[GenerateShapeFor<Primitives>]
	private partial class Witness;
}
