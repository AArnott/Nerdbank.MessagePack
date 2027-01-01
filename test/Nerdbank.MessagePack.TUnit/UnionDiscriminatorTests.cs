// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

#pragma warning disable SA1201 // Nested fixtures stay with the tests that use them.
#pragma warning disable DuckTyping // The duck-typed case exercises the map writer's property check.

public partial class UnionDiscriminatorTests : MessagePackSerializerTestBase
{
	[Test]
	public void Member_IsWrittenFirst_OptionalOnRead_AndCheckedWhenPresent()
	{
		KindFirst? value = this.Roundtrip(new KindFirst { Uri = "file:///a.cs" });
		Assert.Equal("file:///a.cs", value!.Uri);
		Assert.Equal("""{"Kind":"create","Uri":"file:///a.cs"}""", this.Json());

		KindFirst? missing = this.Read<KindFirst>(this.Map(("Uri", "file:///a.cs")));
		Assert.Equal("file:///a.cs", missing!.Uri);
		Assert.Equal("create", missing.Kind);

		KindFirst? reordered = this.Read<KindFirst>(this.Map(("Uri", "file:///a.cs"), ("Kind", "create")));
		Assert.Equal("file:///a.cs", reordered!.Uri);

		MessagePackSerializationException mismatch = Assert.Throws<MessagePackSerializationException>(() => this.Read<KindFirst>(this.Map(("Kind", "delete"), ("Uri", "file:///a.cs"))));
		Assert.Equal(MessagePackSerializationException.ErrorCode.DiscriminatorMismatch, mismatch.Code);

		MessagePackSerializationException duplicate = Assert.Throws<MessagePackSerializationException>(() => this.Read<KindFirst>(this.Map(("Kind", "create"), ("Kind", "create"))));
		Assert.Equal(MessagePackSerializationException.ErrorCode.DoublePropertyAssignment, duplicate.Code);

		MessagePackSerializationException nil = Assert.Throws<MessagePackSerializationException>(() => this.Read<KindFirst>(this.MapWithNil("Kind")));
		Assert.Equal(MessagePackSerializationException.ErrorCode.DiscriminatorMismatch, nil.Code);
	}

	[Test]
	public void TypeLevelName_IsNotRenamed()
	{
		this.Serializer = this.Serializer with { PropertyNamingPolicy = MessagePackNamingPolicy.CamelCase };
		TypeLevel? value = this.Roundtrip(new TypeLevel { Uri = "file:///a.cs" });
		Assert.Equal("file:///a.cs", value!.Uri);
		Assert.Equal("""{"Kind":"create","uri":"file:///a.cs"}""", this.Json());
	}

	[Test]
	public void BoolIntAndEnum_RoundTripByNumberAndName()
	{
		Assert.Equal("a", this.Roundtrip(new BoolCase { Name = "a" })!.Name);
		Assert.Equal("""{"Flag":false,"Name":"a"}""", this.Json());
		Assert.Equal(0, this.Roundtrip(new IntCase())!.Code);
		Assert.Equal("""{"Code":0}""", this.Json());
		Assert.Equal(Color.Red, this.Roundtrip(new EnumNumber())!.Color);
		Assert.Equal("""{"Color":1}""", this.Json());

		MessagePackSerializer named = new() { SerializeEnumValuesByName = true };
		byte[] msgpack = named.Serialize(new EnumNumber(), this.Shape<EnumNumber>());
		Assert.Equal("""{"Color":"Red"}""", named.ConvertToJson(msgpack));
		MessagePackReader reader = new(msgpack);
		Assert.Equal(Color.Red, named.Deserialize(ref reader, this.Shape<EnumNumber>())!.Color);
		byte[] mismatchBytes = this.Map(("Color", "Blue"));
		MessagePackSerializationException mismatch = Assert.Throws<MessagePackSerializationException>(() =>
		{
			MessagePackReader mismatchReader = new(mismatchBytes);
			return named.Deserialize(ref mismatchReader, this.Shape<EnumNumber>());
		});
		Assert.Equal(MessagePackSerializationException.ErrorCode.DiscriminatorMismatch, mismatch.Code);
	}

	[Test]
	public void DefaultOmission_StillWritesTheDiscriminator()
	{
		this.Serializer = this.Serializer with { SerializeDefaultValues = SerializeDefaultValuesPolicy.Never };
		this.Roundtrip(new IntCase());
		Assert.Equal("""{"Code":0}""", this.Json());
		this.Roundtrip(new BoolCase { Name = "a" });
		Assert.Equal("""{"Flag":false,"Name":"a"}""", this.Json());
	}

	[Test]
	public void ConstField_IsOmittedBecauseTheShapeExcludesIt()
	{
		this.Roundtrip(new ConstFieldCase { Uri = "file:///a.cs" });
		Assert.Equal("""{"Uri":"file:///a.cs"}""", this.Json());
	}

	[Test]
	public void PropertyShapeName_IsTheSerializedName()
	{
		this.Roundtrip(new Renamed { Uri = "file:///a.cs" });
		Assert.Equal("""{"op":"create","Uri":"file:///a.cs"}""", this.Json());
	}

	[Test]
	public async Task AsyncRoundTrip_PreservesTheDiscriminator()
	{
		KindFirst? value = await this.RoundtripAsync(new KindFirst { Uri = "file:///a.cs" });
		Assert.Equal("file:///a.cs", value!.Uri);
		Assert.Equal("""{"Kind":"create","Uri":"file:///a.cs"}""", this.Json());
	}

	[Test]
	public void Union_WritesTagThenDiscriminator()
	{
		this.Roundtrip<FileChange>(new CreateCase("file:///a.cs"));
		Assert.Equal("""["CreateCase",{"Kind":"create","Uri":"file:///a.cs"}]""", this.Json());
		this.Roundtrip<FileChange>(new EditCase("file:///a.cs"));
		Assert.Equal("""["EditCase",{"Uri":"file:///a.cs"}]""", this.Json());
	}

	[Test]
	public void Schema_ListsDiscriminatorAsOptionalConst()
	{
		JsonObject schema = ObjectSchema(this.Serializer.GetJsonSchema(this.Shape<KindFirst>()));
		Assert.Equal("\"create\"", schema["properties"]!["Kind"]!["const"]!.ToJsonString());
		Assert.Null(schema["required"]);

		JsonObject draft4 = ObjectSchema(this.Serializer.GetJsonSchema(this.Shape<KindFirst>(), new JsonSchemaOptions { Dialect = JsonSchemaDialect.Draft4 }));
		Assert.Equal("[\"create\"]", draft4["properties"]!["Kind"]!["enum"]!.ToJsonString());
		Assert.Null(draft4["const"]);

		JsonObject union = this.Serializer.GetJsonSchema(this.Shape<FileChange>());
		Assert.Contains("\"const\":\"create\"", union.ToJsonString(), StringComparison.Ordinal);

		JsonObject keyed = ObjectSchema(this.Serializer.GetJsonSchema(this.Shape<KeyedCreate>()));
		Assert.Equal("\"create\"", keyed["properties"]!["0"]!["const"]!.ToJsonString());
		Assert.Equal("\"create\"", keyed["prefixItems"]![0]!["const"]!.ToJsonString());
		Assert.Null(keyed["required"]);
		Assert.Null(keyed["minItems"]);
	}

	[Test]
	public void KeyedDiscriminator_SelectsArrayLayoutWhenItIsTheOnlyMember()
	{
		KeyedOnly? value = this.Roundtrip(new KeyedOnly());
		Assert.Equal("create", value!.Kind);
		Assert.Equal("""["create"]""", this.Json());

		JsonObject schema = ObjectSchema(this.Serializer.GetJsonSchema(this.Shape<KeyedOnly>()));
		Assert.Equal("\"create\"", schema["prefixItems"]![0]!["const"]!.ToJsonString());

		MessagePackSerializationException mapOnly = Assert.Throws<MessagePackSerializationException>(() => this.Serializer.Serialize(new MapOnlyKeyed(), this.Shape<MapOnlyKeyed>()));
		NotSupportedException mapOnlyInner = Assert.IsType<NotSupportedException>(mapOnly.GetBaseException());
		Assert.Contains("ObjectEncoding.Array", mapOnlyInner.Message);
	}

