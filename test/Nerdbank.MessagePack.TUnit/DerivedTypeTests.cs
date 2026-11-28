// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

public partial class DerivedTypeTests : MessagePackSerializerTestBase
{
	[Test, MatrixDataSource]
	public async Task BaseType(bool async)
	{
		BaseClass value = new() { BaseClassProperty = 5 };
		ReadOnlySequence<byte> msgpack = async ? await this.AssertRoundtripAsync(value) : this.AssertRoundtrip(value);

		// Assert that it's serialized in its special syntax that allows for derived types.
		MessagePackReader reader = new(msgpack);
		Assert.Equal(2, reader.ReadArrayHeader());
		reader.ReadNil();
		Assert.Equal(1, reader.ReadMapHeader());
		Assert.Equal(nameof(BaseClass.BaseClassProperty), reader.ReadString());
	}

	[Test]
	public void BaseTypeExplicitIdentifier()
	{
		BaseTypeExplicitBase? result = this.Roundtrip(new BaseTypeExplicitBase());

		// Assert that an array wrapper was created.
		MessagePackReader reader = new(this.lastRoundtrippedMsgpack);
		Assert.Equal(2, reader.ReadArrayHeader());

		// We don't care which of the identifiers from the attribute were picked,
		// but we want to make sure it isn't the null default used w/o attributes.
		Assert.False(reader.TryReadNil());
		reader.Skip(default);

		Assert.Equal(0, reader.ReadMapHeader());
	}

	[Test]
	public void BaseTypeExplicitIdentifier_RuntimeMapping()
	{
		this.Serializer = this.Serializer with { SerializeDefaultValues = SerializeDefaultValuesPolicy.Required };

		DerivedShapeMapping<BaseClass> mapping = new();
		mapping.Add<BaseClass>(3, Witness.GeneratedTypeShapeProvider);
		this.Serializer = this.Serializer with { DerivedTypeUnions = [mapping] };

		BaseClass? result = this.Roundtrip(new BaseClass());

		// Assert that an array wrapper was created.
		MessagePackReader reader = new(this.lastRoundtrippedMsgpack);
		Assert.Equal(2, reader.ReadArrayHeader());
		Assert.Equal(3, reader.ReadInt32());
		Assert.Equal(0, reader.ReadMapHeader());
	}

	[Test]
	public void DerivedAType()
	{
		ReadOnlySequence<byte> msgpack = this.AssertRoundtrip(new DerivedA { BaseClassProperty = 5, DerivedAProperty = 6 });

		// Assert that this has no special header because it has no Union attribute of its own.
		MessagePackReader reader = new(msgpack);
		Assert.Equal(2, reader.ReadMapHeader());
		Assert.Equal(nameof(DerivedA.DerivedAProperty), reader.ReadString());
		Assert.Equal(6, reader.ReadInt32());
		Assert.Equal(nameof(BaseClass.BaseClassProperty), reader.ReadString());
		Assert.Equal(5, reader.ReadInt32());
		Assert.True(reader.End);
	}

	[Test, MatrixDataSource]
	public async Task DerivedA_AsBaseType(bool async)
	{
		var value = new DerivedA { BaseClassProperty = 5, DerivedAProperty = 6 };
		if (async)
		{
			await this.AssertRoundtripAsync<BaseClass>(value);
		}
		else
		{
			this.AssertRoundtrip<BaseClass>(value);
		}
	}

	[Test]
	public void DerivedAA_AsBaseType() => this.AssertRoundtrip<BaseClass>(new DerivedAA { BaseClassProperty = 5, DerivedAProperty = 6 });

	[Test]
	public void DerivedB_AsBaseType() => this.AssertRoundtrip<BaseClass>(new DerivedB(10) { BaseClassProperty = 5 });

	[Test]
	public void EnumerableDerived_BaseType()
	{
		// This is a lossy operation. Only the collection elements are serialized,
		// and the class cannot be deserialized because the constructor doesn't take a collection.
		EnumerableDerived value = new(3) { BaseClassProperty = 5 };
		byte[] msgpack = this.Serializer.Serialize<BaseClass>(value, this.TimeoutToken);
		Console.WriteLine(this.Serializer.ConvertToJson(msgpack));
	}

	[Test]
	public void ClosedGenericDerived_BaseType() => this.AssertRoundtrip<BaseClass>(new DerivedGeneric<int>(5) { BaseClassProperty = 10 });

	[Test, MatrixDataSource]
	public async Task Null(bool async)
	{
		if (async)
		{
			await this.AssertRoundtripAsync<BaseClass>(null);
		}
		else
		{
			this.AssertRoundtrip<BaseClass>(null);
		}
	}

	[Test]
	public void UnrecognizedAlias()
	{
		Sequence<byte> sequence = new();
		MessagePackWriter writer = new(sequence);
		writer.WriteArrayHeader(2);
		writer.Write(100);
		writer.WriteMapHeader(0);
		writer.Flush();

		MessagePackSerializationException ex = Assert.Throws<MessagePackSerializationException>(() => this.Serializer.Deserialize<BaseClass>(sequence, this.TimeoutToken));
		Console.WriteLine(ex.Message);
	}

