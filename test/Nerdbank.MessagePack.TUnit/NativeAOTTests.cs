// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Specialized;
#if NET
using System.Runtime.CompilerServices;
#endif
using ObjectEncoding.Models;
using ObjectEncoding.V1Models;

public partial class NativeAOTTests
{
	[Test]
	public async Task FirstAOTTest()
	{
		Tree tree = new()
		{
			Fruits = [new Fruit(3), new Fruit(5)],
		};

		MessagePackSerializer serializer = new();

		byte[] bytes = serializer.Serialize(tree);

		Console.WriteLine(serializer.ConvertToJson(bytes));

		// synchronous deserialization
		Tree deserializedTree = serializer.Deserialize<Tree>(bytes)!;
		Console.WriteLine($"Tree with {deserializedTree.Fruits.Count} fruit.");

		// "async" enumerating deserialization using an expression tree.
		MessagePackSerializer.StreamingEnumerationOptions<Tree, Fruit> options = new(t => t.Fruits);
		await foreach (Fruit? fruit in serializer.DeserializePathEnumerableAsync(PipeReader.Create(new(bytes)), options))
		{
			Console.WriteLine($"  Fruit with {fruit?.Seeds} seeds");
		}
	}

	[Test]
	public void NameValueCollectionExplicitConverter()
	{
		NameValueCollection value = new() { { "Name", "Value" } };
		MessagePackSerializer serializer = new MessagePackSerializer().WithNameValueCollectionConverter();

		byte[] msgpack = serializer.Serialize(value, Witness.GeneratedTypeShapeProvider.GetTypeShapeOrThrow<NameValueCollection>());
		NameValueCollection? roundtripped = serializer.Deserialize(msgpack, Witness.GeneratedTypeShapeProvider.GetTypeShapeOrThrow<NameValueCollection>());

		Assert.Equal("Value", roundtripped?["Name"]);
	}

	[Test]
	public void SerializeAndDeserializeThroughTypeShape()
	{
		Tree tree = new()
		{
			Fruits = [new Fruit(7)],
		};
		MessagePackSerializer serializer = new();
		ITypeShape<Tree> shape = GetShape<Tree>();

		byte[] bytes = serializer.Serialize(tree, shape);
		Tree? roundtripped = serializer.Deserialize(bytes, shape);

		Assert.Equal(7, roundtripped?.Fruits[0].Seeds);
	}

	[Test]
	public void SerializeWitnessTypeThroughTypeShape()
	{
		WitnessOnlyModel value = new() { Value = 11 };
		MessagePackSerializer serializer = new();
		ITypeShape<WitnessOnlyModel> shape = WitnessOnlyModelWitness.GeneratedTypeShapeProvider.GetTypeShapeOrThrow<WitnessOnlyModel>();

		byte[] bytes = serializer.Serialize(value, shape);
		WitnessOnlyModel? roundtripped = serializer.Deserialize(bytes, shape);

		Assert.Equal(11, roundtripped?.Value);
	}

	[Test]
	public void GetJsonSchemaThroughTypeShapeProvider()
	{
		MessagePackSerializer serializer = new();
		System.Text.Json.Nodes.JsonObject schema = serializer.GetJsonSchema<Tree>(GetShape<Tree>().Provider);

		Assert.NotNull(schema);
	}

	[Test]
	public void SerializeCrossAssemblyTypeThroughTypeShape()
	{
		SharedPerson value = new() { Name = "Avery", Age = 41 };
		MessagePackSerializer serializer = new();
		ITypeShape<SharedPerson> shape = MapWitness.GeneratedTypeShapeProvider.GetTypeShapeOrThrow<SharedPerson>();

		byte[] bytes = serializer.Serialize(value, shape);
		SharedPerson? roundtripped = serializer.Deserialize(bytes, shape);

		Assert.Equal("Avery", roundtripped?.Name);
		Assert.Equal(41, roundtripped?.Age);
	}

	[Test]
	public void SerializeGenericTypeThroughTypeShape()
	{
		Box<int> value = new() { Value = 17 };
		MessagePackSerializer serializer = new();
		ITypeShape<Box<int>> shape = BoxWitness.GeneratedTypeShapeProvider.GetTypeShapeOrThrow<Box<int>>();

		byte[] bytes = serializer.Serialize(value, shape);
		Box<int>? roundtripped = serializer.Deserialize(bytes, shape);

		Assert.Equal(17, roundtripped?.Value);
	}