	[Test]
	public void KeyedLayout_WritesAndChecksTheIndex()
	{
		KeyedCreate? value = this.Roundtrip(new KeyedCreate { Uri = "file:///a.cs" });
		Assert.Equal("file:///a.cs", value!.Uri);
		Assert.Equal("""["create","file:///a.cs"]""", this.Json());

		KeyedLater? later = this.Roundtrip(new KeyedLater("file:///a.cs"));
		Assert.Equal("file:///a.cs", later!.Uri);
		Assert.Equal("""["file:///a.cs","create"]""", this.Json());

		KeyedLater? absent = this.Read<KeyedLater>(this.Array("file:///a.cs"));
		Assert.Equal("file:///a.cs", absent!.Uri);
		Assert.Equal("create", absent.Kind);

		MessagePackSerializationException mismatch = Assert.Throws<MessagePackSerializationException>(() => this.Read<KeyedLater>(this.Array("file:///a.cs", "delete")));
		Assert.Equal(MessagePackSerializationException.ErrorCode.DiscriminatorMismatch, mismatch.Code);

		KeyedLater? fromMap = this.Read<KeyedLater>(this.IntMap((0, "file:///a.cs"), (1, "create")));
		Assert.Equal("file:///a.cs", fromMap!.Uri);
	}

	[Test]
	public void InvalidDeclarations_FailWhenTheConverterIsBuilt()
	{
		this.AssertNotSupported<GetterMismatch>("instead of");
		this.AssertNotSupported<SetterCase>("setter");
		this.AssertNotSupported<TwoDiscriminators>("more than one");
		this.AssertNotSupported<MixedNames>("same discriminator name");
		this.AssertNotSupported<DuplicateValues>("more than one case");
		this.AssertNotSupported<NameCollision>("already has a property");
		this.AssertNotSupported<NullConstant>("null");
		this.AssertNotSupported<MissingKey>("must have Key");
		this.AssertNotSupported<TypeLevelKeyed>("must be a member");
		this.AssertNotSupported<DifferentIndexes>("same index");
		this.AssertNotSupported<TypeAndMember>("both a type-level");
		this.AssertNotSupported<TypeLevelNameless>("without a property name");
		this.AssertNotSupported<SameKeyedValue>("same value");
		this.AssertNotSupported<TypeLevelDouble>("not a string");
		this.AssertNotSupported<NamedMember>("does not take a property name");
		this.AssertNotSupported<DoubleMember>("unsupported type");
		this.AssertNotSupported<AbstractWithoutValue>("must include its constant");
		this.AssertNotSupported<ThrowingGetter>("must be a constant");
		this.AssertNotSupported<StringOnInt>("is not a");
		this.AssertNotSupported<KeyedList>("must be a member");
		this.AssertNotSupported<KeyedFromConstructor>("must be a member");

		ComputedKey? computed = this.Roundtrip(new ComputedKey { Uri = "file:///a.cs" });
		Assert.Equal("file:///a.cs", computed!.Uri);
		Assert.Equal("""{"Kind":"create","Uri":"file:///a.cs"}""", this.Json());
	}

	[Test]
	public void TypeLevelScalars_WriteAndReadWithoutAMemberConverter()
	{
		TypeLevelBool? flag = this.Roundtrip(new TypeLevelBool { Uri = "file:///a.cs" });
		Assert.Equal("file:///a.cs", flag!.Uri);
		Assert.Contains("true", this.Json(), StringComparison.Ordinal);

		TypeLevelInt? number = this.Roundtrip(new TypeLevelInt { Uri = "file:///a.cs" });
		Assert.Equal("file:///a.cs", number!.Uri);
		Assert.Contains("3", this.Json(), StringComparison.Ordinal);
	}

	[Test]
	public void DifferentEncodingsOfTheSameScalar_AreTheSameValue()
	{
		this.AssertNotSupported<WideOrNarrow>("more than one case");
	}

	[Test]
	public void ConcreteBase_MustShareTheDiscriminatorName()
	{
		this.AssertNotSupported<ConcreteNamedBase>("same discriminator name");
	}

	[Test]
	public void ConcreteBase_SharedName_RoundTrips()
	{
		ConcreteSharedBase? value = this.Roundtrip<ConcreteSharedBase>(new EditDerived { Uri = "file:///a.cs" });
		Assert.Equal("file:///a.cs", value!.Uri);
		Assert.IsType<EditDerived>(value);
	}

	[Test]
	public void RuntimeMapping_IncludesTheConcreteBase()
	{
		DerivedShapeMapping<RuntimeNamedBase> mapping = new();
		mapping.Add(1, this.Shape<RuntimeActionDerived>());
		MessagePackSerializer serializer = this.Serializer with { DerivedTypeUnions = [mapping] };
		Exception error = Assert.ThrowsAny<Exception>(() => serializer.GetJsonSchema(this.Shape<RuntimeNamedBase>()));
		NotSupportedException? notSupported = error as NotSupportedException ?? error.InnerException as NotSupportedException;
		Assert.IsType<NotSupportedException>(notSupported);
		Assert.Contains("same discriminator name", notSupported.Message, StringComparison.OrdinalIgnoreCase);
	}

	[Test]
	public void IgnoredMemberDiscriminator_DoesNotConflict()
	{
		IgnoredMemberDiscriminator? value = this.Roundtrip(new IgnoredMemberDiscriminator { Uri = "file:///a.cs" });
		Assert.Equal("file:///a.cs", value!.Uri);
		Assert.DoesNotContain("Other", this.Json(), StringComparison.Ordinal);
	}

	[Test]
	public void RenamedConstructorParameter_IsNotTheDiscriminator()
	{
		RenamedParameter? value = this.Roundtrip(new RenamedParameter("body"));
		Assert.Equal("body", value!.Payload);
		Assert.Equal("create", value.Kind);
	}

	[Test]
	public void ParameterRenamedToTheDiscriminator_IsRejected()
	{
		this.AssertNotSupported<BoundByShapeName>("constructor parameter");
	}

	[Test]
	public void SameIndex_DistinctValues_AreAccepted()
	{
		this.Roundtrip<IndexedChange>(new IndexedCreate("file:///a.cs"));
		Assert.Equal("""["IndexedCreate",["create","file:///a.cs"]]""", this.Json());
	}

	[Test]
	public void UnsignedValue_SurvivesSchemaAndRoundTrip()
	{
		Assert.Equal(ulong.MaxValue, this.Roundtrip(new UnsignedCase())!.Code);
		JsonObject schema = ObjectSchema(this.Serializer.GetJsonSchema(this.Shape<UnsignedCase>()));
		Assert.Equal("18446744073709551615", schema["properties"]!["Code"]!["const"]!.ToJsonString());
	}

	[Test]
	public void UnsignedEnum_AboveInt64_BuildsAndRoundTrips()
	{
		HugeKind? value = this.Roundtrip(new HugeKind { Name = "a" });
		Assert.Equal("a", value!.Name);
		Assert.Contains("18446744073709551615", this.Json(), StringComparison.Ordinal);
		JsonObject schema = ObjectSchema(this.Serializer.GetJsonSchema(this.Shape<HugeKind>()));
		Assert.Equal("18446744073709551615", schema["properties"]!["Kind"]!["const"]!.ToJsonString());
	}

	[Test]
	public void RenamedEnum_SchemaUsesTheSerializedName()
	{
		MessagePackSerializer named = new() { SerializeEnumValuesByName = true };
		byte[] msgpack = named.Serialize(new RenamedEnumCase(), this.Shape<RenamedEnumCase>());
		Assert.Equal("""{"Kind":"create"}""", named.ConvertToJson(msgpack));
		JsonObject schema = ObjectSchema(named.GetJsonSchema(this.Shape<RenamedEnumCase>()));
		Assert.Equal("\"create\"", schema["properties"]!["Kind"]!["const"]!.ToJsonString());
	}

	[Test]
	public void ReferencePreservation_DoesNotBlockStringDiscriminatorConstruction()
	{
		MessagePackSerializer preserving = new() { PreserveReferences = ReferencePreservationMode.RejectCycles };
		byte[] msgpack = preserving.Serialize(new KindFirst { Uri = "file:///a.cs" }, this.Shape<KindFirst>());
		MessagePackReader reader = new(msgpack);
		KindFirst? value = preserving.Deserialize(ref reader, this.Shape<KindFirst>());
		Assert.Equal("file:///a.cs", value!.Uri);
		Assert.Equal("create", value.Kind);
	}

	[Test]
	public void ReferencePreservation_NestedStringLookup_CanCaptureTheDiscriminator()
	{
		MessagePackSerializer preserving = new() { PreserveReferences = ReferencePreservationMode.RejectCycles };
		byte[] msgpack = preserving.Serialize(new DelegatingString(), this.Shape<DelegatingString>());
		Assert.Contains("\"Kind\"", preserving.ConvertToJson(msgpack), StringComparison.Ordinal);
		MessagePackReader reader = new(msgpack);
		DelegatingString? value = preserving.Deserialize(ref reader, this.Shape<DelegatingString>());
		Assert.Equal("create", value!.Kind);
	}

