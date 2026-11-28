// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

/// <summary>
/// Verifies that serializer instances and the resources they own become collectible
/// even when the type shape provider and the represented runtime types remain alive.
/// </summary>
public partial class SerializerLifetimeTests
{
	private static readonly ITypeShapeProvider Provider = PolyType.SourceGenerator.TypeShapeProvider_Nerdbank_MessagePack_TUnit.Default;

	[Test]
	[Arguments(ReferencePreservationMode.Off)]
	[Arguments(ReferencePreservationMode.RejectCycles)]
	public async Task SerializerWithConverterFactoryIsCollectible(ReferencePreservationMode preserveReferences)
	{
		WeakReference[] weakRefs = await CreateAndUseSerializerAsync(preserveReferences);
		await AssertCollectedAsync(weakRefs);

		// Keep the provider and runtime types alive through the collection.
		GC.KeepAlive(Provider);
		GC.KeepAlive(typeof(Ping));
	}

	/// <summary>
	/// Creates a serializer with a converter factory that (like an RPC connection) references the serializer,
	/// so the serializer is only collectible if no long-lived cache references the factory.
	/// </summary>
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static async Task<WeakReference[]> CreateAndUseSerializerAsync(ReferencePreservationMode preserveReferences)
	{
		Connection connection = new();
		ConnectionConverterFactory factory = new(connection);
		MessagePackSerializer serializer = new() { ConverterFactories = [factory], PreserveReferences = preserveReferences };
		connection.Serializer = serializer;

		ITypeShape<Ping> shape = Provider.GetTypeShapeOrThrow<Ping>();
		Ping original = new()
		{
			Text = "hi",
			Flag = true,
			Child = new Child("c", 5),
			Numbers = [1, 2],
			Map = new() { ["a"] = 1 },
			Animal = new Dog { Name = "Rex" },
			Keyed = new Keyed(7, DayOfWeek.Friday),
			Maybe = 3,
		};
		byte[] msgpack = serializer.Serialize(original, shape);
		Ping? ping = serializer.Deserialize(msgpack, shape);
		Assert.Equal("hi", ping?.Text);
		Assert.Equal(5, ping?.Child?.Count);
		Assert.Equal("Rex", Assert.IsType<Dog>(ping?.Animal).Name);
		Assert.Equal(DayOfWeek.Friday, ping?.Keyed?.Day);

		using MemoryStream stream = new();
		await serializer.SerializeAsync(stream, original, shape, TestContext.Current!.Execution.CancellationToken);
		stream.Position = 0;
		Ping? asyncPing = await serializer.DeserializeAsync(stream, shape, TestContext.Current!.Execution.CancellationToken);
		Assert.Equal(3, asyncPing?.Maybe);

		Assert.True(factory.Consulted);

		return [new WeakReference(serializer), new WeakReference(connection), new WeakReference(factory)];
	}

	private static async Task AssertCollectedAsync(WeakReference[] weakRefs)
	{
		for (int attempt = 0; attempt < 10 && weakRefs.Any(w => w.IsAlive); attempt++)
		{
			GC.Collect();
			GC.WaitForPendingFinalizers();
			GC.Collect();
			await Task.Delay(10);
		}

		Assert.False(weakRefs[0].IsAlive, "The serializer is still reachable.");
		Assert.False(weakRefs[1].IsAlive, "The connection is still reachable.");
		Assert.False(weakRefs[2].IsAlive, "The converter factory is still reachable.");
	}

	[GenerateShape]
	internal partial class Ping
	{
		public string? Text { get; set; }

		public bool Flag { get; set; }

		public Child? Child { get; set; }

		public List<int>? Numbers { get; set; }

		public Dictionary<string, int>? Map { get; set; }

		public Animal? Animal { get; set; }

		public Keyed? Keyed { get; set; }

		public int? Maybe { get; set; }
	}

	internal record Keyed([property: Key(0)] int Id, [property: Key(1)] DayOfWeek Day);

	internal record Child(string Name, int Count = 3);

	[DerivedTypeShape(typeof(Dog))]
	internal partial class Animal
	{
		public string? Name { get; set; }
	}

	internal class Dog : Animal;

	private class Connection
	{
		internal MessagePackSerializer? Serializer { get; set; }
	}

	private class ConnectionConverterFactory(Connection connection) : IMessagePackConverterFactory
	{
		internal bool Consulted { get; private set; }

		internal Connection Connection => connection;

		public MessagePackConverter? CreateConverter(Type type, ITypeShape? shape, in ConverterContext context)
		{
			this.Consulted = true;
			return null;
		}
	}
}
