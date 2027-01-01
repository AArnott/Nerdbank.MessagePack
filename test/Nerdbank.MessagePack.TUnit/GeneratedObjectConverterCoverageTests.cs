// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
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
#if NET
	[UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Test detects and skips when dynamic code isn't supported.")]
#endif
	public void WitnessKindNoneStillAllowsNaturalArraySerialization()
	{
#if NET
		if (!System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeCompiled)
		{
			Skip.Test("PolyType's reflection-based shape provider requires runtime code generation, which is not available under NativeAOT.");
		}
#endif
		MessagePackSerializer serializer = new();
		ITypeShape<WitnessKeyedPerson> shape = PolyType.ReflectionProvider.ReflectionTypeShapeProvider.Default.GetTypeShape<WitnessKeyedPerson>();
		byte[] bytes = serializer.Serialize(new WitnessKeyedPerson { Id = 11 }, shape);
		MessagePackReader reader = new(bytes);
		Assert.Equal(1, reader.ReadArrayHeader());
		Assert.Equal(11, reader.ReadInt32());
	}

	[Test]
	public void InconsistentKeyAttributesThrowDuringArrayConstruction()
	{
		MessagePackSerializer serializer = new();
		MessagePackSerializationException ex = Assert.Throws<MessagePackSerializationException>(() => serializer.Serialize(new MixedKeyPerson { Id = 1, Name = "n" }));
		Assert.Contains("inconsistently attributed", ex.ToString());
		Assert.Contains("Id", ex.ToString());
		Assert.Contains("Name", ex.ToString());
	}

	[Test]
	public void StructuralComparerExtensionsCompareGeneratedShapes()
	{
		CamelCasePerson left = new(3);
		CamelCasePerson right = new(3);
		Assert.True(StructuralEqualityComparer.GetDefault<CamelCasePerson>().Equals(left, right));
		Assert.True(StructuralEqualityComparer.GetHashCollisionResistant<CamelCasePerson>().Equals(left, right));
		Assert.True(StructuralEqualityComparer.GetDefault<CamelCasePerson, CoverageWitness>().Equals(left, right));
		Assert.True(StructuralEqualityComparer.GetHashCollisionResistant<CamelCasePerson, CoverageWitness>().Equals(left, right));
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

	public class WitnessKeyedPerson
	{
		[Key(0)]
		public int Id { get; set; }
	}

	[GenerateShape]
	public partial class MixedKeyPerson
	{
		[Key(0)]
		public int Id { get; set; }

#pragma warning disable NBMsgPack001
		public string? Name { get; set; }
#pragma warning restore NBMsgPack001
	}

	[GenerateShapeFor<CamelCasePerson>]
	internal partial class CoverageWitness;

	[GenerateShapeFor<WitnessKeyedPerson>(Kind = TypeShapeKind.None)]
	internal partial class KindNoneWitness;
}