	[Test]
	public void OutOfRangeInteger_IsDiscriminatorMismatch()
	{
		MessagePackSerializationException mismatch = Assert.Throws<MessagePackSerializationException>(() => this.Read<IntCase>(this.MapInteger("Code", 2147483648UL)));
		Assert.Equal(MessagePackSerializationException.ErrorCode.DiscriminatorMismatch, mismatch.Code);

		MessagePackSerializationException unsigned = Assert.Throws<MessagePackSerializationException>(() => this.Read<UnsignedCase>(this.MapInteger("Code", -1L)));
		Assert.Equal(MessagePackSerializationException.ErrorCode.DiscriminatorMismatch, unsigned.Code);
	}

	[Test]
	public void DistinctEnumNames_AreDistinctWhenSerializedByName()
	{
		MessagePackSerializer named = new() { SerializeEnumValuesByName = true };
		byte[] msgpack = named.Serialize<EnumNameChange>(new CreateByEnum(), this.Shape<EnumNameChange>());
		MessagePackReader reader = new(msgpack);
		Assert.IsType<CreateByEnum>(named.Deserialize(ref reader, this.Shape<EnumNameChange>()));
	}

	[Test]
	public void AbstractBase_UsesTheDeclaredConstant()
	{
		AbstractChange? value = this.Roundtrip<AbstractChange>(new ConcreteChange { Uri = "file:///a.cs" });
		Assert.Equal("file:///a.cs", value!.Uri);
		Assert.Equal("create", value.Kind);
		Assert.Contains("\"Kind\":\"create\"", this.Json(), StringComparison.Ordinal);
	}

	[Test]
	public void KeyedCamelCase_AllowsDistinctIndexesWithTheSameName()
	{
		this.Serializer = this.Serializer with { PropertyNamingPolicy = MessagePackNamingPolicy.CamelCase };
		KeyedCaseCollision? value = this.Roundtrip(new KeyedCaseCollision { kind = "file:///a.cs" });
		Assert.Equal("file:///a.cs", value!.kind);
		Assert.Equal("create", value.Kind);
	}

	[Test]
	public void MemberConverter_CanUseTheConstructionContext()
	{
		DelegatingCode? value = this.Roundtrip(new DelegatingCode());
		Assert.Equal(1, value!.Code);
		Assert.Contains("\"Code\":91", this.Json(), StringComparison.Ordinal);
	}

	[Test]
	public void CapturedInteger_UsesTheEncodedSign()
	{
		SignedHuge? value = this.Roundtrip(new SignedHuge());
		Assert.Equal(ulong.MaxValue, value!.Code);
		Assert.Contains("\"Code\":-1", this.Json(), StringComparison.Ordinal);
		JsonObject schema = ObjectSchema(this.Serializer.GetJsonSchema(this.Shape<SignedHuge>()));
		Assert.Equal("-1", schema["properties"]!["Code"]!["const"]!.ToJsonString());
	}

	[Test]
	public void MemberConverter_WritesAndChecksTheEncodedValue()
	{
		EncryptedCode? value = this.Roundtrip(new EncryptedCode());
		Assert.Equal(1, value!.Code);
		Assert.Contains("\"Code\":91", this.Json(), StringComparison.Ordinal);

		MessagePackSerializationException mismatch = Assert.Throws<MessagePackSerializationException>(() => this.Read<EncryptedCode>(this.MapInteger("Code", 1L)));
		Assert.Equal(MessagePackSerializationException.ErrorCode.DiscriminatorMismatch, mismatch.Code);
	}

	[Test]
	public async Task KeyedIntMap_SplitAcrossReads_ChecksTheDiscriminator()
	{
		// The first chunk ends after the discriminator key, so its value arrives in the next read.
		KeyedLater? later = await this.ReadSplitAsync<KeyedLater>(this.IntMap((1, "create"), (0, "file:///a.cs")), splitAt: 2);
		Assert.Equal("file:///a.cs", later!.Uri);
		Assert.Equal("create", later.Kind);

		KeyedCreate? created = await this.ReadSplitAsync<KeyedCreate>(this.IntMap((0, "create"), (1, "file:///a.cs")), splitAt: 2);
		Assert.Equal("file:///a.cs", created!.Uri);

		MessagePackSerializationException mismatch = await Assert.ThrowsAsync<MessagePackSerializationException>(
			() => this.ReadSplitAsync<KeyedLater>(this.IntMap((1, "delete"), (0, "file:///a.cs")), splitAt: 2));
		Assert.Equal(MessagePackSerializationException.ErrorCode.DiscriminatorMismatch, mismatch.Code);

		// The first chunk ends after a synchronous key, so its value must not be read as the next key.
		KeyedLater? uriFirst = await this.ReadSplitAsync<KeyedLater>(this.IntMap((0, "file:///a.cs"), (1, "create")), splitAt: 2);
		Assert.Equal("file:///a.cs", uriFirst!.Uri);
		Assert.Equal("create", uriFirst.Kind);
	}

	[Test]
	public void KeyedDiscriminator_IsReachableByPath()
	{
		byte[] msgpack = this.IntMap((0, "create"), (1, "file:///a.cs"));
		MessagePackReader reader = new(msgpack);
		string? kind = this.Serializer.DeserializePath(ref reader, new MessagePackSerializer.DeserializePathOptions<KeyedCreate, string>(value => value.Kind), this.TimeoutToken);
		Assert.Equal("create", kind);

		byte[] named = this.Serializer.Serialize(new KindFirst { Uri = "file:///a.cs" }, this.Shape<KindFirst>(), this.TimeoutToken);
		MessagePackReader namedReader = new(named);
		string? namedKind = this.Serializer.DeserializePath(ref namedReader, new MessagePackSerializer.DeserializePathOptions<KindFirst, string>(value => value.Kind), this.TimeoutToken);
		Assert.Equal("create", namedKind);
	}

	[Test]
	public async Task AsyncRoundTrip_CoversMapAndKeyedLayouts()
	{
		KindFirst? named = await this.RoundtripAsync(new KindFirst { Uri = "file:///a.cs" });
		Assert.Equal("file:///a.cs", named!.Uri);

		KeyedCreate? keyed = await this.RoundtripAsync(new KeyedCreate { Uri = "file:///a.cs" });
		Assert.Equal("file:///a.cs", keyed!.Uri);
		Assert.Equal("""["create","file:///a.cs"]""", this.Json());

		KeyedLater? later = await this.RoundtripAsync(new KeyedLater("file:///a.cs"));
		Assert.Equal("file:///a.cs", later!.Uri);

		CreateCase? constructed = await this.RoundtripAsync(new CreateCase("file:///a.cs"));
		Assert.Equal("file:///a.cs", constructed!.Uri);
		Assert.Equal("create", constructed.Kind);

		KeyedCreate? nothing = await this.RoundtripAsync<KeyedCreate>(null);
		Assert.Null(nothing);

		Implied? implied = await this.RoundtripAsync(new Implied { Uri = "file:///a.cs" });
		Assert.Equal("create", implied!.Kind);
	}

	[Test]
	public async Task AsyncSplit_ReadsPartialPairsAndSkipsUnknownProperties()
	{
		// The first chunk ends after a map key, before its value.
		KindFirst? named = await this.ReadSplitAsync<KindFirst>(this.Map(("Uri", "file:///a.cs"), ("Kind", "create")), splitAt: 5);
		Assert.Equal("file:///a.cs", named!.Uri);

		KindFirst? unknown = await this.ReadSplitAsync<KindFirst>(this.Map(("Extra", "x"), ("Kind", "create"), ("Uri", "file:///a.cs")), splitAt: 7);
		Assert.Equal("file:///a.cs", unknown!.Uri);

		MessagePackSerializationException mismatch = await Assert.ThrowsAsync<MessagePackSerializationException>(
			() => this.ReadSplitAsync<KindFirst>(this.Map(("Kind", "delete"), ("Uri", "file:///a.cs")), splitAt: 6));
		Assert.Equal(MessagePackSerializationException.ErrorCode.DiscriminatorMismatch, mismatch.Code);

		MessagePackSerializationException duplicate = await Assert.ThrowsAsync<MessagePackSerializationException>(
			() => this.ReadSplitAsync<KindFirst>(this.Map(("Kind", "create"), ("Kind", "create")), splitAt: 6));
		Assert.Equal(MessagePackSerializationException.ErrorCode.DoublePropertyAssignment, duplicate.Code);

		KeyedCreate? uriFirst = await this.ReadSplitAsync<KeyedCreate>(this.IntMap((1, "file:///a.cs"), (0, "create")), splitAt: 2);
		Assert.Equal("file:///a.cs", uriFirst!.Uri);

		KeyedCreate? fromMap = this.Read<KeyedCreate>(this.IntMap((0, "create"), (1, "file:///a.cs"), (9, "ignored")));
		Assert.Equal("file:///a.cs", fromMap!.Uri);

		CreateCase? constructed = await this.ReadSplitAsync<CreateCase>(this.Map(("Uri", "file:///a.cs"), ("Kind", "create")), splitAt: 5);
		Assert.Equal("file:///a.cs", constructed!.Uri);

		CreateCase? skipped = await this.ReadSplitAsync<CreateCase>(this.Map(("Extra", "x"), ("Uri", "file:///a.cs")), splitAt: 7);
		Assert.Equal("file:///a.cs", skipped!.Uri);

		MessagePackSerializationException constructedDuplicate = await Assert.ThrowsAsync<MessagePackSerializationException>(
			() => this.ReadSplitAsync<CreateCase>(this.Map(("Kind", "create"), ("Kind", "create")), splitAt: 6));
		Assert.Equal(MessagePackSerializationException.ErrorCode.DoublePropertyAssignment, constructedDuplicate.Code);

		KeyedGap? partialMap = await this.ReadSplitAsync<KeyedGap>(this.IntMap((5, "tail"), (0, "create")), splitAt: 2);
		Assert.Equal("tail", partialMap!.Tail);

		KeyedGap? ignored = await this.ReadSplitAsync<KeyedGap>(this.IntMap((9, "x"), (0, "create")), splitAt: 2);
		Assert.Equal("create", ignored!.Kind);
	}