	[Test, MatrixDataSource]
	public async Task UnrecognizedAlias_PreservesDiscriminatorAndData(bool async, bool useDiscriminatorObjects, bool useStringAlias)
	{
		this.Serializer = this.Serializer with { UseDiscriminatorObjects = useDiscriminatorObjects };
		Sequence<byte> sequence = new();
		MessagePackWriter writer = new(sequence);
		if (useDiscriminatorObjects)
		{
			writer.WriteMapHeader(1);
		}
		else
		{
			writer.WriteArrayHeader(2);
		}

		if (useStringAlias)
		{
			writer.Write("NewType");
		}
		else
		{
			writer.Write(100);
		}

		writer.WriteMapHeader(2);
		writer.Write(nameof(VersionTolerantBase.BaseProperty));
		writer.Write(1);
		writer.Write("NewProperty");
		writer.Write(2);
		writer.Flush();

		VersionTolerantBase? value = async
			? await this.Serializer.DeserializeAsync<VersionTolerantBase>(PipeReader.Create(sequence), this.TimeoutToken)
			: this.Serializer.Deserialize<VersionTolerantBase>(sequence, this.TimeoutToken);
		Assert.NotNull(value);
		Assert.Equal(1, value.BaseProperty);

		value.BaseProperty = 3;
		byte[] roundtripped;
		if (async)
		{
			using MemoryStream stream = new();
			await this.Serializer.SerializeAsync<VersionTolerantBase>(stream, value, this.TimeoutToken);
			roundtripped = stream.ToArray();
		}
		else
		{
			roundtripped = this.Serializer.Serialize<VersionTolerantBase>(value, this.TimeoutToken);
		}

		MessagePackReader reader = new(roundtripped);
		if (useDiscriminatorObjects)
		{
			Assert.Equal(1, reader.ReadMapHeader());
		}
		else
		{
			Assert.Equal(2, reader.ReadArrayHeader());
		}

		if (useStringAlias)
		{
			Assert.Equal("NewType", reader.ReadString());
		}
		else
		{
			Assert.Equal(100, reader.ReadInt32());
		}

		Assert.Equal(2, reader.ReadMapHeader());
		Assert.Equal(nameof(VersionTolerantBase.BaseProperty), reader.ReadString());
		Assert.Equal(3, reader.ReadInt32());
		Assert.Equal("NewProperty", reader.ReadString());
		Assert.Equal(2, reader.ReadInt32());
	}

	[Test]
	public void UnrecognizedAlias_PreservedDataIsRecognizedByNewerMapping()
	{
		Sequence<byte> sequence = new();
		MessagePackWriter writer = new(sequence);
		writer.WriteArrayHeader(2);
		writer.Write(100);
		writer.WriteMapHeader(2);
		writer.Write(nameof(VersionTolerantBase.BaseProperty));
		writer.Write(1);
		writer.Write(nameof(VersionTolerantNewDerived.NewProperty));
		writer.Write(2);
		writer.Flush();

		VersionTolerantBase? oldVersionValue = this.Serializer.Deserialize<VersionTolerantBase>(sequence, this.TimeoutToken);
		Assert.NotNull(oldVersionValue);

		byte[] preservedData = this.Serializer.Serialize<VersionTolerantBase>(oldVersionValue, this.TimeoutToken);
		DerivedShapeMapping<VersionTolerantBase> mapping = new();
#if NET
		mapping.Add<VersionTolerantNewDerived>(100);
#else
		mapping.Add<VersionTolerantNewDerived>(100, Witness.GeneratedTypeShapeProvider);
#endif
		this.Serializer = this.Serializer with { DerivedTypeUnions = [mapping] };

		VersionTolerantNewDerived? newerVersionValue = Assert.IsType<VersionTolerantNewDerived>(this.Serializer.Deserialize<VersionTolerantBase>(preservedData, this.TimeoutToken));
		Assert.Equal(1, newerVersionValue.BaseProperty);
		Assert.Equal(2, newerVersionValue.NewProperty);
	}

	[Test]
	public void UnrecognizedAlias_PreservesArrayPayload()
	{
		Sequence<byte> sequence = new();
		MessagePackWriter writer = new(sequence);
		writer.WriteArrayHeader(2);
		writer.Write(100);
		writer.WriteArrayHeader(2);
		writer.Write(1);
		writer.Write(2);
		writer.Flush();

		VersionTolerantArrayBase? value = this.Serializer.Deserialize<VersionTolerantArrayBase>(sequence, this.TimeoutToken);
		Assert.NotNull(value);
		Assert.Equal(1, value.BaseProperty);

		byte[] roundtripped = this.Serializer.Serialize<VersionTolerantArrayBase>(value, this.TimeoutToken);
		MessagePackReader reader = new(roundtripped);
		Assert.Equal(2, reader.ReadArrayHeader());
		Assert.Equal(100, reader.ReadInt32());
		Assert.Equal(2, reader.ReadArrayHeader());
		Assert.Equal(1, reader.ReadInt32());
		Assert.Equal(2, reader.ReadInt32());
	}

	[Test]
	public void UnrecognizedArraySize()
	{
		Sequence<byte> sequence = new();
		MessagePackWriter writer = new(sequence);
		writer.WriteArrayHeader(3);
		writer.Write(100);
		writer.WriteNil();
		writer.WriteNil();
		writer.Flush();

		MessagePackSerializationException ex = Assert.Throws<MessagePackSerializationException>(() => this.Serializer.Deserialize<BaseClass>(sequence, this.TimeoutToken));
		Console.WriteLine(ex.Message);
	}

	[Test]
	public void UnknownDerivedType()
	{
		BaseClass? result = this.Roundtrip<BaseClass>(new UnknownDerived());
		Assert.IsType<BaseClass>(result);
	}

