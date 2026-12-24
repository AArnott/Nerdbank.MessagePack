// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

[Property("ShouldSerialize", "true")]
public partial class PropertySerializationPolicyTests : MessagePackSerializerTestBase
{
	private static readonly IPropertySerializationPolicy OmissiblePolicy = new DelegatePropertySerializationPolicy((property, _) =>
		typeof(IOmissible).IsAssignableFrom(property.PropertyType.Type)
			? PropertySerializationBehavior.OmitDefaultValue
			: PropertySerializationBehavior.Default);

	private delegate void WriteAction(ref MessagePackWriter writer);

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
			PropertySerializationPolicy = OmissiblePolicy,
		};

		// All omissible properties unset; non-omissible value type Id = 0 is still serialized.
		UpdateMetadataRequest allUnset = new(0, Omissible<string?>.Unset, Omissible<int>.Unset);
		Assert.Equal(allUnset, await this.RoundtripAsyncOrSync(allUnset, async));
		Assert.Equal(perfOverSchemaStability ? "[0]" : """{"Id":0}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		Assert.True(this.DataMatchesSchema<UpdateMetadataRequest>(this.lastRoundtrippedMsgpack));

		// Set to null and 0 (distinct from Unset — serialized transparently as null / 0).
		UpdateMetadataRequest setToDefaults = new(7, new Omissible<string?>(null), new Omissible<int>(0));
		UpdateMetadataRequest? roundtripped = await this.RoundtripAsyncOrSync(setToDefaults, async);
		Assert.Equal(setToDefaults, roundtripped);
		Assert.True(roundtripped!.NewTitle is { IsSet: true, Value: null } && roundtripped.NewPriority is { IsSet: true, Value: 0 });
		Assert.Equal(perfOverSchemaStability ? "[7,null,0]" : """{"Id":7,"NewTitle":null,"NewPriority":0}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// Both set to non-default values.
		UpdateMetadataRequest bothSet = new(7, new Omissible<string?>("hello"), new Omissible<int>(5));
		Assert.Equal(bothSet, await this.RoundtripAsyncOrSync(bothSet, async));
		Assert.Equal(perfOverSchemaStability ? """[7,"hello",5]""" : """{"Id":7,"NewTitle":"hello","NewPriority":5}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		Assert.True(this.DataMatchesSchema<UpdateMetadataRequest>(this.lastRoundtrippedMsgpack));

		// Middle omissible unset, later omissible set (forces integer-keyed map when array-encoded).
		UpdateMetadataRequest onlyPrioritySet = new(7, Omissible<string?>.Unset, new Omissible<int>(3));
		Assert.Equal(onlyPrioritySet, await this.RoundtripAsyncOrSync(onlyPrioritySet, async));
		Assert.Equal(perfOverSchemaStability ? "{0:7,2:3}" : """{"Id":7,"NewPriority":3}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		if (!perfOverSchemaStability)
		{
			Assert.True(this.DataMatchesSchema<UpdateMetadataRequest>(this.lastRoundtrippedMsgpack));
		}

		// JSON schema marks only Id as required, and missing Id still fails naming only Id.
		this.AssertSingleRequiredSchemaProperty<UpdateMetadataRequest>(perfOverSchemaStability ? "0" : "Id");
		byte[] emptyMap = Encode(static (ref MessagePackWriter w) => w.WriteMapHeader(0));
		MessagePackSerializationException ex = await Assert.ThrowsAsync<MessagePackSerializationException>(() => this.DeserializeAsyncOrSync<UpdateMetadataRequest>(emptyMap, async).AsTask());
		MessagePackSerializationException root = AssertErrorCode(ex, MessagePackSerializationException.ErrorCode.MissingRequiredProperty);
		Assert.Contains(nameof(UpdateMetadataRequest.Id), root.Message);
		Assert.DoesNotContain(nameof(UpdateMetadataRequest.NewTitle), root.Message);
		Assert.DoesNotContain(nameof(UpdateMetadataRequest.NewPriority), root.Message);
	}

	[Test, MatrixDataSource]
	public async Task KeyedObject_MandatorySkipBeforeLaterProperty_EncodesAsIndexedMap(bool async)
	{
		this.Serializer = this.Serializer with { PropertySerializationPolicy = OmissiblePolicy };

		// Leading unset before set key -> indexed map; schema requires only key 1.
		KeyedPatch middleSet = new(Omissible<string?>.Unset, 42, Omissible<int>.Unset);
		Assert.Equal(middleSet, await this.RoundtripAsyncOrSync(middleSet, async));
		Assert.Equal("{1:42}", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		this.AssertSingleRequiredSchemaProperty<KeyedPatch>("1");

		// Trailing unset -> compact truncated array.
		KeyedPatch trailingUnset = new(new Omissible<string?>("hi"), 42, Omissible<int>.Unset);
		Assert.Equal(trailingUnset, await this.RoundtripAsyncOrSync(trailingUnset, async));
		Assert.Equal("""["hi",42]""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		Assert.True(this.DataMatchesSchema<KeyedPatch>(this.lastRoundtrippedMsgpack));

		// All unset -> empty array.
		KeyedAllOmissible allUnset = new(Omissible<string?>.Unset, Omissible<int>.Unset);
		Assert.Equal(allUnset, await this.RoundtripAsyncOrSync(allUnset, async));
		Assert.Equal("[]", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		Assert.True(this.DataMatchesSchema<KeyedAllOmissible>(this.lastRoundtrippedMsgpack));
	}

	[Test, MatrixDataSource]
	public async Task SparseRequiredKeys_WithoutPolicy_PreserveMapCompaction(bool async)
	{
		this.Serializer = this.Serializer with { SerializeDefaultValues = SerializeDefaultValuesPolicy.Required };

		SparseRequiredKeyed value = new() { First = 1, Last = 2 };
		Assert.Equal(value, await this.RoundtripAsyncOrSync(value, async));
		Assert.Equal("{0:1,1000:2}", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test, MatrixDataSource]
	public async Task KeyedObjectWithUnusedData_ArrayAndMapEncoding_WithPolicy(bool async)
	{
		this.Serializer = this.Serializer with { PropertySerializationPolicy = OmissiblePolicy };

		byte[] input = Encode(static (ref MessagePackWriter w) =>
		{
			w.WriteArrayHeader(4);
			w.Write("hello");
			w.Write(42);
			w.WriteMapHeader(2);
			w.Write(nameof(NonEmptyStringsRecord.Id));
			w.Write(7);
			w.Write(nameof(NonEmptyStringsRecord.Label));
			w.Write("tag");
			w.Write("extra");
		});

		// Array encoding with conditional property true and trailing unknown index >= properties.Length.
		KeyedWithUnused obj = (await this.DeserializeAsyncOrSync<KeyedWithUnused>(input, async))!;
		Assert.Equal(new Omissible<string?>("hello"), obj.First);
		KeyedWithUnused arrayRoundtripped = (await this.RoundtripAsyncOrSync(obj, async))!;
		Assert.Equal(obj.First, arrayRoundtripped.First);
		Assert.Equal("""["hello",42,{"Id":7,"Label":"tag"},"extra"]""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// Skipping key 0 forces map encoding with sync key 1, async-preferring key 2, and preserved unknown key 3.
		obj.First = Omissible<string?>.Unset;
		KeyedWithUnused mapRoundtripped = (await this.RoundtripAsyncOrSync(obj, async))!;
		Assert.False(mapRoundtripped.First.IsSet);
		Assert.Equal(42, mapRoundtripped.Second);
		Assert.Equal(new NonEmptyStringsRecord(7, "tag"), mapRoundtripped.Nested);
		Assert.Equal("""{1:42,2:{"Id":7,"Label":"tag"},3:"extra"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// Re-serializing confirms preserved unknown key survived map round-tripping.
		_ = await this.RoundtripAsyncOrSync(mapRoundtripped, async);
		Assert.Equal("""{1:42,2:{"Id":7,"Label":"tag"},3:"extra"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test, MatrixDataSource]
	public async Task UntypedPredicate_ConditionallyOmitsProperties(bool async)
	{
		this.UsePolicy((property, _) =>
			property.DeclaringType.Type == typeof(Order) && property.Name == nameof(Order.DiscountReason)
				? PropertySerializationBehavior.When((obj, value) => ((Order)obj).Discount > 0 && value is not null)
				: typeof(IOmissible).IsAssignableFrom(property.PropertyType.Type)
					? PropertySerializationBehavior.When((_, value) => value is not IOmissible { IsSet: false })
					: PropertySerializationBehavior.Default);

		Assert.Equal(new Order(1, 0m, null), await this.RoundtripAsyncOrSync(new Order(1, 0m, "ignored"), async));
		Assert.Equal("""{"Id":1,"Discount":0}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		Order withDiscount = new(2, 5m, "promo");
		Assert.Equal(withDiscount, await this.RoundtripAsyncOrSync(withDiscount, async));
		Assert.Equal("""{"Id":2,"Discount":5,"DiscountReason":"promo"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		UpdateMetadataRequest unset = new(3, Omissible<string?>.Unset, new Omissible<int>(9));
		Assert.Equal(unset, await this.RoundtripAsyncOrSync(unset, async));
		Assert.Equal("""{"Id":3,"NewPriority":9}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test, MatrixDataSource]
	public async Task TypedPredicate_SupportsClassStructInterfaceAndVisitor(bool async)
	{
		this.Serializer = this.Serializer with { PropertySerializationPolicy = new TypedPredicatePolicy() };

		// Concrete class & struct (no boxing)
		Assert.Equal(new Order(1, 0m, null), await this.RoundtripAsyncOrSync(new Order(1, 0m, "ignored"), async));
		Assert.Equal("""{"Id":1,"Discount":0}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		Assert.Equal(new StructOrder(10, 0m, null), await this.RoundtripAsyncOrSync(new StructOrder(10, 0m, "ignored"), async));
		Assert.Equal("""{"Id":10,"Discount":0}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		StructOrder structWithDiscount = new(10, 2.5m, "loyalty");
		Assert.Equal(structWithDiscount, await this.RoundtripAsyncOrSync(structWithDiscount, async));
		Assert.Equal("""{"Id":10,"Discount":2.5,"DiscountReason":"loyalty"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// Interface predicate on reference type and value type
		Assert.Equal(new AuditedDocument(5, false, null), await this.RoundtripAsyncOrSync(new AuditedDocument(5, false, "secret"), async));
		Assert.Equal("""{"Id":5,"IncludeAudit":false}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		AuditedDocument withAudit = new(5, true, "approved");
		Assert.Equal(withAudit, await this.RoundtripAsyncOrSync(withAudit, async));
		Assert.Equal("""{"Id":5,"IncludeAudit":true,"AuditNote":"approved"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		Assert.Equal(new StructAuditedDocument(6, false, null), await this.RoundtripAsyncOrSync(new StructAuditedDocument(6, false, "secret"), async));
		Assert.Equal("""{"Id":6,"IncludeAudit":false}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		StructAuditedDocument structWithAudit = new(6, true, "approved");
		Assert.Equal(structWithAudit, await this.RoundtripAsyncOrSync(structWithAudit, async));
		Assert.Equal("""{"Id":6,"IncludeAudit":true,"AuditNote":"approved"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// TypeShapeVisitor-built zero-boxing property getter predicate
		Assert.Equal(new NonEmptyStringsRecord(1, null), await this.RoundtripAsyncOrSync(new NonEmptyStringsRecord(1, string.Empty), async));
		Assert.Equal("""{"Id":1}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		NonEmptyStringsRecord nonEmpty = new(1, "tag");
		Assert.Equal(nonEmpty, await this.RoundtripAsyncOrSync(nonEmpty, async));
		Assert.Equal("""{"Id":1,"Label":"tag"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test]
	public void TypedPredicate_IncompatibleDeclaringType_Throws()
	{
		this.UsePolicy((_, _) => PropertySerializationBehavior.When<Order>(o => o.Discount > 0));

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
		};
		this.UsePolicy((property, _) => property.Name == nameof(Order.Id) ? PropertySerializationBehavior.AlwaysSerialize : PropertySerializationBehavior.Default);

		Order defaults = new(0, 0m, null);
		Assert.Equal(defaults, await this.RoundtripAsyncOrSync(defaults, async));
		Assert.Equal("""{"Id":0}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		this.AssertSingleRequiredSchemaProperty<Order>(nameof(Order.Id));
	}

	[Test, MatrixDataSource]
	public async Task NeverSerialize_OmitsWithoutCallingGetter_StillDeserializesIfPresent(bool async)
	{
		this.UsePolicy((property, _) => property.Name == nameof(TypeWithThrowingGetter.Secret) ? PropertySerializationBehavior.NeverSerialize : PropertySerializationBehavior.Default);

		TypeWithThrowingGetter roundtripped = (await this.RoundtripAsyncOrSync(new TypeWithThrowingGetter(42, "hidden"), async))!;
		Assert.Equal(42, roundtripped.Id);
		Assert.Null(roundtripped.ReadSecret());
		Assert.Equal("""{"Id":42}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		byte[] withSecret = Encode(static (ref MessagePackWriter w) =>
		{
			w.WriteMapHeader(2);
			w.Write(nameof(TypeWithThrowingGetter.Id));
			w.Write(42);
			w.Write(nameof(TypeWithThrowingGetter.Secret));
			w.Write("from-wire");
		});
		TypeWithThrowingGetter deserialized = (await this.DeserializeAsyncOrSync<TypeWithThrowingGetter>(withSecret, async))!;
		Assert.Equal("from-wire", deserialized.ReadSecret());
	}

	[Test, MatrixDataSource]
	public async Task NeverSerializeGetter_WithUnusedData_DoesNotInvokeOrReEmit(bool async)
	{
		this.UsePolicy((property, _) => property.Name == nameof(KeyedThrowingGetterWithUnused.SecretItems) ? PropertySerializationBehavior.NeverSerialize : PropertySerializationBehavior.Default);

		// Keyed trailing overlap only: skippedPropertyOverlapsUnused alone must force map encoding.
		byte[] trailingInput = Encode(static (ref MessagePackWriter w) =>
		{
			w.WriteArrayHeader(2);
			w.Write(42);
			w.WriteArrayHeader(1);
			w.Write("secret");
		});
		KeyedThrowingGetterWithUnused trailing = (await this.DeserializeAsyncOrSync<KeyedThrowingGetterWithUnused>(trailingInput, async))!;
		Assert.Equal(42, (await this.RoundtripAsyncOrSync(trailing, async))!.Value);
		Assert.Equal("{0:42}", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// Keyed overlap before later unknown key: skips SecretItems while preserving unknown key 2.
		byte[] middleInput = Encode(static (ref MessagePackWriter w) =>
		{
			w.WriteArrayHeader(3);
			w.Write(42);
			w.WriteArrayHeader(1);
			w.Write("secret");
			w.Write("extra");
		});
		KeyedThrowingGetterWithUnused middle = (await this.DeserializeAsyncOrSync<KeyedThrowingGetterWithUnused>(middleInput, async))!;
		Assert.Equal(42, (await this.RoundtripAsyncOrSync(middle, async))!.Value);
		Assert.Equal("""{0:42,2:"extra"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		// Map: colliding UnusedDataPacket.Map entry is filtered while genuinely unknown fields are retained.
		byte[] mapWithExtra = Encode(static (ref MessagePackWriter w) =>
		{
			w.WriteMapHeader(3);
			w.Write(nameof(MapThrowingGetterWithUnused.Value));
			w.Write(42);
			w.Write(nameof(MapThrowingGetterWithUnused.SecretItems));
			w.WriteArrayHeader(1);
			w.Write("secret");
			w.Write("Extra");
			w.Write("keep");
		});
		MapThrowingGetterWithUnused mapObj = (await this.DeserializeAsyncOrSync<MapThrowingGetterWithUnused>(mapWithExtra, async))!;
		Assert.Equal(42, (await this.RoundtripAsyncOrSync(mapObj, async))!.Value);
		Assert.Equal("""{"Value":42,"Extra":"keep"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		byte[] mapOnlySecret = Encode(static (ref MessagePackWriter w) =>
		{
			w.WriteMapHeader(2);
			w.Write(nameof(MapThrowingGetterWithUnused.Value));
			w.Write(42);
			w.Write(nameof(MapThrowingGetterWithUnused.SecretItems));
			w.WriteArrayHeader(1);
			w.Write("secret");
		});
		_ = await this.RoundtripAsyncOrSync((await this.DeserializeAsyncOrSync<MapThrowingGetterWithUnused>(mapOnlySecret, async))!, async);
		Assert.Equal("""{"Value":42}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test, MatrixDataSource]
	public async Task RequiredInitProperties_WithOmitDefaultValue_RoundtripsAndUpdatesSchema(bool async, bool perfOverSchemaStability)
	{
		this.Serializer = this.Serializer with
		{
			PerfOverSchemaStability = perfOverSchemaStability,
			PropertySerializationPolicy = OmissiblePolicy,
		};

		RequiredInitPatch unset = new() { Id = 7, Title = Omissible<string?>.Unset };
		Assert.Equal(unset, await this.RoundtripAsyncOrSync(unset, async));
		Assert.Equal(perfOverSchemaStability ? "[7]" : """{"Id":7}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
		this.AssertSingleRequiredSchemaProperty<RequiredInitPatch>(perfOverSchemaStability ? "0" : nameof(RequiredInitPatch.Id));
	}

	[Test]
	public void IgnoredComputedProperty_DoesNotInvokePolicy()
	{
		List<string> observed = [];
		this.UsePolicy((property, _) =>
		{
			observed.Add(property.Name);
			return PropertySerializationBehavior.Default;
		});

		Assert.Equal(5, this.Roundtrip(new TypeWithComputedProperty { Value = 5 })!.Value);
		Assert.Equal([nameof(TypeWithComputedProperty.Value)], observed);
	}

	[Test, MatrixDataSource]
	public async Task AllowMissingOnDeserialize_CanBeOverriddenIndependently(bool async)
	{
		// OmitDefaultValue with AllowMissingOnDeserialize = false still rejects missing value on read.
		this.UsePolicy((property, _) =>
			property.Name == nameof(Order.DiscountReason)
				? PropertySerializationBehavior.OmitDefaultValue with { AllowMissingOnDeserialize = false }
				: PropertySerializationBehavior.Default);

		byte[] bytes = this.Serializer.Serialize(new Order(1, 0m, null), this.TimeoutToken);
		Assert.Equal("""{"Id":1,"Discount":0}""", this.Serializer.ConvertToJson(bytes));
		AssertErrorCode(
			await Assert.ThrowsAsync<MessagePackSerializationException>(() => this.DeserializeAsyncOrSync<Order>(bytes, async).AsTask()),
			MessagePackSerializationException.ErrorCode.MissingRequiredProperty);

		// Default with AllowMissingOnDeserialize = true keeps serializing, allows missing, updates schema, and still rejects explicit nil.
		this.UsePolicy((property, _) =>
			property.Name == nameof(RequiredNonNullRecord.AddedLater)
				? PropertySerializationBehavior.Default with { AllowMissingOnDeserialize = true }
				: PropertySerializationBehavior.Default);

		RequiredNonNullRecord full = new(1, "value");
		Assert.Equal(full, await this.RoundtripAsyncOrSync(full, async));
		Assert.Equal("""{"Id":1,"AddedLater":"value"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		byte[] missing = Encode(static (ref MessagePackWriter w) =>
		{
			w.WriteMapHeader(1);
			w.Write(nameof(RequiredNonNullRecord.Id));
			w.Write(1);
		});
		Assert.Equal(new RequiredNonNullRecord(1, null!), await this.DeserializeAsyncOrSync<RequiredNonNullRecord>(missing, async));

		byte[] explicitNil = Encode(static (ref MessagePackWriter w) =>
		{
			w.WriteMapHeader(2);
			w.Write(nameof(RequiredNonNullRecord.Id));
			w.Write(1);
			w.Write(nameof(RequiredNonNullRecord.AddedLater));
			w.WriteNil();
		});
		AssertErrorCode(
			await Assert.ThrowsAsync<MessagePackSerializationException>(() => this.DeserializeAsyncOrSync<RequiredNonNullRecord>(explicitNil, async).AsTask()),
			MessagePackSerializationException.ErrorCode.DisallowedNullValue);
		this.AssertSingleRequiredSchemaProperty<RequiredNonNullRecord>(nameof(RequiredNonNullRecord.Id));
	}

	[Test]
	public void OmitDefaultValue_HonorsDefaultValueAttributeAndConstructorDefault()
	{
		this.UsePolicy((property, _) =>
			property.Name is nameof(DefaultsContainer.Attributed) or nameof(DefaultsContainer.CtorDefault)
				? PropertySerializationBehavior.OmitDefaultValue
				: PropertySerializationBehavior.Default);

		DefaultsContainer atDefaults = new("Blue") { Attributed = 42, Regular = 0 };
		Assert.Equal(atDefaults, this.Roundtrip(atDefaults));
		Assert.Equal("""{"Regular":0}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		DefaultsContainer nonDefaults = new("Red") { Attributed = 0, Regular = 0 };
		Assert.Equal(nonDefaults, this.Roundtrip(nonDefaults));
		Assert.Equal("""{"CtorDefault":"Red","Attributed":0,"Regular":0}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test, MatrixDataSource]
	public async Task MutableDefaultConstructorType_WithPolicy(bool async, bool keyed)
	{
		this.Serializer = this.Serializer with { PerfOverSchemaStability = keyed, PropertySerializationPolicy = OmissiblePolicy };

		MutablePatch obj = new() { Id = 1, Title = Omissible<string?>.Unset, Count = new Omissible<int>(5) };
		MutablePatch roundtripped = (await this.RoundtripAsyncOrSync(obj, async))!;
		Assert.Equal(1, roundtripped.Id);
		Assert.False(roundtripped.Title.IsSet);
		Assert.True(roundtripped.Count is { IsSet: true, Value: 5 });
		Assert.Equal(keyed ? "{0:1,2:5}" : """{"Id":1,"Count":5}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test]
	public void NullGuardsAndCacheInvalidation()
	{
		Assert.Throws<ArgumentNullException>(() => new DelegatePropertySerializationPolicy(null!));
		Assert.Throws<ArgumentNullException>(() => PropertySerializationBehavior.When((Func<object, object?, bool>)null!));
		Assert.Throws<ArgumentNullException>(() => PropertySerializationBehavior.When<Order>(null!));
		Assert.Throws<ArgumentNullException>(() => new DelegatePropertySerializationPolicy((_, _) => PropertySerializationBehavior.Default).GetBehavior(null!, null));

		Order order = new(1, 0m, "ignored");
		this.Roundtrip(order);
		Assert.Equal("""{"Id":1,"Discount":0,"DiscountReason":"ignored"}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));

		this.UsePolicy((property, _) => property.Name == nameof(Order.DiscountReason) ? PropertySerializationBehavior.When<Order>(o => o.Discount > 0) : PropertySerializationBehavior.Default);
		this.Roundtrip(order);
		Assert.Equal("""{"Id":1,"Discount":0}""", this.Serializer.ConvertToJson(this.lastRoundtrippedMsgpack));
	}

	[Test]
	public void ConcurrentSerializationWithPolicy()
	{
		this.Serializer = this.Serializer with { PropertySerializationPolicy = OmissiblePolicy };

		Parallel.For(0, 32, i =>
		{
			UpdateMetadataRequest request = i % 2 == 0
				? new(i, Omissible<string?>.Unset, new Omissible<int>(i))
				: new(i, new Omissible<string?>($"title-{i}"), Omissible<int>.Unset);
			byte[] msgpack = this.Serializer.Serialize(request, this.TimeoutToken);
			Assert.Equal(request, this.Serializer.Deserialize<UpdateMetadataRequest>(msgpack, this.TimeoutToken));
		});
	}

	[Test, MatrixDataSource]
	public async Task SerializerAndCapturingPredicateAreCollectible(bool async)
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
				MaxAsyncBuffer = 0,
				PropertySerializationPolicy = new DelegatePropertySerializationPolicy((property, _) =>
					property.DeclaringType.Type == typeof(Order) && property.Name == nameof(Order.DiscountReason)
						? PropertySerializationBehavior.When<Order>(o => captured is not null && o.Discount > 0)
						: PropertySerializationBehavior.Default),
			};

			Order order = new(1, 5m, "promo");
			if (async)
			{
				Pipe pipe = new();
				await serializer.SerializeAsync(pipe.Writer, order, GetShape<Order>(), cancellationToken);
				await pipe.Writer.FlushAsync(cancellationToken);
				await pipe.Writer.CompleteAsync();
				Assert.Equal(order, await serializer.DeserializeAsync(pipe.Reader, GetShape<Order>(), cancellationToken));
				await pipe.Reader.CompleteAsync();
			}
			else
			{
				byte[] bytes = serializer.Serialize(order, cancellationToken);
				Assert.Equal(order, serializer.Deserialize<Order>(bytes, cancellationToken));
			}

			return (new WeakReference(serializer), new WeakReference(captured));
		}
	}

	private static byte[] Encode(WriteAction write)
	{
		Sequence<byte> seq = new();
		MessagePackWriter writer = new(seq);
		write(ref writer);
		writer.Flush();
		return seq.AsReadOnlySequence.ToArray();
	}

	private static MessagePackSerializationException AssertErrorCode(MessagePackSerializationException ex, MessagePackSerializationException.ErrorCode expected)
	{
		MessagePackSerializationException root = Assert.IsType<MessagePackSerializationException>(ex.GetBaseException());
		Assert.Equal(expected, root.Code);
		return root;
	}

	private static ITypeShape<T> GetShape<T>()
#if NET
		where T : IShapeable<T>
		=> T.GetTypeShape();
#else
		=> TypeShapeResolver.ResolveDynamicOrThrow<T>();
#endif

	private void UsePolicy(Func<IPropertyShape, IParameterShape?, PropertySerializationBehavior> resolver)
		=> this.Serializer = this.Serializer with { PropertySerializationPolicy = new DelegatePropertySerializationPolicy(resolver) };

	private void AssertSingleRequiredSchemaProperty<T>(string expected)
#if NET
		where T : IShapeable<T>
#endif
	{
		JsonObject schema = this.Serializer.GetJsonSchema(GetShape<T>());
		JsonObject defs = Assert.IsType<JsonObject>(schema["$defs"]);
		JsonObject typeSchema = Assert.IsType<JsonObject>(defs[typeof(T).FullName!]);
		Assert.Equal(expected, Assert.Single(Assert.IsType<JsonArray>(typeSchema["required"]))!.GetValue<string>());
	}

	private ValueTask<T?> RoundtripAsyncOrSync<T>(T value, bool async)
#if NET
		where T : IShapeable<T>
#endif
		=> async ? this.RoundtripAsync(value) : new(this.Roundtrip(value));

	private ValueTask<T?> DeserializeAsyncOrSync<T>(byte[] msgpack, bool async)
#if NET
		where T : IShapeable<T>
#endif
		=> async
			? this.Serializer.DeserializeAsync(PipeReader.Create(new(msgpack)), GetShape<T>(), this.TimeoutToken)
			: new(this.Serializer.Deserialize<T>(msgpack, this.TimeoutToken));

	[TypeShape(Marshaler = typeof(Omissible<>.Marshaler))]
	public readonly record struct Omissible<T> : IOmissible
	{
		public Omissible(T? value) => (this.Value, this.IsSet) = (value, true);

		public static Omissible<T> Unset => default;

		public bool IsSet { get; }

		public T? Value { get; }

		internal sealed class Marshaler : IMarshaler<Omissible<T>, T>
		{
			public T? Marshal(Omissible<T> value) => value.IsSet ? value.Value : throw new InvalidOperationException("Unset omissible must be omitted.");

			public Omissible<T> Unmarshal(T? value) => new(value);
		}
	}

	[GenerateShape]
	public partial record struct StructOrder(int Id, decimal Discount, string? DiscountReason);

	[GenerateShape]
	public partial record struct StructAuditedDocument(int Id, bool IncludeAudit, string? AuditNote) : IAuditable;

	[GenerateShape]
	public partial record UpdateMetadataRequest(int Id, Omissible<string?> NewTitle, Omissible<int> NewPriority);

	[GenerateShape]
	public partial record KeyedPatch([property: Key(0)] Omissible<string?> First, [property: Key(1)] int Second, [property: Key(2)] Omissible<int> Third);

	[GenerateShape]
	public partial record KeyedAllOmissible([property: Key(0)] Omissible<string?> First, [property: Key(1)] Omissible<int> Second);

	[GenerateShape]
	public partial record Order(int Id, decimal Discount, string? DiscountReason);

	[GenerateShape]
	public partial record AuditedDocument(int Id, bool IncludeAudit, string? AuditNote) : IAuditable;

	[GenerateShape]
	public partial record NonEmptyStringsRecord(int Id, string? Label);

	[GenerateShape]
	public partial record RequiredNonNullRecord(int Id, string AddedLater);

	[GenerateShape]
	public partial record DefaultsContainer(string CtorDefault = "Blue")
	{
		[DefaultValue(42)]
		public int Attributed { get; init; } = 42;

		public int Regular { get; init; }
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
	public partial record RequiredInitPatch
	{
		public required int Id { get; init; }

		public required Omissible<string?> Title { get; init; }
	}

	[GenerateShape]
	public partial class TypeWithThrowingGetter(int id, string? secret)
	{
		public int Id => id;

		public string? Secret => throw new InvalidOperationException("Getter should not be invoked.");

		internal string? ReadSecret() => secret;
	}

	[GenerateShape]
	public partial class MutablePatch
	{
		public int Id { get; set; }

		public Omissible<string?> Title { get; set; }

		public Omissible<int> Count { get; set; }
	}

	[GenerateShape]
	public partial class KeyedWithUnused
	{
		[Key(0)]
		public Omissible<string?> First { get; set; }

		[Key(1)]
		public int Second { get; set; }

		[Key(2)]
		public NonEmptyStringsRecord? Nested { get; set; }

		[PropertyShape]
		private UnusedDataPacket? UnusedData { get; set; }
	}

	[GenerateShape]
	public partial class KeyedThrowingGetterWithUnused(int value)
	{
		[Key(0)]
		public int Value => value;

		[Key(1)]
		public List<string> SecretItems => throw new InvalidOperationException("Getter should not be invoked.");

		[PropertyShape]
		private UnusedDataPacket? UnusedData { get; set; }
	}

	[GenerateShape]
	public partial class MapThrowingGetterWithUnused(int value)
	{
		public int Value => value;

		public List<string> SecretItems => throw new InvalidOperationException("Getter should not be invoked.");

		[PropertyShape]
		private UnusedDataPacket? UnusedData { get; set; }
	}

	[GenerateShape]
	public partial class TypeWithComputedProperty
	{
		public int Value { get; set; }

		public int Computed => this.Value * 2;
	}

	private sealed class TypedPredicatePolicy : TypeShapeVisitor, IPropertySerializationPolicy
	{
		public PropertySerializationBehavior GetBehavior(IPropertyShape propertyShape, IParameterShape? constructorParameterShape) => propertyShape switch
		{
			{ DeclaringType.Type: var t, Name: nameof(Order.DiscountReason) } when t == typeof(Order) => PropertySerializationBehavior.When<Order>(o => o.Discount > 0),
			{ DeclaringType.Type: var t, Name: nameof(StructOrder.DiscountReason) } when t == typeof(StructOrder) => PropertySerializationBehavior.When<StructOrder>(o => o.Discount > 0),
			{ DeclaringType.Type: var t, Name: nameof(AuditedDocument.AuditNote) } when typeof(IAuditable).IsAssignableFrom(t) => PropertySerializationBehavior.When<IAuditable>(a => a.IncludeAudit),
			{ DeclaringType.Type: var t, PropertyType.Type: var p } when t == typeof(NonEmptyStringsRecord) && p == typeof(string) => (PropertySerializationBehavior)propertyShape.Accept(this)!,
			_ => PropertySerializationBehavior.Default,
		};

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