	[Test]
	public async Task CollectionPath_ReachesPropertiesOnBothLayouts()
	{
		MapWithNumbers named = new() { Numbers = [2, 3] };
		byte[] namedBytes = this.Serializer.Serialize(named, this.Shape<MapWithNumbers>(), this.TimeoutToken);
		MessagePackReader namedReader = new(namedBytes);
		int[]? namedNumbers = this.Serializer.DeserializePath(ref namedReader, new MessagePackSerializer.DeserializePathOptions<MapWithNumbers, int[]>(value => value.Numbers!), this.TimeoutToken);
		Assert.Equal([2, 3], namedNumbers!);

		List<int> streamed = [];
		await foreach (int item in this.Serializer.DeserializePathEnumerableAsync(
			PipeReader.Create(new ReadOnlySequence<byte>(namedBytes)),
			new MessagePackSerializer.StreamingEnumerationOptions<MapWithNumbers, int>(value => value.Numbers!),
			this.TimeoutToken))
		{
			streamed.Add(item);
		}

		Assert.Equal([2, 3], streamed);

		KeyedWithNumbers keyed = new() { Numbers = [4, 5] };
		byte[] keyedBytes = this.Serializer.Serialize(keyed, this.Shape<KeyedWithNumbers>(), this.TimeoutToken);
		List<int> keyedStream = [];
		await foreach (int item in this.Serializer.DeserializePathEnumerableAsync(
			PipeReader.Create(new ReadOnlySequence<byte>(keyedBytes)),
			new MessagePackSerializer.StreamingEnumerationOptions<KeyedWithNumbers, int>(value => value.Numbers!),
			this.TimeoutToken))
		{
			keyedStream.Add(item);
		}

		Assert.Equal([4, 5], keyedStream);

		List<int> fragmented = [];
		await foreach (int item in this.Serializer.DeserializePathEnumerableAsync(
			new FragmentedPipeReader(new ReadOnlySequence<byte>(namedBytes), chunkSize: 1),
			new MessagePackSerializer.StreamingEnumerationOptions<MapWithNumbers, int>(value => value.Numbers!),
			this.TimeoutToken))
		{
			fragmented.Add(item);
		}

		Assert.Equal([2, 3], fragmented);

		MapWithNumbers? asyncNamed = await this.RoundtripAsync(named);
		Assert.Equal([2, 3], asyncNamed!.Numbers!);
		KeyedWithNumbers? asyncKeyed = await this.RoundtripAsync(keyed);
		Assert.Equal([4, 5], asyncKeyed!.Numbers!);
	}

	[Test]
	public async Task OmittedDefaults_UseAMapWhenTheKeyedIndexesHaveAGap()
	{
		this.Serializer = this.Serializer with { SerializeDefaultValues = SerializeDefaultValuesPolicy.Never };
		KeyedGap? empty = this.Roundtrip(new KeyedGap());
		Assert.Equal("create", empty!.Kind);
		Assert.Null(empty.Tail);
		Assert.Equal("""["create"]""", this.Json());

		KeyedGap? filled = await this.RoundtripAsync(new KeyedGap { Tail = "tail" });
		Assert.Equal("tail", filled!.Tail);
		Assert.Equal("""{0:"create",5:"tail"}""", this.Json());

		_ = this.Serializer.GetJsonSchema(this.Shape<KeyedLater>());
		_ = this.Serializer.GetJsonSchema(this.Shape<KeyedGap>());

		KindFirst? nil = await this.RoundtripAsync<KindFirst>(null);
		Assert.Null(nil);
		KindFirst? omitted = await this.RoundtripAsync(new KindFirst());
		Assert.Equal("create", omitted!.Kind);

		// The async round-trip above writes the gapped key as a map. The synchronous writer is a separate method.
		KeyedGap? filledSync = this.Roundtrip(new KeyedGap { Tail = "tail" });
		Assert.Equal("tail", filledSync!.Tail);
		Assert.Equal("""{0:"create",5:"tail"}""", this.Json());

		KeyedGap? withExtra = this.Read<KeyedGap>(this.IntMap((0, "create"), (5, "tail"), (9, "kept")));
		KeyedGap? written = this.Roundtrip(withExtra);
		Assert.Equal("tail", written!.Tail);
		Assert.Contains("kept", this.Json(), StringComparison.Ordinal);
		KeyedGap? writtenAsync = await this.RoundtripAsync(withExtra);
		Assert.Contains("kept", this.Json(), StringComparison.Ordinal);
		Assert.Equal("tail", writtenAsync!.Tail);
	}

	[Test]
	public void SyncNilSchemaAndPath_CoverTheRemainingKeyedBranches()
	{
		KeyedCreate? absent = this.Roundtrip<KeyedCreate>(null);
		Assert.Null(absent);
		KindFirst? absentNamed = this.Roundtrip<KindFirst>(null);
		Assert.Null(absentNamed);

		KeyedCreate value = new() { Uri = "file:///a.cs" };
		byte[] bytes = this.Serializer.Serialize(value, this.Shape<KeyedCreate>(), this.TimeoutToken);
		MessagePackReader pathReader = new(bytes);
		string? uri = this.Serializer.DeserializePath(ref pathReader, new MessagePackSerializer.DeserializePathOptions<KeyedCreate, string>(item => item.Uri!), this.TimeoutToken);
		Assert.Equal("file:///a.cs", uri);

		KeyedWithUnused? extra = this.Read<KeyedWithUnused>(this.IntMap((0, "file:///a.cs"), (2, "create"), (3, "kept")));
		KeyedWithUnused? extraAgain = this.Roundtrip(extra);
		Assert.Equal("file:///a.cs", extraAgain!.Uri);
		Assert.Contains("kept", this.Json(), StringComparison.Ordinal);

		_ = this.Serializer.GetJsonSchema(this.Shape<KeyedLater>());
		_ = this.Serializer.GetJsonSchema(this.Shape<KeyedCtorRich>());

		this.Serializer = this.Serializer with
		{
			DerivedTypeUnions =
			[
				new DerivedTypeDuckTyping(this.Shape<DuckAnimal>(), this.Shape<DuckCreate>(), this.Shape<DuckRename>()),
			],
		};
		DuckAnimal? duck = this.Roundtrip<DuckAnimal>(new DuckCreate { Uri = "file:///a.cs" });
		DuckCreate created = Assert.IsType<DuckCreate>(duck);
		Assert.Equal("file:///a.cs", created.Uri);
	}

	[Test]
	public void IntegerWidths_ConvertWhenTheAttributeTypeDiffersFromTheProperty()
	{
		Assert.Equal(1L, this.Roundtrip(new AsLong())!.Kind);
		Assert.Equal(1UL, this.Roundtrip(new AsULong())!.Kind);
		Assert.Equal(1U, this.Roundtrip(new AsUInt())!.Kind);
		Assert.Equal((short)1, this.Roundtrip(new AsShort())!.Kind);
		Assert.Equal((ushort)1, this.Roundtrip(new AsUShort())!.Kind);
		Assert.Equal((byte)1, this.Roundtrip(new AsByte())!.Kind);
		Assert.Equal((sbyte)1, this.Roundtrip(new AsSByte())!.Kind);
		Assert.Equal(1, this.Roundtrip(new FromULong())!.Kind);
		Assert.Equal(1L, this.Roundtrip(new FromByte())!.Kind);
		Assert.Equal(1L, this.Roundtrip(new FromSByte())!.Kind);
		Assert.Equal(1L, this.Roundtrip(new FromShort())!.Kind);
		Assert.Equal(1L, this.Roundtrip(new FromUShort())!.Kind);
		Assert.Equal(1L, this.Roundtrip(new FromUInt())!.Kind);

		this.AssertNotSupported<OverflowByte>("does not fit");
		this.AssertNotSupported<NegativeULong>("does not fit");
	}