	[Test, MatrixDataSource]
	public void UnknownDerivedType_PrefersClosestMatch(bool runtimeMapping)
	{
		if (runtimeMapping)
		{
			DerivedShapeMapping<BaseClass> mapping = new();
			mapping.Add<DerivedA>(1, Witness.GeneratedTypeShapeProvider);
			mapping.Add<DerivedAA>(2, Witness.GeneratedTypeShapeProvider);
			mapping.Add<DerivedB>(3, Witness.GeneratedTypeShapeProvider);
			this.Serializer = this.Serializer with { DerivedTypeUnions = [mapping] };
		}

		Assert.IsType<DerivedA>(this.Roundtrip<BaseClass>(new DerivedAUnknown()));
		Assert.IsType<DerivedAA>(this.Roundtrip<BaseClass>(new DerivedAAUnknown()));
	}

	[Test, MatrixDataSource]
	public async Task MixedAliasTypes(bool async)
	{
		MixedAliasBase value = new MixedAliasDerivedA();
		ReadOnlySequence<byte> msgpack = async ? await this.AssertRoundtripAsync(value) : this.AssertRoundtrip(value);
		MessagePackReader reader = new(msgpack);
		Assert.Equal(2, reader.ReadArrayHeader());
		Assert.Equal("A", reader.ReadString());

		value = new MixedAliasDerived1();
		msgpack = async ? await this.AssertRoundtripAsync(value) : this.AssertRoundtrip(value);
		reader = new(msgpack);
		Assert.Equal(2, reader.ReadArrayHeader());
		Assert.Equal(10, reader.ReadInt32());
	}

	[Test]
	public void ImpliedAlias()
	{
		ReadOnlySequence<byte> msgpack = this.AssertRoundtrip<ImpliedAliasBase>(new ImpliedAliasDerived());
		MessagePackReader reader = new(msgpack);
		Assert.Equal(2, reader.ReadArrayHeader());
		Assert.Equal(typeof(ImpliedAliasDerived).Name, reader.ReadString());
	}

	[Test]
	public void RecursiveSubTypes()
	{
		// If it were to work, this is how we expect it to work:
		ReadOnlySequence<byte> msgpack = this.AssertRoundtrip<RecursiveBase>(new RecursiveDerivedDerived());
		MessagePackReader reader = new(msgpack);
		Assert.Equal(2, reader.ReadArrayHeader());
		Assert.Equal(1, reader.ReadInt32());
		Assert.Equal(2, reader.ReadArrayHeader());
		Assert.Equal(13, reader.ReadInt32());
	}

	[Test]
	public void RuntimeRegistration_Integers()
	{
		DerivedShapeMapping<DynamicallyRegisteredBase> mapping = new();
#if NET
		mapping.Add<DynamicallyRegisteredDerivedA>(1);
		mapping.Add<DynamicallyRegisteredDerivedB>(2);
#else
		mapping.Add<DynamicallyRegisteredDerivedA>(1, Witness.GeneratedTypeShapeProvider);
		mapping.Add<DynamicallyRegisteredDerivedB>(2, Witness.GeneratedTypeShapeProvider);
#endif
		this.Serializer = this.Serializer with { DerivedTypeUnions = [mapping] };

		this.AssertRoundtrip<DynamicallyRegisteredBase>(new DynamicallyRegisteredBase());
		this.AssertRoundtrip<DynamicallyRegisteredBase>(new DynamicallyRegisteredDerivedA());
		this.AssertRoundtrip<DynamicallyRegisteredBase>(new DynamicallyRegisteredDerivedB());
	}

	[Test]
	public void RuntimeRegistration_Strings()
	{
		DerivedShapeMapping<DynamicallyRegisteredBase> mapping = new();
#if NET
		mapping.Add<DynamicallyRegisteredDerivedA>("A");
		mapping.Add<DynamicallyRegisteredDerivedB>("B");
#else
		mapping.Add<DynamicallyRegisteredDerivedA>("A", Witness.GeneratedTypeShapeProvider);
		mapping.Add<DynamicallyRegisteredDerivedB>("B", Witness.GeneratedTypeShapeProvider);
#endif
		this.Serializer = this.Serializer with { DerivedTypeUnions = [mapping] };

		this.AssertRoundtrip<DynamicallyRegisteredBase>(new DynamicallyRegisteredBase());
		this.AssertRoundtrip<DynamicallyRegisteredBase>(new DynamicallyRegisteredDerivedA());
		this.AssertRoundtrip<DynamicallyRegisteredBase>(new DynamicallyRegisteredDerivedB());
	}

	[Test]
	public void RuntimeRegistration_OverridesStatic()
	{
		DerivedShapeMapping<BaseClass> mapping = new();
		mapping.Add<DerivedB>(1, Witness.GeneratedTypeShapeProvider);
		this.Serializer = this.Serializer with { DerivedTypeUnions = [mapping] };

		// Verify that the base type has just one header.
		ReadOnlySequence<byte> msgpack = this.AssertRoundtrip<BaseClass>(new BaseClass { BaseClassProperty = 5 });
		MessagePackReader reader = new(msgpack);
		Assert.Equal(2, reader.ReadArrayHeader());
		reader.ReadNil();
		Assert.Equal(1, reader.ReadMapHeader());

		// Verify that the header type value is the runtime-specified 1 instead of the static 3.
		msgpack = this.AssertRoundtrip<BaseClass>(new DerivedB(13));
		reader = new(msgpack);
		Assert.Equal(2, reader.ReadArrayHeader());
		Assert.Equal(1, reader.ReadInt32());

		// Verify that statically set subtypes are not recognized if no runtime equivalents are registered.
		Assert.IsType<BaseClass>(this.Roundtrip<BaseClass>(new DerivedA()));
	}

