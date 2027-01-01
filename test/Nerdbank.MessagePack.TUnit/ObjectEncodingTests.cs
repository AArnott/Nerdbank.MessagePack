// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ObjectEncoding.Models;
using ObjectEncoding.SameAssemblyWitness;
using ObjectEncoding.V1Models;

public partial class ObjectEncodingTests
{
	[Test]
	public void CrossAssemblyWitnessesFillIndependentEncodingSlots()
	{
		GeneratedObjectConverterFacts.PreserveObjectProviderFactories<MapWitness>();
		GeneratedObjectConverterFacts.PreserveObjectProviderFactories<ArrayWitness>();

		SharedPerson value = new() { Name = "Avery", Age = 41 };

		ITypeShape<SharedPerson> mapShape = MapWitness.GeneratedTypeShapeProvider.GetTypeShapeOrThrow<SharedPerson>();
		ITypeShape<SharedPerson> arrayShape = ArrayWitness.GeneratedTypeShapeProvider.GetTypeShapeOrThrow<SharedPerson>();

		MessagePackSerializer mapSerializer = new();
		byte[] mapBytes = mapSerializer.Serialize(value, mapShape);
		MessagePackReader mapReader = new(mapBytes);
		Assert.Equal(2, mapReader.ReadMapHeader());

		MessagePackSerializer arraySerializer = new() { PerfOverSchemaStability = true };
		byte[] arrayBytes = arraySerializer.Serialize(value, arrayShape);
		MessagePackReader arrayReader = new(arrayBytes);
		Assert.Equal(2, arrayReader.ReadArrayHeader());

		SharedPerson? mapRoundtrip = mapSerializer.Deserialize<SharedPerson>(mapBytes, mapShape);
		SharedPerson? arrayRoundtrip = arraySerializer.Deserialize<SharedPerson>(arrayBytes, arrayShape);
		Assert.Equal(value.Name, mapRoundtrip?.Name);
		Assert.Equal(value.Age, arrayRoundtrip?.Age);
	}

	[Test]
	public void MissingGeneratedEncodingThrowsOnJitAndNativeAot()
	{
		MessagePackSerializer arraySerializer = new() { PerfOverSchemaStability = true };
		MapOnlyPerson value = new() { Name = "Blair" };
		MessagePackSerializationException ex = Assert.Throws<MessagePackSerializationException>(() => arraySerializer.Serialize(value));
		NotSupportedException inner = Assert.IsType<NotSupportedException>(ex.GetBaseException());
		Assert.Contains("MessagePackObjectEncoding", inner.Message);
		Assert.Contains("ObjectEncoding.Array", inner.Message);
	}

	[Test]
	public void UngeneratedV1TypeUsesJitFallback()
	{
		MessagePackSerializer serializer = new();
		V1Person value = new() { Value = 7 };
#if NET
		if (!System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported)
		{
			MessagePackSerializationException ex = Assert.Throws<MessagePackSerializationException>(() => serializer.Serialize(value));
			Assert.IsType<NotSupportedException>(ex.GetBaseException());
			return;
		}
#endif
		byte[] bytes = serializer.Serialize(value);
		V1Person? roundtrip = serializer.Deserialize<V1Person>(bytes);
		Assert.Equal(7, roundtrip?.Value);
	}

	[Test]
	public void SameAssemblyWitnessAttributeSelectsCompiledEncoding()
	{
		GeneratedObjectConverterFacts.PreserveObjectProviderFactories<SameAssemblyMapWitness>();
		GeneratedObjectConverterFacts.PreserveObjectProviderFactories<SameAssemblyArrayWitness>();

		MapWitnessPerson mapValue = new() { Name = "Drew" };
		ITypeShape<MapWitnessPerson> mapShape = SameAssemblyMapWitness.GeneratedTypeShapeProvider.GetTypeShapeOrThrow<MapWitnessPerson>();
		MessagePackSerializer mapSerializer = new();
		byte[] mapBytes = mapSerializer.Serialize(mapValue, mapShape);
		MessagePackReader mapReader = new(mapBytes);
		Assert.Equal(1, mapReader.ReadMapHeader());

		MessagePackSerializer arraySerializer = new() { PerfOverSchemaStability = true };
		MessagePackSerializationException mapOnly = Assert.Throws<MessagePackSerializationException>(() => arraySerializer.Serialize(mapValue, mapShape));
		NotSupportedException mapOnlyInner = Assert.IsType<NotSupportedException>(mapOnly.GetBaseException());
		Assert.Contains("ObjectEncoding.Array", mapOnlyInner.Message);

		ArrayWitnessPerson arrayValue = new() { Name = "Eden" };
		ITypeShape<ArrayWitnessPerson> arrayShape = SameAssemblyArrayWitness.GeneratedTypeShapeProvider.GetTypeShapeOrThrow<ArrayWitnessPerson>();
		byte[] arrayBytes = arraySerializer.Serialize(arrayValue, arrayShape);
		MessagePackReader arrayReader = new(arrayBytes);
		Assert.Equal(1, arrayReader.ReadArrayHeader());

		MessagePackSerializer mapOnlySerializer = new() { IgnoreKeyAttributes = true };
		MessagePackSerializationException arrayOnly = Assert.Throws<MessagePackSerializationException>(() => mapOnlySerializer.Serialize(arrayValue, arrayShape));
		NotSupportedException arrayOnlyInner = Assert.IsType<NotSupportedException>(arrayOnly.GetBaseException());
		Assert.Contains("ObjectEncoding.Map", arrayOnlyInner.Message);
	}