	[Test]
	public void SerializeCrossAssemblyGenericTypeThroughWitness()
	{
		SharedBox<int> value = new() { Value = 23 };
		MessagePackSerializer serializer = new();

		byte[] bytes = serializer.Serialize<SharedBox<int>, SharedBoxWitness>(value);
		SharedBox<int>? roundtripped = serializer.Deserialize<SharedBox<int>, SharedBoxWitness>(bytes);

		Assert.Equal(23, roundtripped?.Value);
	}

	[Test]
	public void SerializeCrossAssemblyTypeThroughWitness()
	{
		SharedPerson value = new() { Name = "Blair", Age = 7 };
		MessagePackSerializer serializer = new();

		byte[] bytes = serializer.Serialize<SharedPerson, MapWitness>(value);
		SharedPerson? roundtripped = serializer.Deserialize<SharedPerson, MapWitness>(bytes);

		Assert.Equal("Blair", roundtripped?.Name);
		Assert.Equal(7, roundtripped?.Age);
	}

	[Test]
	public void GetEqualityComparerThroughTypeShape()
	{
		IEqualityComparer<Tree> comparer = StructuralEqualityComparer.GetDefault(GetShape<Tree>());
		Tree left = new() { Fruits = [new Fruit(4)] };
		Tree right = new() { Fruits = [new Fruit(4)] };

		Assert.True(comparer.Equals(left, right));
	}

	[Test]
	public void SerializeObjectThroughGeneratedShapeSucceedsOnNativeAot()
	{
		UntypedSerializeObjectModel value = new() { Value = 3 };
		MessagePackSerializer serializer = new();
		ITypeShape shape = GetShape<UntypedSerializeObjectModel>();
		byte[] serialized = serializer.SerializeObject(value, shape);
		UntypedSerializeObjectModel? deserialized = (UntypedSerializeObjectModel?)serializer.DeserializeObject(serialized, shape);
		Assert.Equal(3, deserialized?.Value);
	}

	[Test]
	public void GetJsonSchemaThroughGeneratedShapeSucceedsOnNativeAot()
	{
		MessagePackSerializer serializer = new();
		ITypeShape shape = GetShape<UntypedJsonSchemaModel>();
		Assert.NotNull(serializer.GetJsonSchema(shape));
	}

	[Test]
	public void SerializeObjectWithoutGeneratedFactoryThrowsOnNativeAot()
	{
		V1Person value = new() { Value = 3 };
		MessagePackSerializer serializer = new();
		ITypeShape shape = GetShape<V1Person>();

#if NET
		if (!RuntimeFeature.IsDynamicCodeSupported)
		{
			MessagePackSerializationException ex = Assert.Throws<MessagePackSerializationException>(() => serializer.SerializeObject(value, shape));
			Assert.Contains("compile the type with the Nerdbank.MessagePack source generator", ex.GetBaseException().Message);
			Assert.Contains(nameof(V1Person), ex.GetBaseException().Message);
			return;
		}
#endif
		byte[] serialized = serializer.SerializeObject(value, shape);
		V1Person? deserialized = (V1Person?)serializer.DeserializeObject(serialized, shape);
		Assert.Equal(3, deserialized?.Value);
	}

	private static ITypeShape<T> GetShape<T>()
#if NET
		where T : IShapeable<T>
		=> T.GetTypeShape();
#else
		=> TypeShapeResolver.ResolveDynamicOrThrow<T>();
#endif

	public partial class Box<T>
	{
		public T? Value { get; set; }
	}

	[GenerateShape]
	public partial class Tree
	{
		public List<Fruit> Fruits { get; set; } = [];
	}

	public partial record Fruit(int Seeds);

	public partial class WitnessOnlyModel
	{
		public int Value { get; set; }
	}

	[GenerateShape]
	public partial class UntypedSerializeObjectModel
	{
		public int Value { get; set; }
	}

	[GenerateShape]
	public partial class UntypedJsonSchemaModel
	{
		public int Value { get; set; }
	}

	[GenerateShapeFor<NameValueCollection>]
	private partial class Witness;

	[GenerateShapeFor<WitnessOnlyModel>]
	private partial class WitnessOnlyModelWitness;

	[GenerateShapeFor<Box<int>>]
	private partial class BoxWitness;

	[GenerateShapeFor<SharedBox<int>>]
	private partial class SharedBoxWitness;
}