	[Test]
	[Arguments("BCD")]
	[Arguments("DCB")]
	[Arguments("BXCD")]
	[Arguments("BXDC")]
	[Arguments("XBXCD")]
	[Arguments("BXCXD")]
	[Arguments("DXCXB")]
	public void RuntimeRegistration_SelectsMostDerivedRegisteredType(string registrationOrder)
	{
		DerivedShapeMapping<ChainA> mapping = new();
		int unrelatedCount = 0;
		foreach (char c in registrationOrder)
		{
			switch (c)
			{
				case 'B': mapping.Add<ChainB>("B", Witness.GeneratedTypeShapeProvider); break;
				case 'C': mapping.Add<ChainC>("C", Witness.GeneratedTypeShapeProvider); break;
				case 'D': mapping.Add<ChainD>("D", Witness.GeneratedTypeShapeProvider); break;
				case 'X' when unrelatedCount++ == 0: mapping.Add<ChainX>("X", Witness.GeneratedTypeShapeProvider); break;
				case 'X': mapping.Add<ChainX2>("X2", Witness.GeneratedTypeShapeProvider); break;
			}
		}

		this.Serializer = this.Serializer with { DerivedTypeUnions = [mapping] };

		this.AssertChainRoundtrip<ChainA>(new ChainB { A = 1, B = 2 }, "B");
		this.AssertChainRoundtrip<ChainA>(new ChainC { A = 1, B = 2, C = 3 }, "C");
		this.AssertChainRoundtrip<ChainA>(new ChainD { A = 1, B = 2, C = 3, D = 4 }, "D");

		// An unregistered type falls back to its nearest registered base type.
		ChainA? fallback = this.Roundtrip<ChainA>(new ChainE { A = 1, B = 2, C = 3, D = 4, E = 5 });
		Assert.Equal("D", this.ReadChainDiscriminator());
		ChainD fallbackD = Assert.IsType<ChainD>(fallback);
		Assert.Equal(new ChainD { A = 1, B = 2, C = 3, D = 4 }, fallbackD);
	}

	[Test]
	public void AttributeRegistration_SelectsMostDerivedType()
	{
		this.AssertChainRoundtrip<ChainAttributedA>(new ChainAttributedC { A = 1, B = 2, C = 3 }, "C");
		this.AssertChainRoundtrip<ChainAttributedA>(new ChainAttributedD { A = 1, B = 2, C = 3, D = 4 }, "D");
	}

	/// <summary>
	/// Verify that an empty mapping is allowed and produces the schema that allows for sub-types to be added in the future.
	/// </summary>
	[Test]
	public void RuntimeRegistration_EmptyMapping()
	{
		DerivedShapeMapping<DynamicallyRegisteredBase> mapping = new();
		this.Serializer = this.Serializer with { DerivedTypeUnions = [mapping] };
		ReadOnlySequence<byte> msgpack = this.AssertRoundtrip(new DynamicallyRegisteredBase());
		MessagePackReader reader = new(msgpack);
		Assert.Equal(2, reader.ReadArrayHeader());
		reader.ReadNil();
		Assert.Equal(0, reader.ReadMapHeader());
	}

	[Test]
	public void CustomConverter_InvokedAsUnionCase_WhenSetAsRuntimeConverter()
	{
		this.Serializer = this.Serializer with { Converters = [new BaseClassCustomConverter()] };

		this.AssertRoundtrip<BaseClass>(new() { BaseClassProperty = 5 });

		// We expect the derived type data to be preserved because a runtime-specified custom converter
		// on the base type is chosen only after exploring the visitor to discover that there is a union wrapper.
		this.AssertRoundtrip<BaseTypeWithCustomConverterAttribute>(new BaseTypeWithCustomConverterAttributeDerived { BaseClassProperty = 8, DerivedAProperty = 10 });
	}

	[Test]
	public void CustomConverter_InvokedAsUnionCase_WhenSetViaConverterAttribute()
	{
		this.AssertRoundtrip<BaseTypeWithCustomConverterAttribute>(new() { BaseClassProperty = 5 });

		// We expect the derived type data to be preserved because an attribute-specified custom converter
		// on the base type is chosen only after exploring the visitor to discover that there is a union wrapper.
		this.AssertRoundtrip<BaseTypeWithCustomConverterAttribute>(new BaseTypeWithCustomConverterAttributeDerived { BaseClassProperty = 8, DerivedAProperty = 10 });
	}

	[Test]
	public void CustomConverter_InvokedAsUnionCase_WhenSetViaConverterAttributeOnMember()
	{
		this.AssertRoundtrip<HasUnionMemberWithMemberAttribute>(new() { Value = new BaseClass { BaseClassProperty = 5 } });

		// In the case of a MessagePackConverter attribute on a property,
		// where DerivedTypeShapeAttribute cannot be seen, we expect that the most likely expectation
		// for the user is that the converter apply all the time for all union cases,
		// in which case, the custom converter we specify is in full control without the union wrapper.
		HasUnionMemberWithMemberAttribute? deserialized = this.Roundtrip<HasUnionMemberWithMemberAttribute>(new() { Value = new DerivedA { BaseClassProperty = 8, DerivedAProperty = 10 } });
		Assert.Equal(new HasUnionMemberWithMemberAttribute { Value = new BaseClass { BaseClassProperty = 8 } }, deserialized);
	}