	[Test]
	public void UngeneratedV1TypeAllowsRuntimeEncodingSwitchOnJit()
	{
		MessagePackSerializer arraySerializer = new() { PerfOverSchemaStability = true };
		V1Person value = new() { Value = 11 };
#if NET
		if (!System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported)
		{
			MessagePackSerializationException ex = Assert.Throws<MessagePackSerializationException>(() => arraySerializer.Serialize(value));
			Assert.IsType<NotSupportedException>(ex.GetBaseException());
			return;
		}
#endif
		byte[] bytes = arraySerializer.Serialize(value);
		MessagePackReader reader = new(bytes);
		Assert.Equal(1, reader.ReadArrayHeader());
		V1Person? roundtrip = arraySerializer.Deserialize<V1Person>(bytes);
		Assert.Equal(11, roundtrip?.Value);
	}

	[Test]
	public void TypeLevelBothAllowsRuntimeEncodingSwitch()
	{
		MessagePackSerializer arraySerializer = new() { PerfOverSchemaStability = true };
		LocalMapType value = new() { Name = "Casey" };
		byte[] bytes = arraySerializer.Serialize(value);
		MessagePackReader reader = new(bytes);
		Assert.Equal(1, reader.ReadArrayHeader());
	}

	[Test]
	public void CrossAssemblyWitnessEncodingsMergeForRuntimeSwitch()
	{
		GeneratedObjectConverterFacts.PreserveObjectProviderFactories<MapWitness>();
		GeneratedObjectConverterFacts.PreserveObjectProviderFactories<ArrayWitness>();

		SharedPerson value = new() { Name = "Avery", Age = 41 };
		ITypeShape<SharedPerson> mapShape = MapWitness.GeneratedTypeShapeProvider.GetTypeShapeOrThrow<SharedPerson>();
		ITypeShape<SharedPerson> arrayShape = ArrayWitness.GeneratedTypeShapeProvider.GetTypeShapeOrThrow<SharedPerson>();

		MessagePackSerializer arraySerializer = new() { PerfOverSchemaStability = true };
		byte[] arrayBytes = arraySerializer.Serialize(value, arrayShape);
		MessagePackReader arrayReader = new(arrayBytes);
		Assert.Equal(2, arrayReader.ReadArrayHeader());

		byte[] switchedBytes = arraySerializer.Serialize(value, mapShape);
		MessagePackReader switchedReader = new(switchedBytes);
		Assert.Equal(2, switchedReader.ReadArrayHeader());
	}

	[Test]
	public void ParameterShapeClrNameFallbackInitializesGetterOnlyKeyedMember()
	{
		MessagePackSerializer serializer = new();
		ParameterShapeFallbackPerson value = new(7);
		byte[] bytes = serializer.Serialize(value);
		MessagePackReader reader = new(bytes);
		Assert.Equal(1, reader.ReadArrayHeader());
		ParameterShapeFallbackPerson? roundtrip = serializer.Deserialize<ParameterShapeFallbackPerson>(bytes);
		Assert.Equal(7, roundtrip?.Id);
	}

