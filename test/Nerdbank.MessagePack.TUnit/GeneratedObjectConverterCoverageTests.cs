// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Generic;
using PolyType;

public partial class GeneratedObjectConverterCoverageTests
{
	[Test]
	public void KindNoneTypeSerializesAsEmptyMap()
	{
		MessagePackSerializer serializer = new();
		byte[] bytes = serializer.Serialize(new KindNonePerson { Id = 7 });
		MessagePackReader reader = new(bytes);
		Assert.Equal(0, reader.ReadMapHeader());
	}

	[Test]
	public void CamelCaseConstructorSelectsArrayEncoding()
	{
		MessagePackSerializer serializer = new();
		byte[] bytes = serializer.Serialize(new CamelCasePerson(3));
		MessagePackReader reader = new(bytes);
		Assert.Equal(1, reader.ReadArrayHeader());
		Assert.Equal(3, reader.ReadInt32());
	}

	[Test]
	public void ParameterShapeNameDoesNotInitializeClrNamedGetter()
	{
		MessagePackSerializer serializer = new();
		byte[] bytes = serializer.Serialize(new ParameterShapeExclusivePerson(4));
		MessagePackReader reader = new(bytes);
		Assert.Equal(1, reader.ReadMapHeader());
	}

	[Test]
	public void GetterOnlyCollectionUsesArrayEncoding()
	{
		MessagePackSerializer serializer = new();
		byte[] bytes = serializer.Serialize(new GetterOnlyCollectionPerson());
		MessagePackReader reader = new(bytes);
		Assert.Equal(1, reader.ReadArrayHeader());
	}

	[Test]
	public void ArrayRootPreservesGetterOnlyCollectionElementFactories()
	{
		MessagePackSerializer serializer = new();
		ArrayRootPerson value = new();
		value.Items!.Add(new ArrayRootItem { Name = "n" });
		byte[] bytes = serializer.Serialize(value);
		MessagePackReader reader = new(bytes);
		Assert.Equal(1, reader.ReadArrayHeader());
		ArrayRootPerson? roundtrip = serializer.Deserialize<ArrayRootPerson>(bytes);
		Assert.Equal("n", roundtrip?.Items?[0].Name);
	}

	[Test]
	public void UnusedDataPacketRoundtrips()
	{
		MessagePackSerializer serializer = new();
		UnusedDataPacketPerson value = new() { Name = "keep" };
		byte[] bytes = serializer.Serialize(value);
		UnusedDataPacketPerson? roundtrip = serializer.Deserialize<UnusedDataPacketPerson>(bytes);
		Assert.Equal("keep", roundtrip?.Name);
	}

	[Test]
	public void RegistryLookupsCoverGeneratedFactories()
	{
		GeneratedObjectConverterFacts.PreserveObjectFactory<CamelCasePerson>();
		GeneratedObjectConverterFacts.PreserveObjectProviderFactories<CoverageWitness>();
		GeneratedMessagePackFactoryAttribute attribute = new(typeof(CamelCasePerson));
		Assert.Equal(typeof(CamelCasePerson), attribute.FactoryType);
		MessagePackSerializer serializer = new();
		byte[] bytes = serializer.Serialize(new CamelCasePerson(8));
		Assert.Equal(8, serializer.Deserialize<CamelCasePerson>(bytes)?.Id);
	}

	[GenerateShape(Kind = TypeShapeKind.None)]
	public partial class KindNonePerson
	{
#pragma warning disable NBMsgPack002
		[Key(0)]
		public int Id { get; set; }
#pragma warning restore NBMsgPack002
	}

	[GenerateShape]
	public partial class CamelCasePerson
	{
		public CamelCasePerson()
		{
		}

		public CamelCasePerson(int id) => this.Id = id;

#pragma warning disable NBMsgPack002
		[Key(0)]
		public int Id { get; }
#pragma warning restore NBMsgPack002
	}

	[GenerateShape]
	public partial class ParameterShapeExclusivePerson
	{
		public ParameterShapeExclusivePerson([ParameterShape(Name = "Other")] int id) => this.Other = id;

		public int Other { get; set; }

#pragma warning disable NBMsgPack002
		[Key(0)]
		public int Id { get; }
#pragma warning restore NBMsgPack002
	}

	[GenerateShape]
	public partial class GetterOnlyCollectionPerson
	{
		[Key(0)]
		public List<int> Values { get; } = [1];
	}

	[GenerateShape]
	[MessagePackObjectEncoding(Nerdbank.MessagePack.ObjectEncoding.Array)]
	public partial class ArrayRootPerson
	{
		[Key(0)]
		public List<ArrayRootItem>? Items { get; } = [];
	}

	[GenerateShape]
	public partial class ArrayRootItem
	{
		public string? Name { get; set; }
	}

	[GenerateShape]
	public partial class UnusedDataPacketPerson
	{
		public string? Name { get; set; }

		[PropertyShape]
		private UnusedDataPacket? UnusedData { get; set; }
	}

	[GenerateShapeFor<CamelCasePerson>]
	internal partial class CoverageWitness;
}