	[Test]
	public void DisableAttributeUnionAtRuntime()
	{
		this.Serializer = this.Serializer with
		{
			DerivedTypeUnions = [DerivedTypeUnion.CreateDisabled(typeof(BaseClass))],
		};

		this.AssertRoundtrip(new BaseClass { BaseClassProperty = 5 });

		// Assert that no union wrapper was added.
		MessagePackReader reader = new(this.lastRoundtrippedMsgpack);
		Assert.Equal(1, reader.ReadMapHeader());
		Assert.Equal(nameof(BaseClass.BaseClassProperty), reader.ReadString());
	}

	[Test, MatrixDataSource]
	public async Task UseDiscriminatorObjects_BaseType(bool async)
	{
		this.Serializer = this.Serializer with { UseDiscriminatorObjects = true };
		BaseClass value = new() { BaseClassProperty = 5 };
		ReadOnlySequence<byte> msgpack = async ? await this.AssertRoundtripAsync(value) : this.AssertRoundtrip(value);

		// Assert that it's serialized as an object with a single property (discriminator)
		MessagePackReader reader = new(msgpack);
		Assert.Equal(1, reader.ReadMapHeader());
		reader.ReadNil(); // The key for base type is nil
		Assert.Equal(1, reader.ReadMapHeader());
		Assert.Equal(nameof(BaseClass.BaseClassProperty), reader.ReadString());
	}

	[Test, MatrixDataSource]
	public async Task UseDiscriminatorObjects_DerivedType(bool async)
	{
		this.Serializer = this.Serializer with { UseDiscriminatorObjects = true };
		var value = new DerivedA { BaseClassProperty = 5, DerivedAProperty = 6 };
		ReadOnlySequence<byte> msgpack = async ? await this.AssertRoundtripAsync<BaseClass>(value) : this.AssertRoundtrip<BaseClass>(value);

		// Assert that it's serialized as an object with discriminator as property name
		MessagePackReader reader = new(msgpack);
		Assert.Equal(1, reader.ReadMapHeader());
		Assert.Equal(1, reader.ReadInt32()); // The discriminator tag for DerivedA
		Assert.Equal(2, reader.ReadMapHeader());
		Assert.Equal(nameof(DerivedA.DerivedAProperty), reader.ReadString());
		Assert.Equal(6, reader.ReadInt32());
		Assert.Equal(nameof(BaseClass.BaseClassProperty), reader.ReadString());
		Assert.Equal(5, reader.ReadInt32());
	}

	[Test]
	public void UseDiscriminatorObjects_StringDiscriminator()
	{
		this.Serializer = this.Serializer with { UseDiscriminatorObjects = true };

		DerivedShapeMapping<DynamicallyRegisteredBase> mapping = new();
#if NET
		mapping.Add<DynamicallyRegisteredDerivedA>("A");
		mapping.Add<DynamicallyRegisteredDerivedB>("B");
#else
		mapping.Add<DynamicallyRegisteredDerivedA>("A", Witness.GeneratedTypeShapeProvider);
		mapping.Add<DynamicallyRegisteredDerivedB>("B", Witness.GeneratedTypeShapeProvider);
#endif
		this.Serializer = this.Serializer with { DerivedTypeUnions = [mapping] };

		ReadOnlySequence<byte> msgpack = this.AssertRoundtrip<DynamicallyRegisteredBase>(new DynamicallyRegisteredDerivedA());

		// Assert that it's serialized as an object with string discriminator
		MessagePackReader reader = new(msgpack);
		Assert.Equal(1, reader.ReadMapHeader());
		Assert.Equal("A", reader.ReadString()); // String discriminator
		Assert.Equal(0, reader.ReadMapHeader()); // DerivedA has no properties
	}

	[Test]
	public void UseDiscriminatorObjects_IntegerDiscriminator()
	{
		this.Serializer = this.Serializer with { UseDiscriminatorObjects = true };

		DerivedShapeMapping<DynamicallyRegisteredBase> mapping = new();
#if NET
		mapping.Add<DynamicallyRegisteredDerivedA>(1);
		mapping.Add<DynamicallyRegisteredDerivedB>(2);
#else
		mapping.Add<DynamicallyRegisteredDerivedA>(1, Witness.GeneratedTypeShapeProvider);
		mapping.Add<DynamicallyRegisteredDerivedB>(2, Witness.GeneratedTypeShapeProvider);
#endif
		this.Serializer = this.Serializer with { DerivedTypeUnions = [mapping] };

		ReadOnlySequence<byte> msgpack = this.AssertRoundtrip<DynamicallyRegisteredBase>(new DynamicallyRegisteredDerivedA());

		// Assert that it's serialized as an object with integer discriminator
		MessagePackReader reader = new(msgpack);
		Assert.Equal(1, reader.ReadMapHeader());
		Assert.Equal(1, reader.ReadInt32()); // Integer discriminator
		Assert.Equal(0, reader.ReadMapHeader()); // DerivedA has no properties
	}

	[Test]
	public void UseDiscriminatorObjects_Null()
	{
		this.Serializer = this.Serializer with { UseDiscriminatorObjects = true };
		this.AssertRoundtrip<BaseClass>(null);

		MessagePackReader reader = new(this.lastRoundtrippedMsgpack);
		Assert.True(reader.TryReadNil());
	}

