// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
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

	[Test]
	[Arguments(ReferencePreservationMode.Off)]
	[Arguments(ReferencePreservationMode.RejectCycles)]
	public async Task SerializerWithConnectionBoundConverterIsCollectible(ReferencePreservationMode preserveReferences)
	{
		WeakReference[] weakRefs = await CreateAndUseConnectionBoundConverterAsync(preserveReferences);
		await AssertCollectedAsync(weakRefs);

		GC.KeepAlive(Provider);
		GC.KeepAlive(typeof(Envelope));
		GC.KeepAlive(typeof(Token));
	}

#if NET
	[Test]
	[UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Test detects and skips when dynamic code isn't supported.")]
	public async Task CollectibleTypeIsNotRetainedBySerializer()
	{
		if (!RuntimeFeature.IsDynamicCodeCompiled)
		{
			Skip.Test("Emitting collectible types and PolyType's reflection-based shape provider require runtime code generation.");
		}

		MessagePackSerializer serializer = new();
		WeakReference weakType = SerializeCollectibleType(serializer);
		await AssertCollectedAsync([weakType]);
		GC.KeepAlive(serializer);
	}
#endif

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

	/// <summary>
	/// Creates a serializer whose converter factory produces a converter that itself strongly references the connection
	/// (as an RPC converter for streams or marshalable objects would), and which is cached alongside recursively built converters.
	/// </summary>
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static async Task<WeakReference[]> CreateAndUseConnectionBoundConverterAsync(ReferencePreservationMode preserveReferences)
	{
		Connection connection = new();
		ConnectionConverterFactory factory = new(connection);
		MessagePackSerializer serializer = new() { ConverterFactories = [factory], PreserveReferences = preserveReferences };
		connection.Serializer = serializer;

		ITypeShape<Envelope> shape = Provider.GetTypeShapeOrThrow<Envelope>();
		Envelope original = new() { Token = new Token(3), Next = new Envelope { Token = new Token(4) } };
		byte[] msgpack = serializer.Serialize(original, shape);
		Envelope? envelope = serializer.Deserialize(msgpack, shape);
		Assert.Equal(3, envelope?.Token?.Id);
		Assert.Equal(4, envelope?.Next?.Token?.Id);

		using MemoryStream stream = new();
		await serializer.SerializeAsync(stream, original, shape, TestContext.Current!.Execution.CancellationToken);
		stream.Position = 0;
		Envelope? asyncEnvelope = await serializer.DeserializeAsync(stream, shape, TestContext.Current!.Execution.CancellationToken);
		Assert.Equal(4, asyncEnvelope?.Next?.Token?.Id);

		Assert.True(factory.TokenConverterCreated);

		return [new WeakReference(serializer), new WeakReference(connection), new WeakReference(factory)];
	}

#if NET
	/// <summary>
	/// Emits a type into a collectible assembly and round-trips an instance of it with a long-lived serializer.
	/// </summary>
	[MethodImpl(MethodImplOptions.NoInlining)]
	[UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Only called when dynamic code is supported.")]
	private static WeakReference SerializeCollectibleType(MessagePackSerializer serializer)
	{
		System.Reflection.Emit.AssemblyBuilder assembly = System.Reflection.Emit.AssemblyBuilder.DefineDynamicAssembly(new System.Reflection.AssemblyName("CollectibleShapes"), System.Reflection.Emit.AssemblyBuilderAccess.RunAndCollect);
		System.Reflection.Emit.TypeBuilder typeBuilder = assembly.DefineDynamicModule("CollectibleShapes").DefineType("Dynamic", System.Reflection.TypeAttributes.Public | System.Reflection.TypeAttributes.Class);
		typeBuilder.DefineDefaultConstructor(System.Reflection.MethodAttributes.Public);
		Type type = typeBuilder.CreateType();
		Assert.True(type.IsCollectible);

		ITypeShape shape = PolyType.ReflectionProvider.ReflectionTypeShapeProvider.Default.GetTypeShapeOrThrow(type);
		Sequence<byte> buffer = new();
		MessagePackWriter writer = new(buffer);
		serializer.SerializeObject(ref writer, Activator.CreateInstance(type), shape, TestContext.Current!.Execution.CancellationToken);
		writer.Flush();
		MessagePackReader reader = new(buffer);
		Assert.IsType(type, serializer.DeserializeObject(ref reader, shape, TestContext.Current!.Execution.CancellationToken));

		return new WeakReference(type);
	}
#endif

	private static async Task AssertCollectedAsync(WeakReference[] weakRefs)
	{
		for (int attempt = 0; attempt < 10 && weakRefs.Any(w => w.IsAlive); attempt++)
		{
			GC.Collect();
			GC.WaitForPendingFinalizers();
			GC.Collect();
			await Task.Delay(10);
		}

		if (weakRefs.Length == 1)
		{
			Assert.False(weakRefs[0].IsAlive, "The object is still reachable.");
			return;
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

	/// <summary>
	/// A recursive type that contains a type whose converter is bound to a connection.
	/// </summary>
	[GenerateShape]
	internal partial class Envelope
	{
		public Token? Token { get; set; }

		public Envelope? Next { get; set; }
	}

	internal record Token(int Id);

	private class Connection
	{
		internal MessagePackSerializer? Serializer { get; set; }
	}

	private class ConnectionConverterFactory(Connection connection) : IMessagePackConverterFactory
	{
		internal bool Consulted { get; private set; }

		internal bool TokenConverterCreated { get; private set; }

		internal Connection Connection => connection;

		public MessagePackConverter? CreateConverter(Type type, ITypeShape? shape, in ConverterContext context)
		{
			this.Consulted = true;
			if (type == typeof(Token))
			{
				this.TokenConverterCreated = true;
				return new TokenConverter(connection);
			}

			return null;
		}
	}

	private class TokenConverter(Connection connection) : MessagePackConverter<Token>
	{
		public override Token? Read(ref MessagePackReader reader, SerializationContext context)
		{
			Assert.NotNull(connection.Serializer);
			return reader.TryReadNil() ? null : new Token(reader.ReadInt32());
		}

		public override void Write(ref MessagePackWriter writer, in Token? value, SerializationContext context)
		{
			Assert.NotNull(connection.Serializer);
			if (value is null)
			{
				writer.WriteNil();
			}
			else
			{
				writer.Write(value.Id);
			}
		}
	}
}