	[Test]
	public void ConstructorShapeParameterlessConstructorUsesMapEncoding()
	{
		MessagePackSerializer serializer = new();
		ConstructorShapePerson value = new() { Name = "Finley" };
		byte[] bytes = serializer.Serialize(value);
		MessagePackReader reader = new(bytes);
		Assert.Equal(1, reader.ReadMapHeader());
		ConstructorShapePerson? roundtrip = serializer.Deserialize<ConstructorShapePerson>(bytes);
		Assert.Equal("Finley", roundtrip?.Name);
	}

	[Test]
	public void DataContractIgnoresKeyedNonDataMember()
	{
		MessagePackSerializer serializer = new();
		ContractPerson value = new() { Name = "Finley", Id = 3 };
		byte[] bytes = serializer.Serialize(value);
		MessagePackReader reader = new(bytes);
		Assert.Equal(1, reader.ReadMapHeader());
		ContractPerson? roundtrip = serializer.Deserialize<ContractPerson>(bytes);
		Assert.Equal("Finley", roundtrip?.Name);
	}

	[Test]
	public void GetterOnlyKeyedCollectionWithoutCustomConverterUsesArrayEncodingByDefault()
	{
		MessagePackSerializer serializer = new();
		CollectionPerson value = new();
		value.Values.Add(4);
		byte[] bytes = serializer.Serialize(value);
		MessagePackReader reader = new(bytes);
		Assert.Equal(1, reader.ReadArrayHeader());
		CollectionPerson? roundtrip = serializer.Deserialize<CollectionPerson>(bytes);
		Assert.Equal([4], roundtrip?.Values);
	}

	[Test]
	public void ParameterShapeNameInitializesGetterOnlyKeyedMember()
	{
		MessagePackSerializer serializer = new();
		ParameterShapePerson value = new(7);
		byte[] bytes = serializer.Serialize(value);
		MessagePackReader reader = new(bytes);
		Assert.Equal(1, reader.ReadArrayHeader());
		ParameterShapePerson? roundtrip = serializer.Deserialize<ParameterShapePerson>(bytes);
		Assert.Equal(7, roundtrip?.Id);
	}

	[Test]
	public void GetterOnlyKeyedCollectionWithCustomConverterDoesNotForceArrayEncoding()
	{
		MessagePackSerializer serializer = new();
		CustomCollectionPerson value = new() { Name = "Finley" };
		byte[] bytes = serializer.Serialize(value);
		MessagePackReader reader = new(bytes);
		Assert.Equal(1, reader.ReadMapHeader());
		CustomCollectionPerson? roundtrip = serializer.Deserialize<CustomCollectionPerson>(bytes);
		Assert.Equal("Finley", roundtrip?.Name);
	}

	[Test]
	public void GetterOnlyKeyedArrayDoesNotForceArrayEncoding()
	{
		MessagePackSerializer serializer = new();
		GetterOnlyKeyedArrayPerson value = new() { Name = "Finley" };
		byte[] bytes = serializer.Serialize(value);
		MessagePackReader reader = new(bytes);
		Assert.Equal(1, reader.ReadMapHeader());
		GetterOnlyKeyedArrayPerson? roundtrip = serializer.Deserialize<GetterOnlyKeyedArrayPerson>(bytes);
		Assert.Equal("Finley", roundtrip?.Name);
	}

	[Test]
	public void GetterOnlyKeyedPropertyDoesNotForceArrayEncoding()
	{
		MessagePackSerializer serializer = new();
		GetterOnlyKeyedPerson value = new() { Name = "Finley" };
		byte[] bytes = serializer.Serialize(value);
		MessagePackReader reader = new(bytes);
		Assert.Equal(1, reader.ReadMapHeader());
		GetterOnlyKeyedPerson? roundtrip = serializer.Deserialize<GetterOnlyKeyedPerson>(bytes);
		Assert.Equal("Finley", roundtrip?.Name);
	}

	[Test]
	public void ObjectMemberStaysMapEncodedUnderPerfOverSchemaStability()
	{
		MessagePackSerializer serializer = new() { PerfOverSchemaStability = true };
		ObjectHolder value = new() { Value = new object() };
		byte[] bytes = serializer.Serialize(value);
		ObjectHolder? roundtrip = serializer.Deserialize<ObjectHolder>(bytes);
		Assert.NotNull(roundtrip?.Value);
	}

	[Test]
	public void EmptyObjectKeepsMapEncodingUnderPerfOverSchemaStability()
	{
		MessagePackSerializer serializer = new() { PerfOverSchemaStability = true };
		ITypeShape<object> shape = EmptyObjectWitness.GeneratedTypeShapeProvider.GetTypeShapeOrThrow<object>();
		byte[] bytes = serializer.Serialize(new object(), shape);
		MessagePackReader reader = new(bytes);
		Assert.Equal(0, reader.ReadMapHeader());
		Assert.NotNull(serializer.Deserialize(bytes, shape));
	}