	[Test]
	public void UseDiscriminatorObjects_MatchesExpectedFormat()
	{
		// Test the exact format from the issue: {"A":{"a":1}}
		this.Serializer = this.Serializer with { UseDiscriminatorObjects = true };

		DerivedShapeMapping<DynamicallyRegisteredBase> mapping = new();
#if NET
		mapping.Add<DynamicallyRegisteredDerivedA>("A");
#else
		mapping.Add<DynamicallyRegisteredDerivedA>("A", Witness.GeneratedTypeShapeProvider);
#endif
		this.Serializer = this.Serializer with { DerivedTypeUnions = [mapping] };

		byte[] msgpack = this.Serializer.Serialize<DynamicallyRegisteredBase>(new DynamicallyRegisteredDerivedA(), this.TimeoutToken);
		string json = this.Serializer.ConvertToJson(msgpack);
		Console.WriteLine(json);

		// The format should be {"A":{}} (with no properties in DerivedA)
		Assert.Contains("\"A\"", json);
	}

	[Test]
	public void MarshalerWithDerivedTypes_BaseOnly()
	{
		// Test that base type with marshaler can round-trip
		MarshaledBaseType original = new(42, "base");
		MarshaledBaseType? deserialized = this.Roundtrip(original);
		Assert.NotNull(deserialized);
		Assert.Equal(original.Value, deserialized.Value);
		Assert.Equal(original.Name, deserialized.Name);
	}

	[Test]
	public void MarshalerWithDerivedTypes_DerivedOnly()
	{
		// Test that derived type with its own marshaler can round-trip
		MarshaledDerivedType original = new(99, "derived", 3.14);
		MarshaledDerivedType? deserialized = this.Roundtrip(original);
		Assert.NotNull(deserialized);
		Assert.Equal(original.Value, deserialized.Value);
		Assert.Equal(original.Name, deserialized.Name);
		Assert.Equal(original.ExtraProperty, deserialized.ExtraProperty);
	}

	[Test]
	public void MarshalerWithDerivedTypes_DerivedTypeAsBaseType()
	{
		// Test serializing a derived type through a base type reference
		// This documents current behavior: when a type has a marshaler AND DerivedTypeShapeAttribute,
		// the marshaler takes precedence and the union discriminator is NOT added
		MarshaledDerivedType derived = new(99, "derived", 3.14);

		// Roundtrip as base type - this should use the marshaler, which has no derived type attributes.
		MarshaledBaseType? deserialized = this.Roundtrip<MarshaledBaseType>(derived);

		// With the current behavior, the marshaler converts derived to base marshaled data
		// So the result is a base type instance, not a derived type.
		Assert.NotNull(deserialized);
		Assert.IsType<MarshaledBaseType>(deserialized);
		Assert.Equal(derived.Value, deserialized.Value);
		Assert.Equal(derived.Name, deserialized.Name);
	}

	[Test]
	public void MarshalerWithDerivedTypes_DerivedTypeAsBaseType_KeepsDerived()
	{
		// Test serializing a derived type through a base type reference
		// This verifies behavior when a type uses both a marshaler and DerivedTypeShapeAttribute,
		// where the surrogate includes a union discriminator so derived type information is preserved.
		MarshaledDerivedType2 derived = new(99, "derived", 3.14);

		// Roundtrip as base type - this should use the marshaler, which ultimately preserves the derived type via the surrogate.
		MarshaledBaseType2? deserialized = this.Roundtrip<MarshaledBaseType2>(derived);

		// With this configuration, the marshaled data retains the union discriminator for the derived type,
		// so the result is a derived type instance, not just the base type.
		Assert.NotNull(deserialized);
		MarshaledDerivedType2 back = Assert.IsType<MarshaledDerivedType2>(deserialized);
		Assert.Equal(derived.Value, back.Value);
		Assert.Equal(derived.Name, back.Name);
		Assert.Equal(derived.ExtraProperty, back.ExtraProperty);
	}

	private void AssertChainRoundtrip<TBase>(TBase value, string expectedDiscriminator)
#if NET
		where TBase : IShapeable<TBase>
#endif
	{
		// Record equality includes the runtime type, so this also verifies the deserialized type.
		this.AssertRoundtrip(value);
		Assert.Equal(expectedDiscriminator, this.ReadChainDiscriminator());
	}

	private string? ReadChainDiscriminator()
	{
		MessagePackReader reader = new(this.lastRoundtrippedMsgpack);
		Assert.Equal(2, reader.ReadArrayHeader());
		return reader.ReadString();
	}

	[GenerateShapeFor<DerivedGeneric<int>>]
	internal partial class Witness;

	[GenerateShape]
	[DerivedTypeShape(typeof(BaseTypeExplicitBase), Name = "Me", Tag = 3)]
	internal partial class BaseTypeExplicitBase;

	[GenerateShape]
	[DerivedTypeShape(typeof(DerivedA), Tag = 1)]
	[DerivedTypeShape(typeof(DerivedAA), Tag = 2)]
	[DerivedTypeShape(typeof(DerivedB), Tag = 3)]
	[DerivedTypeShape(typeof(EnumerableDerived), Tag = 4)]
	[DerivedTypeShape(typeof(DerivedGeneric<int>), Tag = 5)]
	public partial record BaseClass
	{
		public int BaseClassProperty { get; set; }
	}

	[GenerateShape]
	public partial record DerivedA() : BaseClass
	{
		public int DerivedAProperty { get; set; }
	}

	public record DerivedAA : DerivedA
	{
	}

	public record DerivedAUnknown : DerivedA;

	public record DerivedAAUnknown : DerivedAA;

	public record DerivedB(int DerivedBProperty) : BaseClass
	{
	}

	public record EnumerableDerived(int Count) : BaseClass, IEnumerable<int>
	{
		public IEnumerator<int> GetEnumerator() => Enumerable.Range(0, this.Count).GetEnumerator();

		System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => this.GetEnumerator();
	}

	public record DerivedGeneric<T>(T Value) : BaseClass
	{
	}