	[Test]
	public async Task UnknownProperties_ArePreservedOnEveryLayout()
	{
		MapWithUnused? named = this.Read<MapWithUnused>(this.Map(("Extra", "x"), ("Uri", "file:///a.cs"), ("Kind", "create")));
		Assert.Equal("file:///a.cs", named!.Uri);
		MapWithUnused? namedAgain = await this.RoundtripAsync(named);
		Assert.Equal("file:///a.cs", namedAgain!.Uri);
		Assert.Contains("Extra", this.Json(), StringComparison.Ordinal);

		KeyedWithUnused? keyed = this.Read<KeyedWithUnused>(this.IntMap((3, "x"), (0, "file:///a.cs"), (2, "create")));
		Assert.Equal("file:///a.cs", keyed!.Uri);
		KeyedWithUnused? keyedAgain = await this.RoundtripAsync(keyed);
		Assert.Equal("file:///a.cs", keyedAgain!.Uri);

		MapCtorUnused? constructed = await this.ReadSplitAsync<MapCtorUnused>(this.Map(("Extra", "x"), ("Uri", "file:///a.cs")), splitAt: 7);
		Assert.Equal("file:///a.cs", constructed!.Uri);
		MapCtorUnused? constructedAgain = this.Roundtrip(constructed);
		Assert.Equal("file:///a.cs", constructedAgain!.Uri);

		_ = this.Serializer.GetJsonSchema(this.Shape<KeyedWithUnused>());
	}

	[Test]
	public async Task AsyncProperty_IsWrittenAndReadOnMapAndKeyedLayouts()
	{
		Holder holder = new() { Child = new() { Name = "a" } };
		Holder? named = await this.RoundtripAsync(holder);
		Assert.Equal("a", named!.Child!.Name);

		byte[] namedBytes = this.Serializer.Serialize(holder, this.Shape<Holder>(), this.TimeoutToken);
		Holder? fragmented = await this.Serializer.DeserializeAsync(new FragmentedPipeReader(new ReadOnlySequence<byte>(namedBytes), chunkSize: 1), this.Shape<Holder>(), this.TimeoutToken);
		Assert.Equal("a", fragmented!.Child!.Name);

		KeyedAsyncGap keyed = new() { Child = new() { Name = "b" } };
		KeyedAsyncGap? keyedResult = await this.RoundtripAsync(keyed);
		Assert.Equal("b", keyedResult!.Child!.Name);

		this.Serializer = this.Serializer with { SerializeDefaultValues = SerializeDefaultValuesPolicy.Never };
		KeyedAsyncGap? omitted = await this.RoundtripAsync(keyed);
		Assert.Equal("b", omitted!.Child!.Name);
		Assert.Equal("""{0:"create",5:{"Name":"b"}}""", this.Json());
	}

	[Test]
	public async Task KeyedConstructor_PreservesUnusedDataAndAsyncProperties()
	{
		KeyedLater? absent = await this.RoundtripAsync<KeyedLater>(null);
		Assert.Null(absent);

		KeyedLater? skipped = this.Read<KeyedLater>(this.IntMap((0, "file:///a.cs"), (1, "create"), (4, "ignored")));
		Assert.Equal("file:///a.cs", skipped!.Uri);
		KeyedLater? skippedAsync = await this.ReadSplitAsync<KeyedLater>(this.IntMap((4, "ignored"), (0, "file:///a.cs"), (1, "create")), splitAt: 2);
		Assert.Equal("file:///a.cs", skippedAsync!.Uri);

		MessagePackSerializationException duplicate = await Assert.ThrowsAsync<MessagePackSerializationException>(
			() => this.ReadSplitAsync<KeyedLater>(this.IntMap((1, "create"), (1, "create")), splitAt: 2));
		Assert.Equal(MessagePackSerializationException.ErrorCode.DoublePropertyAssignment, duplicate.Code);

		KeyedCtorRich value = new("file:///a.cs") { Child = new() { Name = "child" } };
		KeyedCtorRich? round = await this.RoundtripAsync(value);
		Assert.Equal("child", round!.Child!.Name);

		KeyedCtorRich? extra = this.Read<KeyedCtorRich>(this.IntMap((0, "file:///a.cs"), (1, "create"), (4, "kept")));
		KeyedCtorRich? extraAgain = await this.RoundtripAsync(extra);
		Assert.Equal("file:///a.cs", extraAgain!.Uri);
		Assert.Contains("kept", this.Json(), StringComparison.Ordinal);

		CreateCase? nil = await this.RoundtripAsync<CreateCase>(null);
		Assert.Null(nil);

		MapCtorRich constructed = new("file:///a.cs") { Child = new() { Name = "nested" } };
		MapCtorRich? constructedRound = await this.RoundtripAsync(constructed);
		Assert.Equal("nested", constructedRound!.Child!.Name);

		MapCtorRich? extraNamed = this.Read<MapCtorRich>(this.Map(("Extra", "x"), ("Uri", "file:///a.cs"), ("Kind", "create")));
		MapCtorRich? extraRound = await this.RoundtripAsync(extraNamed);
		Assert.Equal("file:///a.cs", extraRound!.Uri);
		Assert.Contains("Extra", this.Json(), StringComparison.Ordinal);

		CreateCase? skippedNamed = await this.Serializer.DeserializeAsync(
			new FragmentedPipeReader(new ReadOnlySequence<byte>(this.Map(("Extra", "x"), ("Uri", "file:///a.cs"), ("Kind", "create"))), chunkSize: 1),
			this.Shape<CreateCase>(),
			this.TimeoutToken);
		Assert.Equal("file:///a.cs", skippedNamed!.Uri);

		byte[] namedBytes = this.Serializer.Serialize(constructed, this.Shape<MapCtorRich>(), this.TimeoutToken);
		MessagePackReader pathReader = new(namedBytes);
		string? childName = this.Serializer.DeserializePath(ref pathReader, new MessagePackSerializer.DeserializePathOptions<MapCtorRich, string>(value => value.Child!.Name!), this.TimeoutToken);
		Assert.Equal("nested", childName);
	}

	[Test]
	public void MixedKeyAttributes_FailWhenTheConverterIsBuilt()
	{
		Exception error = Assert.ThrowsAny<Exception>(() => this.Serializer.GetJsonSchema(this.Shape<MixedKeys>()));
		Assert.Contains("inconsistently", GetFullMessage(error), StringComparison.OrdinalIgnoreCase);
	}

	[Test]
	public void ProbeInstance_DoesNotFinalizeUninitializedState()
	{
		_ = this.Serializer.GetJsonSchema(this.Shape<FinalizerProbe>());
		GC.Collect();
		GC.WaitForPendingFinalizers();
		GC.Collect();
		GC.WaitForPendingFinalizers();
		Assert.Equal(0, FinalizerProbe.UninitializedFinalizations);
	}

	private static JsonObject ObjectSchema(JsonObject schema)
	{
		if (schema["properties"] is not null || schema["prefixItems"] is not null || schema["items"] is not null)
		{
			return schema;
		}

		JsonObject definitions = (JsonObject)(schema["$defs"] ?? schema["definitions"])!;
		return definitions.Select(pair => pair.Value).OfType<JsonObject>().First(candidate => candidate["properties"] is not null || candidate["prefixItems"] is not null || candidate["items"] is not null);
	}

	private string Json() => this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack);

	private T? Read<T>(byte[] msgpack)
#if NET
		where T : IShapeable<T>
#endif
	{
		MessagePackReader reader = new(msgpack);
		return this.Serializer.Deserialize(ref reader, this.Shape<T>(), this.TimeoutToken);
	}

	private ITypeShape<T> Shape<T>()
#if NET
		where T : IShapeable<T>
		=> T.GetTypeShape();
#else
		=> TypeShapeResolver.ResolveDynamicOrThrow<T>();
#endif

	private void AssertNotSupported<T>(string fragment)
#if NET
		where T : IShapeable<T>
