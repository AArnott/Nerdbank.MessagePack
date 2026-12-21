// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

public abstract partial class EnumTests : MessagePackSerializerTestBase
{
	public enum Simple
	{
		One,
		Two,
		Three,
	}

	public enum CaseInsensitiveCollisions
	{
		One,
		OnE,
	}

	[Flags]
	public enum FlagsEnum
	{
		None = 0,
		One = 1,
		Two = 2,
		Four = 4,
	}

	/// <summary>
	/// This enum has two members with the same value but different names.
	/// </summary>
	public enum EnumWithNonUniqueNames
	{
		One = 1,
		AnotherOne = 1,
		Two = 2,
	}

	public enum EnumWithRenamedValues
	{
		[EnumMemberShape(Name = "1st")]
		First,
		[EnumMemberShape(Name = "2nd")]
		Second,
	}

	public MessagePackType ExpectedType { get; set; }

	[Test]
	public void SimpleEnum()
	{
		this.AssertEnum<Simple, Witness>(Simple.Two);
	}

	[Test]
	public void Enum_WithCaseInsensitiveCollisions()
	{
		this.AssertEnum<CaseInsensitiveCollisions, Witness>(CaseInsensitiveCollisions.OnE);
		this.AssertEnum<CaseInsensitiveCollisions, Witness>(CaseInsensitiveCollisions.One);
	}

	[Test]
	public void NonExistentValue_NonFlags()
	{
		this.ExpectedType = MessagePackType.Integer;
		this.AssertEnum<Simple, Witness>((Simple)15);
	}

	[Test]
	public void NonExistentValue_Flags()
	{
		this.ExpectedType = MessagePackType.Integer;
		this.AssertEnum<FlagsEnum, Witness>((FlagsEnum)15);
	}

	[Test]
	public void OneValueFromFlags()
	{
		this.AssertEnum<FlagsEnum, Witness>(FlagsEnum.One);
	}

	[Test]
	public void MultipleFlags()
	{
		this.ExpectedType = MessagePackType.Integer;
		this.AssertEnum<FlagsEnum, Witness>(FlagsEnum.One | FlagsEnum.Two);
	}

	[Test]
	public void NonUniqueNamesInEnum_Roundtrip()
	{
		this.AssertEnum<EnumWithNonUniqueNames, Witness>(EnumWithNonUniqueNames.AnotherOne);
		this.AssertEnum<EnumWithNonUniqueNames, Witness>(EnumWithNonUniqueNames.One);
	}

	private static ReadOnlySequence<byte> SerializeEnumName(string name)
	{
		Sequence<byte> seq = new();
		MessagePackWriter writer = new(seq);
		writer.Write(name);
		writer.Flush();
		return seq;
	}

	private ReadOnlySequence<byte> AssertEnum<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicNestedTypes | DynamicallyAccessedMemberTypes.NonPublicMethods)] TWitness>(T value)
		where T : struct, Enum
#if NET
		where TWitness : IShapeable<T>
#endif
	{
		ReadOnlySequence<byte> msgpack = this.AssertRoundtrip<T, TWitness>(value);
		this.AssertType(msgpack, this.ExpectedType);
		Console.WriteLine(value);
		return msgpack;
	}

	private void AssertType(ReadOnlySequence<byte> msgpack, MessagePackType expectedType)
	{
		MessagePackReader reader = new(msgpack);
		Assert.Equal(expectedType, reader.NextMessagePackType);
	}

	[InheritsTests]
	public partial class EnumAsStringTests : EnumTests
	{
		public EnumAsStringTests()
		{
			this.Serializer = this.Serializer with { SerializeEnumValuesByName = true };
			this.ExpectedType = MessagePackType.String;
		}

		[Test]
		public void CaseInsensitiveByDefault()
		{
			Assert.Equal(Simple.One, this.Serializer.Deserialize<Simple, Witness>(SerializeEnumName("ONE"), this.TimeoutToken));
		}

		[Test]
		public void UnrecognizedName()
		{
			MessagePackSerializationException ex = Assert.Throws<MessagePackSerializationException>(() => this.Serializer.Deserialize<Simple, Witness>(SerializeEnumName("FOO"), this.TimeoutToken));
			Console.WriteLine(ex.Message);
		}

		[Test]
		public void NonUniqueNamesInEnum_ParseEitherName()
		{
			Assert.Equal(EnumWithNonUniqueNames.One, this.Serializer.Deserialize<EnumWithNonUniqueNames, Witness>(SerializeEnumName(nameof(EnumWithNonUniqueNames.One)), this.TimeoutToken));
			Assert.Equal(EnumWithNonUniqueNames.AnotherOne, this.Serializer.Deserialize<EnumWithNonUniqueNames, Witness>(SerializeEnumName(nameof(EnumWithNonUniqueNames.AnotherOne)), this.TimeoutToken));
		}

		[Test]
		public void RenamedEnumValues()
		{
			ReadOnlySequence<byte> msgpack = this.AssertEnum<EnumWithRenamedValues, Witness>(EnumWithRenamedValues.First);
			MessagePackReader reader = new(msgpack);
			string? actual = reader.ReadString();
			Assert.Equal("1st", actual);
		}
	}

	[InheritsTests]
	public partial class EnumAsOrdinalTests : EnumTests
	{
		public EnumAsOrdinalTests()
		{
			this.Serializer = this.Serializer with { SerializeEnumValuesByName = false };
			this.ExpectedType = MessagePackType.Integer;
		}
	}

	[GenerateShapeFor<Simple>]
	[GenerateShapeFor<CaseInsensitiveCollisions>]
	[GenerateShapeFor<FlagsEnum>]
	[GenerateShapeFor<EnumWithNonUniqueNames>]
	[GenerateShapeFor<EnumWithRenamedValues>]
	private partial class Witness;
}