	public record UnknownDerived : BaseClass;

	[GenerateShape]
	[DerivedTypeShape(typeof(VersionTolerantKnownDerived), Tag = 1)]
	public partial class VersionTolerantBase
	{
		public int BaseProperty { get; set; }

		[PropertyShape]
		private UnusedDataPacket? UnusedData { get; set; }
	}

	[GenerateShape]
	public partial class VersionTolerantKnownDerived : VersionTolerantBase;

	[GenerateShape]
	public partial class VersionTolerantNewDerived : VersionTolerantBase
	{
		public int NewProperty { get; set; }
	}

	[GenerateShape]
	[DerivedTypeShape(typeof(VersionTolerantArrayKnownDerived), Tag = 1)]
	public partial class VersionTolerantArrayBase
	{
		[Key(0)]
		public int BaseProperty { get; set; }

		[PropertyShape]
		private UnusedDataPacket? UnusedData { get; set; }
	}

	[GenerateShape]
	public partial class VersionTolerantArrayKnownDerived : VersionTolerantArrayBase;

	[GenerateShape]
	[DerivedTypeShape(typeof(MixedAliasDerivedA), Name = "A")]
	[DerivedTypeShape(typeof(MixedAliasDerived1), Tag = 10)]
	public partial record MixedAliasBase;

	public record MixedAliasDerivedA : MixedAliasBase;

	public record MixedAliasDerived1 : MixedAliasBase;

	[GenerateShape]
	[DerivedTypeShape(typeof(ImpliedAliasDerived))]
	public partial record ImpliedAliasBase;

	public record ImpliedAliasDerived : ImpliedAliasBase;

	[GenerateShape]
	public partial record DynamicallyRegisteredBase;

	[GenerateShape]
	public partial record DynamicallyRegisteredDerivedA : DynamicallyRegisteredBase;

	[GenerateShape]
	public partial record DynamicallyRegisteredDerivedB : DynamicallyRegisteredBase;

	[GenerateShape]
	[DerivedTypeShape(typeof(RecursiveDerived), Tag = 1)]
	public partial record RecursiveBase;

	[DerivedTypeShape(typeof(RecursiveDerivedDerived), Tag = 13)]
	public partial record RecursiveDerived : RecursiveBase;

	public record RecursiveDerivedDerived : RecursiveDerived;

	[GenerateShape]
	[DerivedTypeShape(typeof(BaseTypeWithCustomConverterAttributeDerived), Tag = 1)]
	[MessagePackConverter(typeof(BaseClassWithAttributeCustomConverter))]
	public partial record BaseTypeWithCustomConverterAttribute
	{
		public int BaseClassProperty { get; init; }
	}

	[GenerateShape]
	public partial record BaseTypeWithCustomConverterAttributeDerived : BaseTypeWithCustomConverterAttribute
	{
		public int DerivedAProperty { get; init; }
	}

	[GenerateShape]
	public partial record HasUnionMemberWithMemberAttribute
	{
		[MessagePackConverter(typeof(BaseClassCustomConverter))]
		public BaseClass? Value { get; set; }
	}

	internal class BaseClassWithAttributeCustomConverter : MessagePackConverter<BaseTypeWithCustomConverterAttribute>
	{
		public override BaseTypeWithCustomConverterAttribute? Read(ref MessagePackReader reader, SerializationContext context)
		{
			if (reader.TryReadNil())
			{
				return null;
			}

			int arrayLength = reader.ReadArrayHeader();
			if (arrayLength != 1)
			{
				throw new MessagePackSerializationException($"Expected array of length 1, but got {arrayLength}.");
			}

			int propertyValue = reader.ReadInt32();
			return new BaseTypeWithCustomConverterAttribute { BaseClassProperty = propertyValue };
		}

		public override void Write(ref MessagePackWriter writer, in BaseTypeWithCustomConverterAttribute? value, SerializationContext context)
		{
			if (value is null)
			{
				writer.WriteNil();
				return;
			}

			writer.WriteArrayHeader(1);
			writer.Write(value.BaseClassProperty);
		}
	}

	internal class BaseClassCustomConverter : MessagePackConverter<BaseClass>
	{
		public override BaseClass? Read(ref MessagePackReader reader, SerializationContext context)
		{
			if (reader.TryReadNil())
			{
				return null;
			}

			int arrayLength = reader.ReadArrayHeader();
			if (arrayLength != 1)
			{
				throw new MessagePackSerializationException($"Expected array of length 1, but got {arrayLength}.");
			}

			int propertyValue = reader.ReadInt32();
			return new BaseClass { BaseClassProperty = propertyValue };
		}

		public override void Write(ref MessagePackWriter writer, in BaseClass? value, SerializationContext context)
		{
			if (value is null)
			{
				writer.WriteNil();
				return;
			}

			writer.WriteArrayHeader(1);
			writer.Write(value.BaseClassProperty);
		}
	}

	// Types for testing TypeShapeAttribute.Marshaler with DerivedTypeShapeAttribute
	[GenerateShape]
	[TypeShape(Marshaler = typeof(MarshaledBaseTypeMarshaler))]
	[DerivedTypeShape(typeof(MarshaledDerivedType), Tag = 1)]
	internal partial class MarshaledBaseType
	{
		private readonly int value;
		private readonly string name;

		public MarshaledBaseType(int value, string name)
		{
			this.value = value;
			this.name = name;
		}

		public int Value => this.value;

		public string Name => this.name;

		internal record struct MarshaledData(int Value, string Name);