#endif
	{
		Exception error = Assert.ThrowsAny<Exception>(() => this.Serializer.GetJsonSchema(this.Shape<T>()));
		NotSupportedException? notSupported = error as NotSupportedException ?? error.InnerException as NotSupportedException;
		Assert.IsType<NotSupportedException>(notSupported);
		Assert.Contains(fragment, notSupported.Message, StringComparison.OrdinalIgnoreCase);
	}

	private byte[] Map(params (string Name, string Value)[] properties)
	{
		Sequence<byte> buffer = new();
		MessagePackWriter writer = new(buffer);
		writer.WriteMapHeader(properties.Length);
		foreach ((string name, string value) in properties)
		{
			writer.Write(name);
			writer.Write(value);
		}

		writer.Flush();
		return buffer.AsReadOnlySequence.ToArray();
	}

	private byte[] MapWithNil(string name)
	{
		Sequence<byte> buffer = new();
		MessagePackWriter writer = new(buffer);
		writer.WriteMapHeader(1);
		writer.Write(name);
		writer.WriteNil();
		writer.Flush();
		return buffer.AsReadOnlySequence.ToArray();
	}

	private byte[] Array(params string[] values)
	{
		Sequence<byte> buffer = new();
		MessagePackWriter writer = new(buffer);
		writer.WriteArrayHeader(values.Length);
		foreach (string value in values)
		{
			writer.Write(value);
		}

		writer.Flush();
		return buffer.AsReadOnlySequence.ToArray();
	}

	private byte[] IntMap(params (int Key, string Value)[] entries)
	{
		Sequence<byte> buffer = new();
		MessagePackWriter writer = new(buffer);
		writer.WriteMapHeader(entries.Length);
		foreach ((int key, string value) in entries)
		{
			writer.Write(key);
			writer.Write(value);
		}

		writer.Flush();
		return buffer.AsReadOnlySequence.ToArray();
	}

	private byte[] MapInteger(string name, object value)
	{
		Sequence<byte> buffer = new();
		MessagePackWriter writer = new(buffer);
		writer.WriteMapHeader(1);
		writer.Write(name);
		switch (value)
		{
			case ulong unsigned:
				writer.Write(unsigned);
				break;
			case long signed:
				writer.Write(signed);
				break;
			default:
				throw new ArgumentException($"Unsupported integer {value.GetType()}.", nameof(value));
		}

		writer.Flush();
		return buffer.AsReadOnlySequence.ToArray();
	}

	private async Task<T?> ReadSplitAsync<T>(byte[] msgpack, int splitAt)
#if NET
		where T : IShapeable<T>
#endif
	{
		ReadOnlySequence<byte> sequence = new(msgpack);
		FragmentedPipeReader pipe = new(sequence, sequence.GetPosition(splitAt));
		return await this.Serializer.DeserializeAsync(pipe, this.Shape<T>(), this.TimeoutToken);
	}

	[GenerateShape]
	public partial record KindFirst
	{
		[UnionDiscriminator("create")]
		public string Kind => "create";

		public string? Uri { get; set; }
	}

	[GenerateShape]
	[UnionDiscriminator("Kind", "create")]
	public partial record TypeLevel
	{
		public string? Uri { get; set; }
	}

	[GenerateShape]
	public partial record BoolCase
	{
		[UnionDiscriminator(false)]
		public bool Flag => false;

		public string? Name { get; set; }
	}

	[GenerateShape]
	public partial record IntCase
	{
		[UnionDiscriminator(0)]
		public int Code => 0;
	}

	[GenerateShape]
	public partial record EnumNumber
	{
		[UnionDiscriminator(Color.Red)]
		public Color Color => Color.Red;
	}

	[GenerateShape]
	public partial record UnsignedCase
	{
		[UnionDiscriminator(ulong.MaxValue)]
		public ulong Code => ulong.MaxValue;
	}

	[GenerateShape]
	public partial record ConstFieldCase
	{
#pragma warning disable NBMsgPack141 // A constant field is intentionally outside the object shape.
		[UnionDiscriminator("create")]
		public const string Kind = "create";
#pragma warning restore NBMsgPack141

		public string? Uri { get; set; }
	}

	[GenerateShape]
	public partial record Renamed
	{
		[PropertyShape(Name = "op"), UnionDiscriminator("create")]
		public string Kind => "create";

		public string? Uri { get; set; }
	}

	[GenerateShape]
	public partial record KeyedOnly
	{
		[Key(0), UnionDiscriminator("create")]
		public string Kind => "create";
	}

	[GenerateShape]
	[MessagePackObjectEncoding(Nerdbank.MessagePack.ObjectEncoding.Map)]
	public partial record MapOnlyKeyed
	{
		[Key(0), UnionDiscriminator("create")]
		public string Kind => "create";
	}

	[GenerateShape]
	public partial record KeyedCreate
	{
		[Key(0), UnionDiscriminator("create")]
		public string Kind => "create";

		[Key(1)]
		public string? Uri { get; set; }
	}

	[GenerateShape]
	public partial record KeyedLater([property: Key(0)] string Uri)
	{
#pragma warning disable NBMsgPack144 // Key(0) is recommended, not required.
		[Key(1), UnionDiscriminator("create")]
		public string Kind => "create";
#pragma warning restore NBMsgPack144
	}

	[GenerateShape]
	public partial record Implied
	{
		[UnionDiscriminator]
		public string Kind => "create";

		public string? Uri { get; set; }
	}

	[GenerateShape]
	public partial record MapWithNumbers
	{
		[UnionDiscriminator("create")]
		public string Kind => "create";

		public int[]? Numbers { get; set; }
	}

	[GenerateShape]
	public partial record KeyedWithNumbers
	{
		[Key(0), UnionDiscriminator("create")]
		public string Kind => "create";

		[Key(1)]
		public int[]? Numbers { get; set; }
	}

	[GenerateShape]
	public abstract partial class DuckAnimal
	{
	}

	[GenerateShape]
	public partial class DuckCreate : DuckAnimal
	{
		[UnionDiscriminator("create")]
		public string Kind => "create";

		public required string Uri { get; init; }
	}

	[GenerateShape]
	public partial class DuckRename : DuckAnimal
	{
		[UnionDiscriminator("rename")]
		public string Kind => "rename";

		public required string From { get; init; }
	}

	[GenerateShape]
	public partial record KeyedGap
	{
		[Key(0), UnionDiscriminator("create")]
		public string Kind => "create";

		[Key(5)]
		public string? Tail { get; set; }

		[PropertyShape]
		private UnusedDataPacket? Unused { get; set; }
	}

#pragma warning disable NBMsgPack001 // The runtime rejects this mix; the test checks that rejection.
	[GenerateShape]
	public partial record KeyedCtorRich([property: Key(0)] string? Uri)
	{
#pragma warning disable NBMsgPack144 // The constructor parameter owns index 0.
		[Key(1), UnionDiscriminator("create")]
		public string Kind => "create";
#pragma warning restore NBMsgPack144

		[Key(2)]
		public Nested? Child { get; set; }

		[PropertyShape]
		private UnusedDataPacket? Unused { get; set; }
	}

	[GenerateShape]
	public partial record Nested
	{
		public string? Name { get; set; }
	}

	[GenerateShape]
	public partial record Holder
	{
		[UnionDiscriminator("create")]
		public string Kind => "create";

		public Nested? Child { get; set; }
	}

	[GenerateShape]
	public partial record KeyedAsyncGap
	{
		[Key(0), UnionDiscriminator("create")]
		public string Kind => "create";

		[Key(5)]
		public Nested? Child { get; set; }
	}

	[GenerateShape]
	public partial record MapWithUnused
	{
		[UnionDiscriminator("create")]
		public string Kind => "create";

		public string? Uri { get; set; }

		[PropertyShape]
		private UnusedDataPacket? Unused { get; set; }
	}

	[GenerateShape]
	public partial record KeyedWithUnused
	{
		[Key(0)]
		public string? Uri { get; set; }

#pragma warning disable NBMsgPack144 // Index 2 leaves a hole so the schema records the skipped element.
		[Key(2), UnionDiscriminator("create")]
		public string Kind => "create";
#pragma warning restore NBMsgPack144

		[PropertyShape]
		private UnusedDataPacket? Unused { get; set; }
	}

	[GenerateShape]
	public partial record MapCtorRich(string? Uri)
	{
		[UnionDiscriminator("create")]
		public string Kind => "create";

		public Nested? Child { get; set; }

		[PropertyShape]
		private UnusedDataPacket? Unused { get; set; }
	}

	[GenerateShape]
	public partial record MapCtorUnused(string? Uri)
	{
		[UnionDiscriminator("create")]
		public string Kind => "create";

		[PropertyShape]
		private UnusedDataPacket? Unused { get; set; }
	}

	[GenerateShape]
	public partial record MixedKeys
	{
		[Key(0), UnionDiscriminator("create")]
		public string Kind => "create";

		public string? Uri { get; set; }
	}