	[GenerateShape]
	[MessagePackObjectEncoding(Nerdbank.MessagePack.ObjectEncoding.Both)]
	public partial class LocalMapType
	{
		public string? Name { get; set; }
	}

	[GenerateShape]
	[MessagePackObjectEncoding(Nerdbank.MessagePack.ObjectEncoding.Map)]
	public partial class MapOnlyPerson
	{
		public string? Name { get; set; }
	}

	[GenerateShape]
	public partial class GetterOnlyKeyedArrayPerson
	{
#pragma warning disable NBMsgPack002 // Getter-only arrays are not deserialized in place; leftover keys must not force array encoding.
		[Nerdbank.MessagePack.Key(0)]
		public int[]? Values { get; }
#pragma warning restore NBMsgPack002

		public string? Name { get; set; }
	}

	[GenerateShape]
	public partial class GetterOnlyKeyedPerson
	{
#pragma warning disable NBMsgPack002 // Getter-only scalars are not serialized; leftover keys must not force array encoding.
		[Nerdbank.MessagePack.Key(0)]
		public int Ignored { get; }
#pragma warning restore NBMsgPack002

		public string? Name { get; set; }
	}

	[GenerateShape]
	[MessagePackObjectEncoding(Nerdbank.MessagePack.ObjectEncoding.Both)]
	public partial class ObjectHolder
	{
		public object? Value { get; set; }
	}

	[GenerateShape]
	public partial class ParameterShapePerson
	{
		public ParameterShapePerson([PolyType.ParameterShape(Name = "Id")] int value) => this.Id = value;

		[Nerdbank.MessagePack.Key(0)]
		public int Id { get; }
	}

	[GenerateShape]
	public partial class ParameterShapeFallbackPerson
	{
		public ParameterShapeFallbackPerson([PolyType.ParameterShape(Name = "wire")] int id) => this.Id = id;

		[Nerdbank.MessagePack.Key(0)]
		public int Id { get; }
	}

	[GenerateShape]
	public partial class ConstructorShapePerson
	{
		[PolyType.ConstructorShape]
		public ConstructorShapePerson()
		{
		}

		public ConstructorShapePerson(int id) => this.Id = id;

#pragma warning disable NBMsgPack002 // The selected parameterless constructor does not initialize this getter-only member.
		[Nerdbank.MessagePack.Key(0)]
		public int Id { get; }
#pragma warning restore NBMsgPack002

		public string? Name { get; set; }
	}

	[GenerateShape]
	[System.Runtime.Serialization.DataContract]
	public partial class ContractPerson
	{
		[System.Runtime.Serialization.DataMember]
		public string? Name { get; set; }

#pragma warning disable NBMsgPack002 // DataContract types serialize only DataMember members.
		[Nerdbank.MessagePack.Key(0)]
		public int Id { get; set; }
#pragma warning restore NBMsgPack002
	}

	[GenerateShape]
	public partial class CollectionPerson
	{
		public CollectionPerson() => this.Values = [];

		[Nerdbank.MessagePack.Key(0)]
		public List<int> Values { get; }
	}

	[GenerateShape]
	public partial class CustomCollectionPerson
	{
		public CustomCollectionPerson() => this.Values = new List<int>();

#pragma warning disable NBMsgPack002 // Getter-only collections without IDeserializeInto are not serialized.
		[Nerdbank.MessagePack.Key(0)]
		[MessagePackConverter(typeof(ListConverter))]
		public List<int> Values { get; }
#pragma warning restore NBMsgPack002

		public string? Name { get; set; }
	}

	public sealed class ListConverter : MessagePackConverter<List<int>>
	{
		public override List<int>? Read(ref MessagePackReader reader, SerializationContext context)
		{
			reader.Skip(context);
			return [];
		}

		public override void Write(ref MessagePackWriter writer, in List<int>? value, SerializationContext context)
		{
			if (value is null)
			{
				writer.WriteNil();
				return;
			}

			writer.WriteArrayHeader(value.Count);
			foreach (int item in value)
			{
				writer.Write(item);
			}
		}
	}

	[GenerateShapeFor<object>]
	internal partial class EmptyObjectWitness;
}
