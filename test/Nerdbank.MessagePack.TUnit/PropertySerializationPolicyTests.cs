// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

[Property("ShouldSerialize", "true")]
public partial class PropertySerializationPolicyTests : MessagePackSerializerTestBase
{
	public interface IOmissible
	{
		bool IsSet { get; }
	}

	public interface IAuditable
	{
		bool IncludeAudit { get; }
	}

	[Test, MatrixDataSource]
	public async Task OmissibleSurrogate_OmitDefaultValue_Roundtrips(bool async, bool perfOverSchemaStability)
	{
		this.Serializer = this.Serializer with
		{
			PerfOverSchemaStability = perfOverSchemaStability,
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
				typeof(IOmissible).IsAssignableFrom(property.PropertyType.Type)
					? PropertySerializationBehavior.OmitDefaultValue
					: PropertySerializationBehavior.Default),
		};

		// All omissible properties unset, non-omissible value type Id = 0 (must still be serialized!).
		UpdateMetadataRequest allUnset = new(0, Omissible<string?>.Unset, Omissible<int>.Unset);
		UpdateMetadataRequest? roundtripped = async ? await this.RoundtripAsync(allUnset) : this.Roundtrip(allUnset);
		Assert.Equal(allUnset, roundtripped);
		Assert.Equal(
			perfOverSchemaStability ? "[0]" : """{"Id":0}""",
			this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		Assert.True(this.DataMatchesSchema<UpdateMetadataRequest>(this.lastRoundtrippedMsgpack));

		// Omissible set to null and 0 (distinct from Unset — must be serialized transparently as null / 0).
		UpdateMetadataRequest setToNullAndZero = new(7, new Omissible<string?>(null), new Omissible<int>(0));
		roundtripped = async ? await this.RoundtripAsync(setToNullAndZero) : this.Roundtrip(setToNullAndZero);
		Assert.Equal(setToNullAndZero, roundtripped);
		Assert.True(roundtripped!.NewTitle.IsSet);
		Assert.Null(roundtripped.NewTitle.Value);
		Assert.True(roundtripped.NewPriority.IsSet);
		Assert.Equal(0, roundtripped.NewPriority.Value);
		Assert.Equal(
			perfOverSchemaStability ? "[7,null,0]" : """{"Id":7,"NewTitle":null,"NewPriority":0}""",
			this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// Both set to non-null values.
		UpdateMetadataRequest bothSet = new(7, new Omissible<string?>("hello"), new Omissible<int>(5));
		roundtripped = async ? await this.RoundtripAsync(bothSet) : this.Roundtrip(bothSet);
		Assert.Equal(bothSet, roundtripped);
		Assert.Equal(
			perfOverSchemaStability ? """[7,"hello",5]""" : """{"Id":7,"NewTitle":"hello","NewPriority":5}""",
			this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		Assert.True(this.DataMatchesSchema<UpdateMetadataRequest>(this.lastRoundtrippedMsgpack));

		// Only the second omissible property set (middle omissible skipped).
		UpdateMetadataRequest onlyPrioritySet = new(7, Omissible<string?>.Unset, new Omissible<int>(3));
		roundtripped = async ? await this.RoundtripAsync(onlyPrioritySet) : this.Roundtrip(onlyPrioritySet);
		Assert.Equal(onlyPrioritySet, roundtripped);
		Assert.False(roundtripped!.NewTitle.IsSet);
		Assert.True(roundtripped.NewPriority.IsSet);
		Assert.Equal(3, roundtripped.NewPriority.Value);
		Assert.Equal(
			perfOverSchemaStability ? "{0:7,2:3}" : """{"Id":7,"NewPriority":3}""",
			this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		if (!perfOverSchemaStability)
		{
			Assert.True(this.DataMatchesSchema<UpdateMetadataRequest>(this.lastRoundtrippedMsgpack));
		}

		// Verify JSON schema marks only Id as required, not the omissible properties.
		JsonObject schema = this.Serializer.GetJsonSchema(GetShape<UpdateMetadataRequest>());
		JsonArray required = GetRequiredSchemaProperties<UpdateMetadataRequest>(schema);
		Assert.Equal(perfOverSchemaStability ? "0" : "Id", Assert.Single(required)!.GetValue<string>());

		// Verify missing required Id still fails deserialization, and error message only names Id.
		Sequence<byte> emptyMap = new();
		MessagePackWriter writer = new(emptyMap);
		writer.WriteMapHeader(0);
		writer.Flush();

		MessagePackSerializationException ex = async
			? await Assert.ThrowsAsync<MessagePackSerializationException>(() => this.Serializer.DeserializeAsync<UpdateMetadataRequest>(new MemoryStream(emptyMap.AsReadOnlySequence.ToArray()), this.TimeoutToken).AsTask())
			: Assert.Throws<MessagePackSerializationException>(() => this.Serializer.Deserialize<UpdateMetadataRequest>(emptyMap.AsReadOnlySequence, this.TimeoutToken));
		MessagePackSerializationException root = Assert.IsType<MessagePackSerializationException>(ex.GetBaseException());
		Assert.Equal(MessagePackSerializationException.ErrorCode.MissingRequiredProperty, root.Code);
		Assert.Contains(nameof(UpdateMetadataRequest.Id), root.Message);
		Assert.DoesNotContain(nameof(UpdateMetadataRequest.NewTitle), root.Message);
		Assert.DoesNotContain(nameof(UpdateMetadataRequest.NewPriority), root.Message);
	}

	[Test, MatrixDataSource]
	public async Task KeyedObject_MandatorySkipBeforeLaterProperty_EncodesAsIndexedMap(bool async)
	{
		this.Serializer = this.Serializer with
		{
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
				typeof(IOmissible).IsAssignableFrom(property.PropertyType.Type)
					? PropertySerializationBehavior.OmitDefaultValue
					: PropertySerializationBehavior.Default),
		};

		// Index 0 is unset while index 1 is set -> must switch to indexed map rather than serializing unset index 0.
		KeyedPatch middleSet = new(Omissible<string?>.Unset, 42, Omissible<int>.Unset);
		KeyedPatch? roundtripped = async ? await this.RoundtripAsync(middleSet) : this.Roundtrip(middleSet);
		Assert.Equal(middleSet, roundtripped);
		Assert.Equal("{1:42}", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// Verify schema only requires index 1.
		JsonObject schema = this.Serializer.GetJsonSchema(GetShape<KeyedPatch>());
		JsonArray required = GetRequiredSchemaProperties<KeyedPatch>(schema);
		Assert.Equal("1", Assert.Single(required)!.GetValue<string>());

		// Index 0 and 1 set, trailing index 2 unset -> compact truncated array.
		KeyedPatch trailingUnset = new(new Omissible<string?>("hi"), 42, Omissible<int>.Unset);
		roundtripped = async ? await this.RoundtripAsync(trailingUnset) : this.Roundtrip(trailingUnset);
		Assert.Equal(trailingUnset, roundtripped);
		Assert.Equal("""["hi",42]""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		Assert.True(this.DataMatchesSchema<KeyedPatch>(this.lastRoundtrippedMsgpack));

		// All properties unset on all-omissible keyed record -> empty array.
		KeyedAllOmissible allUnset = new(Omissible<string?>.Unset, Omissible<int>.Unset);
		KeyedAllOmissible? allUnsetRoundtripped = async ? await this.RoundtripAsync(allUnset) : this.Roundtrip(allUnset);
		Assert.Equal(allUnset, allUnsetRoundtripped);
		Assert.Equal("[]", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		Assert.True(this.DataMatchesSchema<KeyedAllOmissible>(this.lastRoundtrippedMsgpack));
	}

	[Test, MatrixDataSource]
	public async Task SparseRequiredKeys_WithoutPolicy_PreserveMapCompaction(bool async)
	{
		this.Serializer = this.Serializer with
		{
			SerializeDefaultValues = SerializeDefaultValuesPolicy.Required,
		};

		SparseRequiredKeyed value = new() { First = 1, Last = 2 };
		SparseRequiredKeyed? roundtripped = async ? await this.RoundtripAsync(value) : this.Roundtrip(value);
		Assert.Equal(value, roundtripped);
		Assert.Equal("{0:1,1000:2}", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test, MatrixDataSource]
	public async Task KeyedObjectWithUnusedData_ArrayAndMapEncoding_WithPolicy(bool async)
	{
		this.Serializer = this.Serializer with
		{
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
				typeof(IOmissible).IsAssignableFrom(property.PropertyType.Type)
					? PropertySerializationBehavior.OmitDefaultValue
					: PropertySerializationBehavior.Default),
		};

		// Array encoding with a true per-property predicate and preserved trailing unknown key > known property count.
		Sequence<byte> singleInput = new();
		MessagePackWriter singleWriter = new(singleInput);
		singleWriter.WriteArrayHeader(2);
		singleWriter.Write("hello");
		singleWriter.Write(99);
		singleWriter.Flush();

		SingleKeyedWithUnused? single = async
			? await this.Serializer.DeserializeAsync<SingleKeyedWithUnused>(new MemoryStream(singleInput.AsReadOnlySequence.ToArray()), this.TimeoutToken)
			: this.Serializer.Deserialize<SingleKeyedWithUnused>(singleInput.AsReadOnlySequence, this.TimeoutToken);
		Assert.NotNull(single);
		Assert.Equal(new Omissible<string?>("hello"), single.First);

		SingleKeyedWithUnused? singleRoundtripped = async ? await this.RoundtripAsync(single) : this.Roundtrip(single);
		Assert.NotNull(singleRoundtripped);
		Assert.Equal(single.First, singleRoundtripped.First);
		Assert.Equal("""["hello",99]""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// Map encoding forced by skipping known key 0 while retaining known key 1 and preserved unknown key 2.
		Sequence<byte> mapInput = new();
		MessagePackWriter mapWriter = new(mapInput);
		mapWriter.WriteArrayHeader(3);
		mapWriter.Write("drop");
		mapWriter.Write(42);
		mapWriter.Write("extra");
		mapWriter.Flush();

		KeyedWithUnused? keyed = async
			? await this.Serializer.DeserializeAsync<KeyedWithUnused>(new MemoryStream(mapInput.AsReadOnlySequence.ToArray()), this.TimeoutToken)
			: this.Serializer.Deserialize<KeyedWithUnused>(mapInput.AsReadOnlySequence, this.TimeoutToken);
		Assert.NotNull(keyed);
		keyed.First = Omissible<string?>.Unset;

		KeyedWithUnused? keyedRoundtripped = async ? await this.RoundtripAsync(keyed) : this.Roundtrip(keyed);
		Assert.NotNull(keyedRoundtripped);
		Assert.False(keyedRoundtripped.First.IsSet);
		Assert.Equal(42, keyedRoundtripped.Second);
		Assert.Equal("""{1:42,2:"extra"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// Re-serializing the round-tripped object confirms the preserved unknown entry survived map round-tripping once.
		_ = async ? await this.RoundtripAsync(keyedRoundtripped) : this.Roundtrip(keyedRoundtripped);
		Assert.Equal("""{1:42,2:"extra"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// Map encoding with an async-preferring known property at key 1 followed by preserved unknown key 2.
		Sequence<byte> asyncPropInput = new();
		MessagePackWriter asyncPropWriter = new(asyncPropInput);
		asyncPropWriter.WriteArrayHeader(3);
		asyncPropWriter.Write("drop");
		asyncPropWriter.WriteMapHeader(2);
		asyncPropWriter.Write(nameof(NonEmptyStringsRecord.Id));
		asyncPropWriter.Write(7);
		asyncPropWriter.Write(nameof(NonEmptyStringsRecord.Label));
		asyncPropWriter.Write("tag");
		asyncPropWriter.Write("extra");
		asyncPropWriter.Flush();

		KeyedWithAsyncPropertyAndUnused? keyedAsync = async
			? await this.Serializer.DeserializeAsync<KeyedWithAsyncPropertyAndUnused>(new MemoryStream(asyncPropInput.AsReadOnlySequence.ToArray()), this.TimeoutToken)
			: this.Serializer.Deserialize<KeyedWithAsyncPropertyAndUnused>(asyncPropInput.AsReadOnlySequence, this.TimeoutToken);
		Assert.NotNull(keyedAsync);
		keyedAsync.First = Omissible<string?>.Unset;

		KeyedWithAsyncPropertyAndUnused? keyedAsyncRoundtripped = async ? await this.RoundtripAsync(keyedAsync) : this.Roundtrip(keyedAsync);
		Assert.NotNull(keyedAsyncRoundtripped);
		Assert.False(keyedAsyncRoundtripped.First.IsSet);
		Assert.Equal(new NonEmptyStringsRecord(7, "tag"), keyedAsyncRoundtripped.Nested);
		Assert.Equal("""{1:{"Id":7,"Label":"tag"},2:"extra"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test, MatrixDataSource]
	public async Task UntypedPredicate_ConditionallyOmitsProperties(bool async)
	{
		this.Serializer = this.Serializer with
		{
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
			{
				if (property.DeclaringType.Type == typeof(Order) && property.Name == nameof(Order.DiscountReason))
				{
					return PropertySerializationBehavior.When((obj, value) => ((Order)obj).Discount > 0 && value is not null);
				}

				if (typeof(IOmissible).IsAssignableFrom(property.PropertyType.Type))
				{
					return PropertySerializationBehavior.When((_, value) => value is not IOmissible { IsSet: false });
				}

				return PropertySerializationBehavior.Default;
			}),
		};

		Order noDiscount = new(1, 0m, "ignored");
		Order? roundtripped = async ? await this.RoundtripAsync(noDiscount) : this.Roundtrip(noDiscount);
		Assert.Equal(new Order(1, 0m, null), roundtripped);
		Assert.Equal("""{"Id":1,"Discount":0}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		Order withDiscount = new(2, 5m, "promo");
		roundtripped = async ? await this.RoundtripAsync(withDiscount) : this.Roundtrip(withDiscount);
		Assert.Equal(withDiscount, roundtripped);
		Assert.Equal("""{"Id":2,"Discount":5,"DiscountReason":"promo"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		UpdateMetadataRequest unset = new(3, Omissible<string?>.Unset, new Omissible<int>(9));
		UpdateMetadataRequest? unsetRoundtripped = async ? await this.RoundtripAsync(unset) : this.Roundtrip(unset);
		Assert.Equal(unset, unsetRoundtripped);
		Assert.Equal("""{"Id":3,"NewPriority":9}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test, MatrixDataSource]
	public async Task TypedPredicate_SupportsClassStructInterfaceAndVisitor(bool async)
	{
		this.Serializer = this.Serializer with
		{
			PropertySerializationPolicy = new TypedPredicatePolicy(),
		};

		// Concrete class
		Order noDiscount = new(1, 0m, "ignored");
		Order? orderResult = async ? await this.RoundtripAsync(noDiscount) : this.Roundtrip(noDiscount);
		Assert.Equal(new Order(1, 0m, null), orderResult);
		Assert.Equal("""{"Id":1,"Discount":0}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// Concrete struct (no boxing)
		StructOrder structNoDiscount = new(10, 0m, "ignored");
		StructOrder structResult = async ? await this.RoundtripAsync(structNoDiscount) : this.Roundtrip(structNoDiscount);
		Assert.Equal(new StructOrder(10, 0m, null), structResult);
		Assert.Equal("""{"Id":10,"Discount":0}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		StructOrder structWithDiscount = new(10, 2.5m, "loyalty");
		structResult = async ? await this.RoundtripAsync(structWithDiscount) : this.Roundtrip(structWithDiscount);
		Assert.Equal(structWithDiscount, structResult);
		Assert.Equal("""{"Id":10,"Discount":2.5,"DiscountReason":"loyalty"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// Contravariant interface on reference type
		AuditedDocument withoutAudit = new(5, false, "secret");
		AuditedDocument? auditResult = async ? await this.RoundtripAsync(withoutAudit) : this.Roundtrip(withoutAudit);
		Assert.Equal(new AuditedDocument(5, false, null), auditResult);
		Assert.Equal("""{"Id":5,"IncludeAudit":false}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		AuditedDocument withAudit = new(5, true, "approved");
		auditResult = async ? await this.RoundtripAsync(withAudit) : this.Roundtrip(withAudit);
		Assert.Equal(withAudit, auditResult);
		Assert.Equal("""{"Id":5,"IncludeAudit":true,"AuditNote":"approved"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// Interface predicate on value type (struct implementing IAuditable)
		StructAuditedDocument structWithoutAudit = new(6, false, "secret");
		StructAuditedDocument structAuditResult = async ? await this.RoundtripAsync(structWithoutAudit) : this.Roundtrip(structWithoutAudit);
		Assert.Equal(new StructAuditedDocument(6, false, null), structAuditResult);
		Assert.Equal("""{"Id":6,"IncludeAudit":false}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		StructAuditedDocument structWithAudit = new(6, true, "approved");
		structAuditResult = async ? await this.RoundtripAsync(structWithAudit) : this.Roundtrip(structWithAudit);
		Assert.Equal(structWithAudit, structAuditResult);
		Assert.Equal("""{"Id":6,"IncludeAudit":true,"AuditNote":"approved"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// TypeShapeVisitor-built zero-boxing property getter predicate (non-empty strings only on NonEmptyStringsRecord)
		NonEmptyStringsRecord emptyLabel = new(1, string.Empty);
		NonEmptyStringsRecord? labelResult = async ? await this.RoundtripAsync(emptyLabel) : this.Roundtrip(emptyLabel);
		Assert.Equal(new NonEmptyStringsRecord(1, null), labelResult);
		Assert.Equal("""{"Id":1}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		NonEmptyStringsRecord nonEmptyLabel = new(1, "tag");
		labelResult = async ? await this.RoundtripAsync(nonEmptyLabel) : this.Roundtrip(nonEmptyLabel);
		Assert.Equal(nonEmptyLabel, labelResult);
		Assert.Equal("""{"Id":1,"Label":"tag"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test]
	public void TypedPredicate_IncompatibleDeclaringType_Throws()
	{
		this.Serializer = this.Serializer with
		{
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((_, _) =>
				PropertySerializationBehavior.When<Order>(o => o.Discount > 0)),
		};

		MessagePackSerializationException ex = Assert.Throws<MessagePackSerializationException>(() =>
			this.Serializer.Serialize(new AuditedDocument(1, true, "note"), this.TimeoutToken));
		Assert.Contains(nameof(Order), ex.GetBaseException().Message);
		Assert.Contains(nameof(AuditedDocument), ex.GetBaseException().Message);
	}

	[Test, MatrixDataSource]
	public async Task AlwaysSerialize_OverridesGlobalSerializeDefaultValuesNever(bool async)
	{
		this.Serializer = this.Serializer with
		{
			SerializeDefaultValues = SerializeDefaultValuesPolicy.Never,
			DeserializeDefaultValues = DeserializeDefaultValuesPolicy.AllowMissingValuesForRequiredProperties,
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
				property.Name == nameof(Order.Id)
					? PropertySerializationBehavior.AlwaysSerialize
					: PropertySerializationBehavior.Default),
		};

		Order defaults = new(0, 0m, null);
		Order? roundtripped = async ? await this.RoundtripAsync(defaults) : this.Roundtrip(defaults);
		Assert.Equal(defaults, roundtripped);
		Assert.Equal("""{"Id":0}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		JsonObject schema = this.Serializer.GetJsonSchema(GetShape<Order>());
		JsonArray required = GetRequiredSchemaProperties<Order>(schema);
		Assert.Equal(nameof(Order.Id), Assert.Single(required)!.GetValue<string>());
	}

	[Test, MatrixDataSource]
	public async Task NeverSerialize_OmitsWithoutCallingGetter_StillDeserializesIfPresent(bool async)
	{
		this.Serializer = this.Serializer with
		{
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
				property.Name == nameof(TypeWithThrowingGetter.Secret)
					? PropertySerializationBehavior.NeverSerialize
					: PropertySerializationBehavior.Default),
		};

		TypeWithThrowingGetter obj = new(42, "hidden");
		TypeWithThrowingGetter? roundtripped = async ? await this.RoundtripAsync(obj) : this.Roundtrip(obj);
		Assert.NotNull(roundtripped);
		Assert.Equal(42, roundtripped.Id);
		Assert.Null(roundtripped.ReadSecret());
		Assert.Equal("""{"Id":42}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// When the key is present in the incoming stream, deserialization still populates it.
		Sequence<byte> withSecret = new();
		MessagePackWriter writer = new(withSecret);
		writer.WriteMapHeader(2);
		writer.Write(nameof(TypeWithThrowingGetter.Id));
		writer.Write(42);
		writer.Write(nameof(TypeWithThrowingGetter.Secret));
		writer.Write("from-wire");
		writer.Flush();

		TypeWithThrowingGetter? deserialized = async
			? await this.Serializer.DeserializeAsync<TypeWithThrowingGetter>(new MemoryStream(withSecret.AsReadOnlySequence.ToArray()), this.TimeoutToken)
			: this.Serializer.Deserialize<TypeWithThrowingGetter>(withSecret.AsReadOnlySequence, this.TimeoutToken);
		Assert.NotNull(deserialized);
		Assert.Equal("from-wire", deserialized.ReadSecret());
	}

	[Test, MatrixDataSource]
	public async Task KeyedNeverSerializeGetter_WithUnusedDataAtSameIndex_DoesNotInvokeGetter(bool async)
	{
		this.Serializer = this.Serializer with
		{
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
				property.Name == nameof(KeyedThrowingGetterWithUnused.SecretItems)
					? PropertySerializationBehavior.NeverSerialize
					: PropertySerializationBehavior.Default),
		};

		Sequence<byte> input = new();
		MessagePackWriter writer = new(input);
		writer.WriteArrayHeader(3);
		writer.WriteArrayHeader(1);
		writer.Write("from-wire");
		writer.Write(42);
		writer.Write("extra");
		writer.Flush();

		KeyedThrowingGetterWithUnused? deserialized = async
			? await this.Serializer.DeserializeAsync<KeyedThrowingGetterWithUnused>(new MemoryStream(input.AsReadOnlySequence.ToArray()), this.TimeoutToken)
			: this.Serializer.Deserialize<KeyedThrowingGetterWithUnused>(input.AsReadOnlySequence, this.TimeoutToken);
		Assert.NotNull(deserialized);
		Assert.Equal(42, deserialized.Value);

		KeyedThrowingGetterWithUnused? roundtripped = async ? await this.RoundtripAsync(deserialized) : this.Roundtrip(deserialized);
		Assert.NotNull(roundtripped);
		Assert.Equal(42, roundtripped.Value);
		Assert.Equal("""{1:42,2:"extra"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// Trailing NeverSerialize getter-only collection at key 1 with preserved wire data at key 1 must not be re-emitted.
		Sequence<byte> trailingInput = new();
		MessagePackWriter trailingWriter = new(trailingInput);
		trailingWriter.WriteArrayHeader(2);
		trailingWriter.Write(42);
		trailingWriter.WriteArrayHeader(1);
		trailingWriter.Write("secret");
		trailingWriter.Flush();

		KeyedTrailingNeverSerializeWithUnused? trailingDeserialized = async
			? await this.Serializer.DeserializeAsync<KeyedTrailingNeverSerializeWithUnused>(new MemoryStream(trailingInput.AsReadOnlySequence.ToArray()), this.TimeoutToken)
			: this.Serializer.Deserialize<KeyedTrailingNeverSerializeWithUnused>(trailingInput.AsReadOnlySequence, this.TimeoutToken);
		Assert.NotNull(trailingDeserialized);
		Assert.Equal(42, trailingDeserialized.Value);

		KeyedTrailingNeverSerializeWithUnused? trailingRoundtripped = async ? await this.RoundtripAsync(trailingDeserialized) : this.Roundtrip(trailingDeserialized);
		Assert.NotNull(trailingRoundtripped);
		Assert.Equal(42, trailingRoundtripped.Value);
		Assert.Equal("{0:42}", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test, MatrixDataSource]
	public async Task MapNeverSerializeGetter_WithUnusedData_FiltersOmittedPropertyAndPreservesUnknownFields(bool async)
	{
		this.Serializer = this.Serializer with
		{
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
				property.Name == nameof(MapThrowingGetterWithUnused.SecretItems)
					? PropertySerializationBehavior.NeverSerialize
					: PropertySerializationBehavior.Default),
		};

		// Incoming map carries both the getter-only NeverSerialize property and a genuinely unknown field.
		Sequence<byte> input = new();
		MessagePackWriter writer = new(input);
		writer.WriteMapHeader(3);
		writer.Write(nameof(MapThrowingGetterWithUnused.Value));
		writer.Write(42);
		writer.Write(nameof(MapThrowingGetterWithUnused.SecretItems));
		writer.WriteArrayHeader(1);
		writer.Write("secret");
		writer.Write("Extra");
		writer.Write("keep");
		writer.Flush();

		MapThrowingGetterWithUnused? deserialized = async
			? await this.Serializer.DeserializeAsync<MapThrowingGetterWithUnused>(new MemoryStream(input.AsReadOnlySequence.ToArray()), this.TimeoutToken)
			: this.Serializer.Deserialize<MapThrowingGetterWithUnused>(input.AsReadOnlySequence, this.TimeoutToken);
		Assert.NotNull(deserialized);
		Assert.Equal(42, deserialized.Value);

		MapThrowingGetterWithUnused? roundtripped = async ? await this.RoundtripAsync(deserialized) : this.Roundtrip(deserialized);
		Assert.NotNull(roundtripped);
		Assert.Equal(42, roundtripped.Value);
		Assert.Equal("""{"Value":42,"Extra":"keep"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// When the only preserved entry was the NeverSerialize property, the output map contains only the known included property.
		Sequence<byte> onlySecretInput = new();
		MessagePackWriter onlySecretWriter = new(onlySecretInput);
		onlySecretWriter.WriteMapHeader(2);
		onlySecretWriter.Write(nameof(MapThrowingGetterWithUnused.Value));
		onlySecretWriter.Write(42);
		onlySecretWriter.Write(nameof(MapThrowingGetterWithUnused.SecretItems));
		onlySecretWriter.WriteArrayHeader(1);
		onlySecretWriter.Write("secret");
		onlySecretWriter.Flush();

		MapThrowingGetterWithUnused? onlySecretDeserialized = async
			? await this.Serializer.DeserializeAsync<MapThrowingGetterWithUnused>(new MemoryStream(onlySecretInput.AsReadOnlySequence.ToArray()), this.TimeoutToken)
			: this.Serializer.Deserialize<MapThrowingGetterWithUnused>(onlySecretInput.AsReadOnlySequence, this.TimeoutToken);
		Assert.NotNull(onlySecretDeserialized);

		_ = async ? await this.RoundtripAsync(onlySecretDeserialized) : this.Roundtrip(onlySecretDeserialized);
		Assert.Equal("""{"Value":42}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test, MatrixDataSource]
	public async Task RequiredInitProperties_WithOmitDefaultValue_RoundtripsAndUpdatesSchema(bool async, bool perfOverSchemaStability)
	{
		this.Serializer = this.Serializer with
		{
			PerfOverSchemaStability = perfOverSchemaStability,
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
				typeof(IOmissible).IsAssignableFrom(property.PropertyType.Type)
					? PropertySerializationBehavior.OmitDefaultValue
					: PropertySerializationBehavior.Default),
		};

		RequiredInitPatch unset = new() { Id = 7, Title = Omissible<string?>.Unset };
		RequiredInitPatch? roundtripped = async ? await this.RoundtripAsync(unset) : this.Roundtrip(unset);
		Assert.Equal(unset, roundtripped);
		Assert.Equal(
			perfOverSchemaStability ? "[7]" : """{"Id":7}""",
			this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		JsonObject schema = this.Serializer.GetJsonSchema(GetShape<RequiredInitPatch>());
		JsonArray required = GetRequiredSchemaProperties<RequiredInitPatch>(schema);
		Assert.Equal(perfOverSchemaStability ? "0" : nameof(RequiredInitPatch.Id), Assert.Single(required)!.GetValue<string>());
	}

	[Test]
	public void IgnoredComputedProperty_DoesNotInvokePolicy()
	{
		List<string> observedProperties = [];
		this.Serializer = this.Serializer with
		{
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
			{
				observedProperties.Add(property.Name);
				return PropertySerializationBehavior.Default;
			}),
		};

		TypeWithComputedProperty? roundtripped = this.Roundtrip(new TypeWithComputedProperty { Value = 5 });
		Assert.NotNull(roundtripped);
		Assert.Equal(5, roundtripped.Value);
		Assert.Equal([nameof(TypeWithComputedProperty.Value)], observedProperties);
	}

	[Test, MatrixDataSource]
	public async Task AllowMissingOnDeserialize_CanBeOverriddenIndependently(bool async)
	{
		// Case 1: OmitDefaultValue with AllowMissingOnDeserialize = false still rejects missing value on read.
		this.Serializer = this.Serializer with
		{
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
				property.Name == nameof(Order.DiscountReason)
					? PropertySerializationBehavior.OmitDefaultValue with { AllowMissingOnDeserialize = false }
					: PropertySerializationBehavior.Default),
		};

		byte[] bytes = this.Serializer.Serialize(new Order(1, 0m, null), this.TimeoutToken);
		Assert.Equal("""{"Id":1,"Discount":0}""", this.Serializer.ConvertToJson(bytes));

		MessagePackSerializationException missingEx = async
			? await Assert.ThrowsAsync<MessagePackSerializationException>(() => this.Serializer.DeserializeAsync<Order>(new MemoryStream(bytes), this.TimeoutToken).AsTask())
			: Assert.Throws<MessagePackSerializationException>(() => this.Serializer.Deserialize<Order>(bytes, this.TimeoutToken));
		Assert.Equal(MessagePackSerializationException.ErrorCode.MissingRequiredProperty, Assert.IsType<MessagePackSerializationException>(missingEx.GetBaseException()).Code);

		// Case 2: Default with AllowMissingOnDeserialize = true keeps serializing the property,
		// allows missing on read, omits it from JSON schema required, and still rejects explicit nil for non-nullable ref types.
		this.Serializer = this.Serializer with
		{
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
				property.Name == nameof(RequiredNonNullRecord.AddedLater)
					? PropertySerializationBehavior.Default with { AllowMissingOnDeserialize = true }
					: PropertySerializationBehavior.Default),
		};

		RequiredNonNullRecord full = new(1, "value");
		RequiredNonNullRecord? roundtripped = async ? await this.RoundtripAsync(full) : this.Roundtrip(full);
		Assert.Equal(full, roundtripped);
		Assert.Equal("""{"Id":1,"AddedLater":"value"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// Missing AddedLater succeeds.
		Sequence<byte> missingAddedLater = new();
		MessagePackWriter writer = new(missingAddedLater);
		writer.WriteMapHeader(1);
		writer.Write(nameof(RequiredNonNullRecord.Id));
		writer.Write(1);
		writer.Flush();

		RequiredNonNullRecord? evolved = async
			? await this.Serializer.DeserializeAsync<RequiredNonNullRecord>(new MemoryStream(missingAddedLater.AsReadOnlySequence.ToArray()), this.TimeoutToken)
			: this.Serializer.Deserialize<RequiredNonNullRecord>(missingAddedLater.AsReadOnlySequence, this.TimeoutToken);
		Assert.Equal(new RequiredNonNullRecord(1, null!), evolved);

		// Explicit nil for non-nullable AddedLater is still rejected.
		Sequence<byte> explicitNil = new();
		MessagePackWriter nilWriter = new(explicitNil);
		nilWriter.WriteMapHeader(2);
		nilWriter.Write(nameof(RequiredNonNullRecord.Id));
		nilWriter.Write(1);
		nilWriter.Write(nameof(RequiredNonNullRecord.AddedLater));
		nilWriter.WriteNil();
		nilWriter.Flush();

		MessagePackSerializationException nilEx = async
			? await Assert.ThrowsAsync<MessagePackSerializationException>(() => this.Serializer.DeserializeAsync<RequiredNonNullRecord>(new MemoryStream(explicitNil.AsReadOnlySequence.ToArray()), this.TimeoutToken).AsTask())
			: Assert.Throws<MessagePackSerializationException>(() => this.Serializer.Deserialize<RequiredNonNullRecord>(explicitNil.AsReadOnlySequence, this.TimeoutToken));
		Assert.Equal(MessagePackSerializationException.ErrorCode.DisallowedNullValue, Assert.IsType<MessagePackSerializationException>(nilEx.GetBaseException()).Code);

		// Schema excludes AddedLater from required.
		JsonObject schema = this.Serializer.GetJsonSchema(GetShape<RequiredNonNullRecord>());
		JsonArray required = GetRequiredSchemaProperties<RequiredNonNullRecord>(schema);
		Assert.Equal(nameof(RequiredNonNullRecord.Id), Assert.Single(required)!.GetValue<string>());
	}

	[Test]
	public void OmitDefaultValue_HonorsDefaultValueAttributeAndConstructorDefault()
	{
		this.Serializer = this.Serializer with
		{
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
				property.Name is nameof(DefaultsContainer.Attributed) or nameof(DefaultsContainer.CtorDefault)
					? PropertySerializationBehavior.OmitDefaultValue
					: PropertySerializationBehavior.Default),
		};

		DefaultsContainer atDefaults = new("Blue") { Attributed = 42, Regular = 0 };
		DefaultsContainer? roundtripped = this.Roundtrip(atDefaults);
		Assert.Equal(atDefaults, roundtripped);
		Assert.Equal("""{"Regular":0}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		DefaultsContainer nonDefaults = new("Red") { Attributed = 0, Regular = 0 };
		roundtripped = this.Roundtrip(nonDefaults);
		Assert.Equal(nonDefaults, roundtripped);
		Assert.Equal("""{"CtorDefault":"Red","Attributed":0,"Regular":0}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test, MatrixDataSource]
	public async Task MutableDefaultConstructorType_WithPolicy(bool async, bool keyed)
	{
		this.Serializer = this.Serializer with
		{
			PerfOverSchemaStability = keyed,
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
				typeof(IOmissible).IsAssignableFrom(property.PropertyType.Type)
					? PropertySerializationBehavior.OmitDefaultValue
					: PropertySerializationBehavior.Default),
		};

		MutablePatch obj = new() { Id = 1, Title = Omissible<string?>.Unset, Count = new Omissible<int>(5) };
		MutablePatch? roundtripped = async ? await this.RoundtripAsync(obj) : this.Roundtrip(obj);
		Assert.NotNull(roundtripped);
		Assert.Equal(1, roundtripped.Id);
		Assert.False(roundtripped.Title.IsSet);
		Assert.True(roundtripped.Count.IsSet);
		Assert.Equal(5, roundtripped.Count.Value);
		Assert.Equal(
			keyed ? "{0:1,2:5}" : """{"Id":1,"Count":5}""",
			this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test]
	public void NullGuardsAndCacheInvalidation()
	{
		Assert.Throws<ArgumentNullException>(() => new DelegatePropertySerializationPolicy(null!));
		Assert.Throws<ArgumentNullException>(() => PropertySerializationBehavior.When((Func<object, object?, bool>)null!));
		Assert.Throws<ArgumentNullException>(() => PropertySerializationBehavior.When<Order>(null!));

		DelegatePropertySerializationPolicy policy = new((_, _) => PropertySerializationBehavior.Default);
		Assert.Throws<ArgumentNullException>(() => policy.GetBehavior(null!, null));

		// Serialize once without a policy to warm the cache, then set a policy and confirm cache resets.
		Order order = new(1, 0m, "ignored");
		this.Roundtrip(order);
		Assert.Equal("""{"Id":1,"Discount":0,"DiscountReason":"ignored"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		this.Serializer = this.Serializer with
		{
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
				property.Name == nameof(Order.DiscountReason)
					? PropertySerializationBehavior.When<Order>(o => o.Discount > 0)
					: PropertySerializationBehavior.Default),
		};

		this.Roundtrip(order);
		Assert.Equal("""{"Id":1,"Discount":0}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test]
	public void ConcurrentSerializationWithPolicy()
	{
		this.Serializer = this.Serializer with
		{
			PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
				typeof(IOmissible).IsAssignableFrom(property.PropertyType.Type)
					? PropertySerializationBehavior.OmitDefaultValue
					: PropertySerializationBehavior.Default),
		};

		Parallel.For(0, 32, i =>
		{
			UpdateMetadataRequest request = i % 2 == 0
				? new(i, Omissible<string?>.Unset, new Omissible<int>(i))
				: new(i, new Omissible<string?>($"title-{i}"), Omissible<int>.Unset);
			byte[] msgpack = this.Serializer.Serialize(request, this.TimeoutToken);
			UpdateMetadataRequest? deserialized = this.Serializer.Deserialize<UpdateMetadataRequest>(msgpack, this.TimeoutToken);
			Assert.Equal(request, deserialized);
		});
	}

	[Test]
	public async Task SerializerWithPropertySerializationPolicyIsCollectible()
	{
		WeakReference weakSerializer = CreateAndUseSerializer();
		for (int i = 0; i < 10 && weakSerializer.IsAlive; i++)
		{
			GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
			GC.WaitForPendingFinalizers();
			await Task.Yield();
		}

		Assert.False(weakSerializer.IsAlive);

		[MethodImpl(MethodImplOptions.NoInlining)]
		static WeakReference CreateAndUseSerializer()
		{
			MessagePackSerializer serializer = new()
			{
				PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
					typeof(IOmissible).IsAssignableFrom(property.PropertyType.Type)
						? PropertySerializationBehavior.OmitDefaultValue
						: PropertySerializationBehavior.Default),
			};
			byte[] bytes = serializer.Serialize(new UpdateMetadataRequest(1, Omissible<string?>.Unset, new Omissible<int>(2)));
			UpdateMetadataRequest? roundtripped = serializer.Deserialize<UpdateMetadataRequest>(bytes);
			Assert.Equal(new UpdateMetadataRequest(1, Omissible<string?>.Unset, new Omissible<int>(2)), roundtripped);
			return new WeakReference(serializer);
		}
	}

	[Test, MatrixDataSource]
	public async Task CapturingPredicateReturningTrueIsCollectible(bool async)
	{
		(WeakReference weakSerializer, WeakReference weakCaptured) = await CreateAndSerializeAsync(async, this.TimeoutToken);
		for (int i = 0; i < 10 && (weakSerializer.IsAlive || weakCaptured.IsAlive); i++)
		{
			GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
			GC.WaitForPendingFinalizers();
			await Task.Yield();
		}

		Assert.False(weakSerializer.IsAlive);
		Assert.False(weakCaptured.IsAlive);

		[MethodImpl(MethodImplOptions.NoInlining)]
		static async Task<(WeakReference Serializer, WeakReference Captured)> CreateAndSerializeAsync(bool async, CancellationToken cancellationToken)
		{
			object captured = new();
			MessagePackSerializer serializer = new()
			{
				PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
					property.DeclaringType.Type == typeof(Order) && property.Name == nameof(Order.DiscountReason)
						? PropertySerializationBehavior.When<Order>(o => captured is not null && o.Discount > 0)
						: PropertySerializationBehavior.Default),
			};

			Order order = new(1, 5m, "promo");
			if (async)
			{
				MemoryStream stream = new();
				await serializer.SerializeAsync(stream, order, cancellationToken);
				stream.Position = 0;
				Order? roundtripped = await serializer.DeserializeAsync<Order>(stream, cancellationToken);
				Assert.Equal(order, roundtripped);
			}
			else
			{
				byte[] bytes = serializer.Serialize(order, cancellationToken);
				Order? roundtripped = serializer.Deserialize<Order>(bytes, cancellationToken);
				Assert.Equal(order, roundtripped);
			}

			return (new WeakReference(serializer), new WeakReference(captured));
		}
	}

	private static JsonArray GetRequiredSchemaProperties<T>(JsonObject schema)
	{
		JsonObject defs = Assert.IsType<JsonObject>(schema["$defs"]);
		JsonObject typeSchema = Assert.IsType<JsonObject>(defs[typeof(T).FullName!]);
		return Assert.IsType<JsonArray>(typeSchema["required"]);
	}

	private static ITypeShape<T> GetShape<T>()
#if NET
		where T : IShapeable<T>
		=> T.GetTypeShape();
#else
		=> TypeShapeResolver.ResolveDynamicOrThrow<T>();
#endif

	[TypeShape(Marshaler = typeof(Omissible<>.Marshaler))]
	public readonly struct Omissible<T> : IOmissible, IEquatable<Omissible<T>>
	{
		public Omissible(T? value)
		{
			this.Value = value;
			this.IsSet = true;
		}

		public static Omissible<T> Unset => default;

		public bool IsSet { get; }

		public T? Value { get; }

		public bool Equals(Omissible<T> other) =>
			this.IsSet
				? other.IsSet && EqualityComparer<T?>.Default.Equals(this.Value, other.Value)
				: !other.IsSet;

		public override bool Equals(object? obj) => obj is Omissible<T> other && this.Equals(other);

		public override int GetHashCode() => this.IsSet ? EqualityComparer<T?>.Default.GetHashCode(this.Value!) : -1;

		internal sealed class Marshaler : IMarshaler<Omissible<T>, T>
		{
			public T? Marshal(Omissible<T> value) =>
				value.IsSet
					? value.Value
					: throw new InvalidOperationException("Unset omissible must be omitted from serialization.");

			public Omissible<T> Unmarshal(T? value) => new(value);
		}
	}

	[GenerateShape]
	public partial record struct StructOrder(int Id, decimal Discount, string? DiscountReason);

	[GenerateShape]
	public partial record struct StructAuditedDocument(int Id, bool IncludeAudit, string? AuditNote) : IAuditable;

	[GenerateShape]
	public partial record UpdateMetadataRequest(
		int Id,
		Omissible<string?> NewTitle,
		Omissible<int> NewPriority);

	[GenerateShape]
	public partial record KeyedPatch(
		[property: Key(0)] Omissible<string?> First,
		[property: Key(1)] int Second,
		[property: Key(2)] Omissible<int> Third);

	[GenerateShape]
	public partial record KeyedAllOmissible(
		[property: Key(0)] Omissible<string?> First,
		[property: Key(1)] Omissible<int> Second);

	[GenerateShape]
	public partial record Order(int Id, decimal Discount, string? DiscountReason);

	[GenerateShape]
	public partial record AuditedDocument(int Id, bool IncludeAudit, string? AuditNote) : IAuditable;

	[GenerateShape]
	public partial record NonEmptyStringsRecord(int Id, string? Label);

	[GenerateShape]
	public partial record RequiredNonNullRecord(int Id, string AddedLater);

	[GenerateShape]
	public partial class TypeWithThrowingGetter
	{
		private readonly string? secret;

		public TypeWithThrowingGetter(int id, string? secret)
		{
			this.Id = id;
			this.secret = secret;
		}

		public int Id { get; }

		public string? Secret => throw new InvalidOperationException("Getter should not be invoked when NeverSerialize is configured.");

		internal string? ReadSecret() => this.secret;
	}

	[GenerateShape]
	public partial record DefaultsContainer(string CtorDefault = "Blue")
	{
		[DefaultValue(42)]
		public int Attributed { get; init; } = 42;

		public int Regular { get; init; }
	}

	[GenerateShape]
	public partial class MutablePatch
	{
		public int Id { get; set; }

		public Omissible<string?> Title { get; set; }

		public Omissible<int> Count { get; set; }
	}

	[GenerateShape]
	public partial record SparseRequiredKeyed
	{
		[Key(0)]
		public required int First { get; init; }

		[Key(1000)]
		public required int Last { get; init; }
	}

	[GenerateShape]
	public partial class SingleKeyedWithUnused
	{
		[Key(0)]
		public Omissible<string?> First { get; set; }

		[PropertyShape]
		private UnusedDataPacket? UnusedData { get; set; }
	}

	[GenerateShape]
	public partial class KeyedWithUnused
	{
		[Key(0)]
		public Omissible<string?> First { get; set; }

		[Key(1)]
		public int Second { get; set; }

		[PropertyShape]
		private UnusedDataPacket? UnusedData { get; set; }
	}

	[GenerateShape]
	public partial class KeyedWithAsyncPropertyAndUnused
	{
		[Key(0)]
		public Omissible<string?> First { get; set; }

		[Key(1)]
		public NonEmptyStringsRecord? Nested { get; set; }

		[PropertyShape]
		private UnusedDataPacket? UnusedData { get; set; }
	}

	[GenerateShape]
	public partial class KeyedThrowingGetterWithUnused
	{
		public KeyedThrowingGetterWithUnused(int value)
		{
			this.Value = value;
		}

		[Key(0)]
		public List<string> SecretItems => throw new InvalidOperationException("Getter should not be invoked when NeverSerialize is configured.");

		[Key(1)]
		public int Value { get; }

		[PropertyShape]
		private UnusedDataPacket? UnusedData { get; set; }
	}

	[GenerateShape]
	public partial class KeyedTrailingNeverSerializeWithUnused
	{
		public KeyedTrailingNeverSerializeWithUnused(int value)
		{
			this.Value = value;
		}

		[Key(0)]
		public int Value { get; }

		[Key(1)]
		public List<string> SecretItems => throw new InvalidOperationException("Getter should not be invoked when NeverSerialize is configured.");

		[PropertyShape]
		private UnusedDataPacket? UnusedData { get; set; }
	}

	[GenerateShape]
	public partial class MapThrowingGetterWithUnused
	{
		public MapThrowingGetterWithUnused(int value)
		{
			this.Value = value;
		}

		public int Value { get; }

		public List<string> SecretItems => throw new InvalidOperationException("Getter should not be invoked when NeverSerialize is configured.");

		[PropertyShape]
		private UnusedDataPacket? UnusedData { get; set; }
	}

	[GenerateShape]
	public partial record RequiredInitPatch
	{
		public required int Id { get; init; }

		public required Omissible<string?> Title { get; init; }
	}

	[GenerateShape]
	public partial class TypeWithComputedProperty
	{
		public int Value { get; set; }

		public int Computed => this.Value * 2;
	}

	private sealed class TypedPredicatePolicy : TypeShapeVisitor, IPropertySerializationPolicy
	{
		public PropertySerializationBehavior GetBehavior(IPropertyShape propertyShape, IParameterShape? constructorParameterShape)
		{
			if (propertyShape.DeclaringType.Type == typeof(Order) && propertyShape.Name == nameof(Order.DiscountReason))
			{
				return PropertySerializationBehavior.When<Order>(o => o.Discount > 0);
			}

			if (propertyShape.DeclaringType.Type == typeof(StructOrder) && propertyShape.Name == nameof(StructOrder.DiscountReason))
			{
				return PropertySerializationBehavior.When<StructOrder>(o => o.Discount > 0);
			}

			if (typeof(IAuditable).IsAssignableFrom(propertyShape.DeclaringType.Type) && propertyShape.Name == nameof(AuditedDocument.AuditNote))
			{
				return PropertySerializationBehavior.When<IAuditable>(a => a.IncludeAudit);
			}

			if (propertyShape.DeclaringType.Type == typeof(NonEmptyStringsRecord) && propertyShape.PropertyType.Type == typeof(string))
			{
				return (PropertySerializationBehavior)propertyShape.Accept(this)!;
			}

			return PropertySerializationBehavior.Default;
		}

		public override object? VisitProperty<TDeclaringType, TPropertyType>(IPropertyShape<TDeclaringType, TPropertyType> propertyShape, object? state = null)
		{
			if (propertyShape is IPropertyShape<TDeclaringType, string?> stringProperty)
			{
				Getter<TDeclaringType, string?> getter = stringProperty.GetGetter();
				return PropertySerializationBehavior.When<TDeclaringType>(obj => !string.IsNullOrEmpty(getter(ref obj)));
			}

			return PropertySerializationBehavior.Default;
		}
	}
}