#pragma warning restore NBMsgPack001

	[GenerateShape]
	public partial record AsLong
	{
		[UnionDiscriminator(1)]
		public long Kind => 1;
	}

	[GenerateShape]
	public partial record AsULong
	{
		[UnionDiscriminator(1)]
		public ulong Kind => 1;
	}

	[GenerateShape]
	public partial record AsUInt
	{
		[UnionDiscriminator(1)]
		public uint Kind => 1;
	}

	[GenerateShape]
	public partial record AsShort
	{
		[UnionDiscriminator(1)]
		public short Kind => 1;
	}

	[GenerateShape]
	public partial record AsUShort
	{
		[UnionDiscriminator(1)]
		public ushort Kind => 1;
	}

	[GenerateShape]
	public partial record AsByte
	{
		[UnionDiscriminator(1)]
		public byte Kind => 1;
	}

	[GenerateShape]
	public partial record AsSByte
	{
		[UnionDiscriminator(1)]
		public sbyte Kind => 1;
	}

	[GenerateShape]
	public partial record FromULong
	{
		[UnionDiscriminator(1UL)]
		public int Kind => 1;
	}

	[GenerateShape]
	public partial record FromByte
	{
		[UnionDiscriminator((byte)1)]
		public long Kind => 1;
	}

	[GenerateShape]
	public partial record FromSByte
	{
		[UnionDiscriminator((sbyte)1)]
		public long Kind => 1;
	}

	[GenerateShape]
	public partial record FromShort
	{
		[UnionDiscriminator((short)1)]
		public long Kind => 1;
	}

	[GenerateShape]
	public partial record FromUShort
	{
		[UnionDiscriminator((ushort)1)]
		public long Kind => 1;
	}

	[GenerateShape]
	public partial record FromUInt
	{
		[UnionDiscriminator(1U)]
		public long Kind => 1;
	}

#pragma warning disable NBMsgPack140 // The constant is intentionally too wide so construction rejects it.
	[GenerateShape]
	public partial record OverflowByte
	{
		[UnionDiscriminator(ulong.MaxValue)]
		public byte Kind => 1;
	}

	[GenerateShape]
	public partial record NegativeULong
	{
		[UnionDiscriminator(-1)]
		public ulong Kind => 1;
	}
#pragma warning restore NBMsgPack140

	[GenerateShape, DerivedTypeShape(typeof(CreateCase)), DerivedTypeShape(typeof(EditCase))]
	public abstract partial record FileChange;

	[GenerateShape]
	public partial record CreateCase(string Uri) : FileChange
	{
		[UnionDiscriminator("create")]
		public string Kind => "create";
	}

	[GenerateShape]
	public partial record EditCase(string Uri) : FileChange;

	[GenerateShape, DerivedTypeShape(typeof(IndexedCreate)), DerivedTypeShape(typeof(IndexedDelete))]
	public abstract partial record IndexedChange;

	[GenerateShape]
	public partial record IndexedCreate([property: Key(1)] string Uri) : IndexedChange
	{
		[Key(0), UnionDiscriminator("create")]
		public string Kind => "create";
	}

	[GenerateShape]
	public partial record IndexedDelete([property: Key(1)] string Uri) : IndexedChange
	{
		[Key(0), UnionDiscriminator("delete")]
		public string Kind => "delete";
	}

#pragma warning disable NBMsgPack002 // The converter drops this get-only scalar, so its Key does not select an array layout.
	[GenerateShape, UnionDiscriminator("Kind", "create")]
	public partial record ComputedKey
	{
		[Key(0)]
		public int Computed => 1;

		public string? Uri { get; set; }
	}
#pragma warning restore NBMsgPack002

#pragma warning disable NBMsgPack001, NBMsgPack141 // These types are rejected while the converter is built.
	[GenerateShape, UnionDiscriminator("Kind", "create")]
	public partial record KeyedList
	{
		[Key(0)]
		public List<int> Items { get; } = [];

		public string? Uri { get; set; }
	}

	[GenerateShape, UnionDiscriminator("Kind", "create")]
	public partial class KeyedFromConstructor
	{
		public KeyedFromConstructor(int computed) => this.Computed = computed;

		[Key(0)]
		public int Computed { get; }

		public string? Uri { get; set; }
	}
#pragma warning restore NBMsgPack001, NBMsgPack141

	[GenerateShape, UnionDiscriminator("Kind", true)]
	public partial record TypeLevelBool
	{
		public string? Uri { get; set; }
	}

	[GenerateShape, UnionDiscriminator("Kind", 3)]
	public partial record TypeLevelInt
	{
		public string? Uri { get; set; }
	}

#pragma warning disable NBMsgPack140, NBMsgPack141, NBMsgPack142, NBMsgPack143, NBMsgPack001, NBMsgPack110
	[GenerateShape, UnionDiscriminator("Kind", "create")]
	public partial record TypeAndMember
	{
		[UnionDiscriminator("create")]
		public string Kind => "create";
	}

	[GenerateShape, UnionDiscriminator]
	public partial record TypeLevelNameless
	{
		public string? Uri { get; set; }
	}

	[GenerateShape, DerivedTypeShape(typeof(SameA)), DerivedTypeShape(typeof(SameB))]
	public abstract partial record SameKeyedValue;

	[GenerateShape]
	public partial record SameA : SameKeyedValue
	{
		[Key(0), UnionDiscriminator("same")]
		public string Kind => "same";
	}

	[GenerateShape]
	public partial record SameB : SameKeyedValue
	{
		[Key(0), UnionDiscriminator("same")]
		public string Kind => "same";
	}

	[GenerateShape, UnionDiscriminator("Kind", 1.0)]
	public partial record TypeLevelDouble
	{
		public string? Uri { get; set; }
	}

	[GenerateShape]
	public partial record NamedMember
	{
		[UnionDiscriminator("Kind", "create")]
		public string Kind => "create";
	}

	[GenerateShape]
	public partial record DoubleMember
	{
		[UnionDiscriminator(1.0)]
		public double Kind => 1.0;
	}

	[GenerateShape]
	public abstract partial record AbstractWithoutValue
	{
		[UnionDiscriminator]
		public abstract string Kind { get; }
	}

	[GenerateShape]
	public partial record ThrowingGetter
	{
		[UnionDiscriminator]
		public string Kind => throw new InvalidOperationException("boom");
	}

	[GenerateShape]
	public partial record StringOnInt
	{
		[UnionDiscriminator("nope")]
		public int Kind => 1;
	}
#pragma warning restore NBMsgPack140, NBMsgPack141, NBMsgPack142, NBMsgPack143, NBMsgPack001, NBMsgPack110

#pragma warning disable NBMsgPack140
	[GenerateShape]
	public partial record GetterMismatch
	{
		[UnionDiscriminator("delete")]
		public string Kind => "create";
	}
#pragma warning restore NBMsgPack140

#pragma warning disable NBMsgPack141, NBMsgPack110
	[GenerateShape]
	public partial record SetterCase
	{
		[UnionDiscriminator("create")]
		public string Kind { get; set; } = "create";
	}

	[GenerateShape]
	public partial record TwoDiscriminators
	{
		[UnionDiscriminator("create")]
		public string Kind => "create";

		[UnionDiscriminator("other")]
		public string Other => "other";
	}
#pragma warning restore NBMsgPack141

#pragma warning disable NBMsgPack143
	[GenerateShape, DerivedTypeShape(typeof(NamedCreate)), DerivedTypeShape(typeof(NamedDelete))]
	public abstract partial record MixedNames;

	[GenerateShape]
	public partial record NamedCreate : MixedNames
	{
		[UnionDiscriminator("create")]
		public string Kind => "create";
	}

	[GenerateShape]
	public partial record NamedDelete : MixedNames
	{
		[UnionDiscriminator("remove")]
		public string Action => "remove";
	}

	[GenerateShape, DerivedTypeShape(typeof(DuplicateCreate)), DerivedTypeShape(typeof(DuplicateDelete))]
	public abstract partial record DuplicateValues;

	[GenerateShape]
	public partial record DuplicateCreate : DuplicateValues
	{
		[UnionDiscriminator("create")]
		public string Kind => "create";
	}

	[GenerateShape]
	public partial record DuplicateDelete : DuplicateValues
	{
		[UnionDiscriminator("create")]
		public string Kind => "create";
	}
#pragma warning restore NBMsgPack143

#pragma warning disable NBMsgPack141, NBMsgPack142, NBMsgPack001, NBMsgPack110
	[GenerateShape]
	[UnionDiscriminator("Uri", "create")]
	public partial record NameCollision
	{
		public string? Uri { get; set; }
	}

	[GenerateShape]
	public partial record NullConstant
	{
		[UnionDiscriminator(null)]
		public string? Kind => null;
	}

	[GenerateShape]
	public partial record MissingKey
	{
		[Key(0)]
		public string? Uri { get; set; }

		[UnionDiscriminator("create")]
		public string Kind => "create";
	}

	[GenerateShape, UnionDiscriminator("Kind", "create")]
	public partial record TypeLevelKeyed
	{
		[Key(0)]
		public string? Uri { get; set; }
	}