		internal class MarshaledBaseTypeMarshaler : IMarshaler<MarshaledBaseType, MarshaledData?>
		{
			public MarshaledData? Marshal(MarshaledBaseType? value)
				=> value is null ? null : new(value.value, value.name);

			public MarshaledBaseType? Unmarshal(MarshaledData? surrogate)
				=> surrogate.HasValue ? new MarshaledBaseType(surrogate.Value.Value, surrogate.Value.Name) : null;
		}
	}

	[GenerateShape]
	[TypeShape(Marshaler = typeof(MarshaledDerivedTypeMarshaler))]
	internal partial class MarshaledDerivedType : MarshaledBaseType
	{
		private readonly double extraProperty;

		public MarshaledDerivedType(int value, string name, double extraProperty)
			: base(value, name)
		{
			this.extraProperty = extraProperty;
		}

		public double ExtraProperty => this.extraProperty;

		internal record struct MarshaledDerivedData(int Value, string Name, double ExtraProperty);

		internal class MarshaledDerivedTypeMarshaler : IMarshaler<MarshaledDerivedType, MarshaledDerivedData?>
		{
			public MarshaledDerivedData? Marshal(MarshaledDerivedType? value)
				=> value is null ? null : new(value.Value, value.Name, value.extraProperty);

			public MarshaledDerivedType? Unmarshal(MarshaledDerivedData? surrogate)
				=> surrogate.HasValue ? new MarshaledDerivedType(surrogate.Value.Value, surrogate.Value.Name, surrogate.Value.ExtraProperty) : null;
		}
	}

	// Types for testing TypeShapeAttribute.Marshaler with DerivedTypeShapeAttribute
	[GenerateShape]
	[TypeShape(Marshaler = typeof(MarshaledBaseType2Marshaler))]
	internal partial class MarshaledBaseType2
	{
		private readonly int value;
		private readonly string name;

		public MarshaledBaseType2(int value, string name)
		{
			this.value = value;
			this.name = name;
		}

		public int Value => this.value;

		public string Name => this.name;

		[DerivedTypeShape(typeof(MarshaledDerivedType2.MarshaledDerivedData), Tag = 1)]
		internal record class MarshaledData(int Value, string Name);

		internal class MarshaledBaseType2Marshaler : IMarshaler<MarshaledBaseType2, MarshaledData?>
		{
			public MarshaledData? Marshal(MarshaledBaseType2? value)
			  => value switch
			  {
				  null => null,
				  MarshaledDerivedType2 d => MarshaledDerivedType2.MarshaledDerivedType2Marshaler.Instance.Marshal(d),
				  _ => new MarshaledData(value.Value, value.Name),
			  };

			public MarshaledBaseType2? Unmarshal(MarshaledData? surrogate)
				=> surrogate switch
				{
					null => null,
					MarshaledDerivedType2.MarshaledDerivedData d => MarshaledDerivedType2.MarshaledDerivedType2Marshaler.Instance.Unmarshal(d),
					_ => new MarshaledBaseType2(surrogate.Value, surrogate.Name),
				};
		}
	}

	[TypeShape(Marshaler = typeof(MarshaledDerivedType2Marshaler))]
	internal partial class MarshaledDerivedType2 : MarshaledBaseType2
	{
		private readonly double extraProperty;

		public MarshaledDerivedType2(int value, string name, double extraProperty)
			: base(value, name)
		{
			this.extraProperty = extraProperty;
		}

		public double ExtraProperty => this.extraProperty;

		internal record class MarshaledDerivedData(int Value, string Name, double ExtraProperty) : MarshaledData(Value, Name);

		internal class MarshaledDerivedType2Marshaler : IMarshaler<MarshaledDerivedType2, MarshaledDerivedData?>
		{
			internal static readonly MarshaledDerivedType2Marshaler Instance = new();

			public MarshaledDerivedData? Marshal(MarshaledDerivedType2? value)
				=> value is null ? null : new(value.Value, value.Name, value.extraProperty);

			public MarshaledDerivedType2? Unmarshal(MarshaledDerivedData? surrogate)
				=> surrogate is null ? null : new MarshaledDerivedType2(surrogate.Value, surrogate.Name, surrogate.ExtraProperty);
		}
	}

	[GenerateShape]
	public partial record ChainA
	{
		public int A { get; set; }
	}

	[GenerateShape]
	public partial record ChainB : ChainA
	{
		public int B { get; set; }
	}

	[GenerateShape]
	public partial record ChainC : ChainB
	{
		public int C { get; set; }
	}

	[GenerateShape]
	public partial record ChainD : ChainC
	{
		public int D { get; set; }
	}

	public record ChainE : ChainD
	{
		public int E { get; set; }
	}

	[GenerateShape]
	public partial record ChainX : ChainA;

	[GenerateShape]
	public partial record ChainX2 : ChainA;

	[GenerateShape]
	[DerivedTypeShape(typeof(ChainAttributedB), Name = "B")]
	[DerivedTypeShape(typeof(ChainAttributedX), Name = "X")]
	[DerivedTypeShape(typeof(ChainAttributedC), Name = "C")]
	[DerivedTypeShape(typeof(ChainAttributedD), Name = "D")]
	public partial record ChainAttributedA
	{
		public int A { get; set; }
	}

	public record ChainAttributedB : ChainAttributedA
	{
		public int B { get; set; }
	}

	public record ChainAttributedC : ChainAttributedB
	{
		public int C { get; set; }
	}

	public record ChainAttributedD : ChainAttributedC
	{
		public int D { get; set; }
	}

	public record ChainAttributedX : ChainAttributedA;
}
