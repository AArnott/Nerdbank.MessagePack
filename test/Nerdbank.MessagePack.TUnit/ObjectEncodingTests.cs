// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ObjectEncoding.Models;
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
	public void TypeLevelBothAllowsRuntimeEncodingSwitch()
	{
		MessagePackSerializer arraySerializer = new() { PerfOverSchemaStability = true };
		LocalMapType value = new() { Name = "Casey" };
		byte[] bytes = arraySerializer.Serialize(value);
		MessagePackReader reader = new(bytes);
		Assert.Equal(1, reader.ReadArrayHeader());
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
}