#pragma warning restore NBMsgPack141, NBMsgPack142, NBMsgPack001, NBMsgPack110

#pragma warning disable NBMsgPack143, NBMsgPack144
	[GenerateShape, DerivedTypeShape(typeof(IndexZero)), DerivedTypeShape(typeof(IndexOne))]
	public abstract partial record DifferentIndexes;

	[GenerateShape]
	public partial record IndexZero : DifferentIndexes
	{
		[Key(0), UnionDiscriminator("create")]
		public string Kind => "create";

		[Key(1)]
		public string? Uri { get; set; }
	}

	[GenerateShape]
	public partial record IndexOne : DifferentIndexes
	{
		[Key(0)]
		public string? Uri { get; set; }

		[Key(1), UnionDiscriminator("delete")]
		public string Kind => "delete";
	}
#pragma warning restore NBMsgPack143, NBMsgPack144

	[GenerateShape]
	public partial class FinalizerProbe
	{
		internal static int UninitializedFinalizations;

		private readonly object? resource = new();

		[UnionDiscriminator("create")]
		public string Kind => "create";

		~FinalizerProbe()
		{
			if (this.resource is null)
			{
				Interlocked.Increment(ref UninitializedFinalizations);
			}
		}
	}

	public enum Color
	{
		Red = 1,
		Blue = 2,
	}

	public enum Huge : ulong
	{
		Max = ulong.MaxValue,
	}

	public enum RenamedKind
	{
		[EnumMemberShape(Name = "create")]
		Create,
	}

	public enum CreateKind
	{
		Create = 0,
	}

	public enum DeleteKind
	{
		Delete = 0,
	}

	[GenerateShape]
	[UnionDiscriminator("Kind", Huge.Max)]
	public partial record HugeKind
	{
		public string? Name { get; set; }
	}

	[GenerateShape]
	public partial record RenamedEnumCase
	{
		[UnionDiscriminator(RenamedKind.Create)]
		public RenamedKind Kind => RenamedKind.Create;
	}

	[GenerateShape, DerivedTypeShape(typeof(CreateByEnum)), DerivedTypeShape(typeof(DeleteByEnum))]
	public abstract partial record EnumNameChange;

	[GenerateShape]
	public partial record CreateByEnum : EnumNameChange
	{
		[UnionDiscriminator(CreateKind.Create)]
		public CreateKind Kind => CreateKind.Create;
	}

	[GenerateShape]
	public partial record DeleteByEnum : EnumNameChange
	{
		[UnionDiscriminator(DeleteKind.Delete)]
		public DeleteKind Kind => DeleteKind.Delete;
	}

	[GenerateShape, DerivedTypeShape(typeof(ConcreteChange))]
	public abstract partial record AbstractChange
	{
		[UnionDiscriminator("create")]
		public string Kind => "create";

		public string? Uri { get; set; }
	}

	[GenerateShape]
	public partial record ConcreteChange : AbstractChange;

	[GenerateShape]
	public partial record EncryptedCode
	{
		[MessagePackConverter(typeof(XorIntConverter))]
		[UnionDiscriminator(1)]
		public int Code => 1;
	}

	public class XorIntConverter : MessagePackConverter<int>
	{
		public override int Read(ref MessagePackReader reader, SerializationContext context) => reader.ReadInt32() ^ 0x5A;

		public override void Write(ref MessagePackWriter writer, in int value, SerializationContext context) => writer.Write(value ^ 0x5A);
	}

	[GenerateShape]
	public partial class KeyedCaseCollision
	{
		[Key(0), UnionDiscriminator("create")]
		public string Kind => "create";

		[Key(1)]
#pragma warning disable SA1300 // The camel-case collision requires this spelling.
		public string? kind { get; set; }
#pragma warning restore SA1300
	}

	[GenerateShape]
	public partial record DelegatingCode
	{
		[MessagePackConverter(typeof(DelegatingIntConverter))]
		[UnionDiscriminator(1)]
		public int Code => 1;
	}

	[GenerateShape]
	public partial record DelegatingString
	{
		[MessagePackConverter(typeof(DelegatingStringConverter))]
		[UnionDiscriminator("create")]
		public string Kind => "create";
	}

	public class DelegatingStringConverter : MessagePackConverter<string>
	{
		public override string? Read(ref MessagePackReader reader, SerializationContext context)
		{
			context.DepthStep();
			return context.GetConverter<string>(context.TypeShapeProvider).Read(ref reader, context);
		}

		public override void Write(ref MessagePackWriter writer, in string? value, SerializationContext context)
		{
			context.DepthStep();

			// The reference-preserving wrapper is already tracking this instance. Write a copy so the nested converter emits the text.
			string? written = value is null ? null : new string(value.ToCharArray());
			context.GetConverter<string>(context.TypeShapeProvider).Write(ref writer, written, context);
		}
	}

	public class DelegatingIntConverter : MessagePackConverter<int>
	{
		public override int Read(ref MessagePackReader reader, SerializationContext context)
		{
			context.DepthStep();
			return context.GetConverter<int>(context.TypeShapeProvider).Read(ref reader, context) ^ 0x5A;
		}

		public override void Write(ref MessagePackWriter writer, in int value, SerializationContext context)
		{
			context.DepthStep();
			context.GetConverter<int>(context.TypeShapeProvider).Write(ref writer, value ^ 0x5A, context);
		}
	}

	[GenerateShape]
	public partial record SignedHuge
	{
		[MessagePackConverter(typeof(SignedULongConverter))]
		[UnionDiscriminator(ulong.MaxValue)]
		public ulong Code => ulong.MaxValue;
	}

	public class SignedULongConverter : MessagePackConverter<ulong>
	{
		public override ulong Read(ref MessagePackReader reader, SerializationContext context) => unchecked((ulong)reader.ReadInt64());

		public override void Write(ref MessagePackWriter writer, in ulong value, SerializationContext context) => writer.Write(unchecked((long)value));
	}

#pragma warning disable NBMsgPack143
	[GenerateShape, DerivedTypeShape(typeof(WideCode)), DerivedTypeShape(typeof(NarrowCode))]
	public abstract partial record WideOrNarrow;

	[GenerateShape]
	public partial record WideCode : WideOrNarrow
	{
		[MessagePackConverter(typeof(FixedInt32Converter))]
		[UnionDiscriminator(1)]
		public int Code => 1;
	}

	[GenerateShape]
	public partial record NarrowCode : WideOrNarrow
	{
		[UnionDiscriminator(1)]
		public int Code => 1;
	}

	public class FixedInt32Converter : MessagePackConverter<int>
	{
		public override int Read(ref MessagePackReader reader, SerializationContext context) => reader.ReadInt32();

		public override void Write(ref MessagePackWriter writer, in int value, SerializationContext context) => writer.WriteInt32(value);
	}

	[GenerateShape, DerivedTypeShape(typeof(ActionDerived))]
	[UnionDiscriminator("Kind", "base")]
	public partial record ConcreteNamedBase
	{
		public string? Uri { get; set; }
	}

	[GenerateShape]
	[UnionDiscriminator("Action", "go")]
	public partial record ActionDerived : ConcreteNamedBase;
#pragma warning restore NBMsgPack143

	[GenerateShape, DerivedTypeShape(typeof(EditDerived))]
	[UnionDiscriminator("Kind", "base")]
	public partial record ConcreteSharedBase
	{
		public string? Uri { get; set; }
	}

	[GenerateShape]
	[UnionDiscriminator("Kind", "edit")]
	public partial record EditDerived : ConcreteSharedBase;

	[GenerateShape]
	[UnionDiscriminator("Kind", "base")]
	public partial record RuntimeNamedBase
	{
		public string? Uri { get; set; }
	}

	[GenerateShape]
	[UnionDiscriminator("Action", "go")]
	public partial record RuntimeActionDerived : RuntimeNamedBase;

	[GenerateShape, UnionDiscriminator("Kind", "create")]
	public partial record IgnoredMemberDiscriminator
	{
		[System.Runtime.Serialization.IgnoreDataMember, UnionDiscriminator("unused")]
		public string Other => "unused";

		public string? Uri { get; set; }
	}

	[GenerateShape]
	public partial class RenamedParameter
	{
		public RenamedParameter([PolyType.ParameterShape(Name = "Payload")] string kind) => this.Payload = kind;

		[UnionDiscriminator("create")]
		public string Kind => "create";

		public string? Payload { get; }
	}

#pragma warning disable NBMsgPack141
	[GenerateShape]
	public partial class BoundByShapeName
	{
		public BoundByShapeName([PolyType.ParameterShape(Name = "Kind")] string payload) => this.Payload = payload;

		[UnionDiscriminator("create")]
		public string Kind => "create";

		public string? Payload { get; }
	}
#pragma warning restore NBMsgPack141
}
