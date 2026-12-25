// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

[assembly: TypeShapeExtension(typeof(SurrogateTests.OpenGenericDataType<>), AssociatedTypes = [typeof(SurrogateTests.OpenGenericDataTypeConverter<>)])]

[Property("Surrogates", "true")]
public partial class SurrogateTests : MessagePackSerializerTestBase
{
	[Test]
	public void NonNullReference()
	{
		OriginalType? deserialized = this.Roundtrip(new OriginalType(1, 2));
		Assert.NotNull(deserialized);
		Assert.Equal(3, deserialized.Sum);
	}

	[Test]
	public void NullReference()
	{
		OriginalType? deserialized = this.Roundtrip<OriginalType>(null);
		Assert.Null(deserialized);
	}

	[Test]
	public async Task NonNullReference_Async()
	{
		OriginalType? deserialized = await this.RoundtripAsync(new OriginalType(1, 2));
		Assert.NotNull(deserialized);
		Assert.Equal(3, deserialized.Sum);
	}

	[Test]
	public async Task NullReference_Async()
	{
		OriginalType? deserialized = await this.RoundtripAsync<OriginalType>(null);
		Assert.Null(deserialized);
	}

	[Test]
	[Property("ReferencePreservation", "true")]
	public void ReferencePreservation()
	{
		this.Serializer = this.Serializer with { PreserveReferences = ReferencePreservationMode.RejectCycles };
		OriginalType original = new(1, 2);
		OriginalType[]? deserializedArray = this.Roundtrip<OriginalType[], Witness>([original, original]);
		Assert.NotNull(deserializedArray);
		Assert.Same(deserializedArray[0], deserializedArray[1]);
	}

	[Test]
	public void GenericMarshaler()
	{
		OpenGenericDataType<int>? deserialized = this.Roundtrip<OpenGenericDataType<int>, Witness>(new OpenGenericDataType<int> { Value = 42 });
		Assert.NotNull(deserialized);
		Assert.Equal(42, deserialized.Value);
	}

	[Test]
	public void SurrogateIgnoredWithCustomConverterByInstanceRegistration()
	{
		this.Serializer = this.Serializer with { Converters = [new OriginalTypeConverter()] };

		OriginalType obj = new(3, 5);
		OriginalType? deserialized = this.Roundtrip(obj);

		// Verify that the custom converter was used by the way it changes the data.
		Assert.Equal(0, deserialized?.GetA());
		Assert.Equal(8, deserialized?.GetB());
	}

	[Test]
	public void SurrogateIgnoredWithCustomConverterByTypeRegistration()
	{
		this.Serializer = this.Serializer with { ConverterTypes = [typeof(OriginalTypeConverter)] };

		OriginalType obj = new(3, 5);
		OriginalType? deserialized = this.Roundtrip(obj);

		// Verify that the custom converter was used by the way it changes the data.
		Assert.Equal(0, deserialized?.GetA());
		Assert.Equal(8, deserialized?.GetB());
	}

	[Test]
	public void SurrogateIgnoredWithCustomConverterByFactoryRegistration()
	{
		this.Serializer = this.Serializer with { ConverterFactories = [new OriginalTypeConverterFactory()] };

		OriginalType obj = new(3, 5);
		OriginalType? deserialized = this.Roundtrip(obj);

		// Verify that the custom converter was used by the way it changes the data.
		Assert.Equal(0, deserialized?.GetA());
		Assert.Equal(8, deserialized?.GetB());
	}

	[Test]
	public void SurrogateIgnoredWithCustomConverterByAttribute()
	{
		OriginalTypeWithSurrogateAndConverter obj = new(3, 5);
		OriginalTypeWithSurrogateAndConverter? deserialized = this.Roundtrip(obj);

		// Verify that the custom converter was used by the way it changes the data.
		Assert.Equal(3, deserialized?.GetA());
		Assert.Equal(5, deserialized?.GetB());
	}

	[Test]
	public void SurrogateIgnoredWithOpenGenericCustomConverterByTypeRegistration()
	{
		this.Serializer = this.Serializer with { ConverterTypes = [typeof(OpenGenericDataTypeConverter<>)] };

		OpenGenericDataType<int>? deserialized = this.Roundtrip<OpenGenericDataType<int>, Witness>(new OpenGenericDataType<int> { Value = 42 });
		Assert.NotNull(deserialized);
		Assert.Equal(42, deserialized.Value);
		Assert.True(deserialized.CustomConverted);

		OpenGenericDataTypeContainer? container = this.Roundtrip(new OpenGenericDataTypeContainer(new OpenGenericDataType<int> { Value = 99 }));
		Assert.NotNull(container?.Data);
		Assert.Equal(99, container.Data.Value);
		Assert.True(container.Data.CustomConverted);
	}

	[Test]
#if NET
	[UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Test detects and skips when dynamic code isn't supported.")]
#endif
	public void SurrogateIgnoredWithOpenGenericCustomConverterByTypeRegistration_Reflection()
	{
#if NET
		if (!System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeCompiled)
		{
			Skip.Test("PolyType's reflection-based shape provider requires runtime code generation, which is not available under NativeAOT.");
		}
#endif

		this.Serializer = this.Serializer with { ConverterTypes = [typeof(OpenGenericDataTypeWithoutExtensionConverter<>)] };

		ITypeShape<OpenGenericDataTypeWithoutExtension<int>> shape = PolyType.ReflectionProvider.ReflectionTypeShapeProvider.Default.GetTypeShape<OpenGenericDataTypeWithoutExtension<int>>();
		OpenGenericDataTypeWithoutExtension<int>? deserialized = this.Roundtrip(new OpenGenericDataTypeWithoutExtension<int> { Value = 42 }, shape);
		Assert.NotNull(deserialized);
		Assert.Equal(42, deserialized.Value);
		Assert.True(deserialized.CustomConverted);

		ITypeShape<OpenGenericDataTypeWithoutExtensionContainer> containerShape = PolyType.ReflectionProvider.ReflectionTypeShapeProvider.Default.GetTypeShape<OpenGenericDataTypeWithoutExtensionContainer>();
		OpenGenericDataTypeWithoutExtensionContainer? container = this.Roundtrip(new OpenGenericDataTypeWithoutExtensionContainer(new OpenGenericDataTypeWithoutExtension<int> { Value = 99 }), containerShape);
		Assert.NotNull(container?.Data);
		Assert.Equal(99, container.Data.Value);
		Assert.True(container.Data.CustomConverted);
	}

	[Test]
	public void SurrogateIgnoredWithOpenGenericCustomConverterByAttribute()
	{
		OpenGenericDataTypeWithSurrogateAndConverter<int>? deserialized = this.Roundtrip<OpenGenericDataTypeWithSurrogateAndConverter<int>, Witness>(new OpenGenericDataTypeWithSurrogateAndConverter<int> { Value = 42 });
		Assert.NotNull(deserialized);
		Assert.Equal(42, deserialized.Value);
		Assert.True(deserialized.CustomConverted);
	}

	[GenerateShape(Marshaler = typeof(Marshaler))]
	[MessagePackConverter(typeof(Converter))]
	internal partial class OriginalTypeWithSurrogateAndConverter
	{
		private int a;
		private int b;

		internal OriginalTypeWithSurrogateAndConverter(int a, int b)
		{
			this.a = a;
			this.b = b;
		}

		public int Sum => this.a + this.b;

		internal int GetA() => this.a;

		internal int GetB() => this.b;

		internal record struct MarshaledType(int A, int B);

		internal class Marshaler : IMarshaler<OriginalTypeWithSurrogateAndConverter, MarshaledType?>
		{
			public OriginalTypeWithSurrogateAndConverter? Unmarshal(MarshaledType? value)
				=> throw new Exception("Marshaler should not be used.");

			public MarshaledType? Marshal(OriginalTypeWithSurrogateAndConverter? value)
				=> throw new Exception("Marshaler should not be used.");
		}

		internal class Converter : MessagePackConverter<OriginalTypeWithSurrogateAndConverter>
		{
			public override OriginalTypeWithSurrogateAndConverter? Read(ref MessagePackReader reader, SerializationContext context)
			{
				if (reader.TryReadNil())
				{
					return null;
				}

				reader.ReadArrayHeader();
				int a = reader.ReadInt32();
				int b = reader.ReadInt32();
				return new OriginalTypeWithSurrogateAndConverter(a, b);
			}

			public override void Write(ref MessagePackWriter writer, in OriginalTypeWithSurrogateAndConverter? value, SerializationContext context)
			{
				if (value is null)
				{
					writer.WriteNil();
					return;
				}

				writer.WriteArrayHeader(2);
				writer.Write(value.a);
				writer.Write(value.b);
			}
		}
	}

	[TypeShape(Marshaler = typeof(OpenGenericDataType<>.Marshaler))]
	internal class OpenGenericDataType<T>
	{
		public T? Value { get; set; }

		internal bool CustomConverted { get; set; }

		internal record struct MarshaledType(T? Value);

		internal class Marshaler : IMarshaler<OpenGenericDataType<T>, MarshaledType?>
		{
			public OpenGenericDataType<T>? Unmarshal(MarshaledType? value)
				=> value.HasValue ? new() { Value = value.Value.Value } : null;

			public MarshaledType? Marshal(OpenGenericDataType<T>? value)
				=> value is null ? null : new(value.Value);
		}
	}

	internal class OpenGenericDataTypeConverter<T> : MessagePackConverter<OpenGenericDataType<T>>
	{
		public override OpenGenericDataType<T>? Read(ref MessagePackReader reader, SerializationContext context)
		{
			if (reader.TryReadNil())
			{
				return null;
			}

			Assert.Equal(1, reader.ReadArrayHeader());
			T? value = context.GetConverter<T>(context.TypeShapeProvider).Read(ref reader, context);
			return new() { Value = value, CustomConverted = true };
		}

		public override void Write(ref MessagePackWriter writer, in OpenGenericDataType<T>? value, SerializationContext context)
		{
			if (value is null)
			{
				writer.WriteNil();
				return;
			}

			writer.WriteArrayHeader(1);
			context.GetConverter<T>(context.TypeShapeProvider).Write(ref writer, value.Value, context);
		}
	}

	[GenerateShape]
	internal partial record OpenGenericDataTypeContainer(OpenGenericDataType<int>? Data);

	[TypeShape(Marshaler = typeof(OpenGenericDataTypeWithoutExtension<>.Marshaler))]
	internal class OpenGenericDataTypeWithoutExtension<T>
	{
		public T? Value { get; set; }

		internal bool CustomConverted { get; set; }

		internal record struct MarshaledType(T? Value);

		internal class Marshaler : IMarshaler<OpenGenericDataTypeWithoutExtension<T>, MarshaledType?>
		{
			public OpenGenericDataTypeWithoutExtension<T>? Unmarshal(MarshaledType? value)
				=> throw new Exception("Marshaler should not be used.");

			public MarshaledType? Marshal(OpenGenericDataTypeWithoutExtension<T>? value)
				=> throw new Exception("Marshaler should not be used.");
		}
	}

	internal class OpenGenericDataTypeWithoutExtensionConverter<T> : MessagePackConverter<OpenGenericDataTypeWithoutExtension<T>>
	{
		public override OpenGenericDataTypeWithoutExtension<T>? Read(ref MessagePackReader reader, SerializationContext context)
		{
			if (reader.TryReadNil())
			{
				return null;
			}

			Assert.Equal(1, reader.ReadArrayHeader());
			T? value = context.GetConverter<T>(context.TypeShapeProvider).Read(ref reader, context);
			return new() { Value = value, CustomConverted = true };
		}

		public override void Write(ref MessagePackWriter writer, in OpenGenericDataTypeWithoutExtension<T>? value, SerializationContext context)
		{
			if (value is null)
			{
				writer.WriteNil();
				return;
			}

			writer.WriteArrayHeader(1);
			context.GetConverter<T>(context.TypeShapeProvider).Write(ref writer, value.Value, context);
		}
	}

	internal record OpenGenericDataTypeWithoutExtensionContainer(OpenGenericDataTypeWithoutExtension<int>? Data);

	[TypeShape(Marshaler = typeof(OpenGenericDataTypeWithSurrogateAndConverter<>.Marshaler))]
	[MessagePackConverter(typeof(OpenGenericDataTypeWithSurrogateAndConverterConverter<>))]
	internal class OpenGenericDataTypeWithSurrogateAndConverter<T>
	{
		public T? Value { get; set; }

		internal bool CustomConverted { get; set; }

		internal record struct MarshaledType(T? Value);

		internal class Marshaler : IMarshaler<OpenGenericDataTypeWithSurrogateAndConverter<T>, MarshaledType?>
		{
			public OpenGenericDataTypeWithSurrogateAndConverter<T>? Unmarshal(MarshaledType? value)
				=> throw new Exception("Marshaler should not be used.");

			public MarshaledType? Marshal(OpenGenericDataTypeWithSurrogateAndConverter<T>? value)
				=> throw new Exception("Marshaler should not be used.");
		}
	}

	internal class OpenGenericDataTypeWithSurrogateAndConverterConverter<T> : MessagePackConverter<OpenGenericDataTypeWithSurrogateAndConverter<T>>
	{
		public override OpenGenericDataTypeWithSurrogateAndConverter<T>? Read(ref MessagePackReader reader, SerializationContext context)
		{
			if (reader.TryReadNil())
			{
				return null;
			}

			Assert.Equal(1, reader.ReadArrayHeader());
			T? value = context.GetConverter<T>(context.TypeShapeProvider).Read(ref reader, context);
			return new() { Value = value, CustomConverted = true };
		}

		public override void Write(ref MessagePackWriter writer, in OpenGenericDataTypeWithSurrogateAndConverter<T>? value, SerializationContext context)
		{
			if (value is null)
			{
				writer.WriteNil();
				return;
			}

			writer.WriteArrayHeader(1);
			context.GetConverter<T>(context.TypeShapeProvider).Write(ref writer, value.Value, context);
		}
	}

	internal class OriginalTypeConverter : MessagePackConverter<OriginalType>
	{
		public override OriginalType? Read(ref MessagePackReader reader, SerializationContext context)
		{
			if (reader.TryReadNil())
			{
				return null;
			}

			int sum = reader.ReadInt32();
			return new OriginalType(0, sum);
		}

		public override void Write(ref MessagePackWriter writer, in OriginalType? value, SerializationContext context)
		{
			if (value is null)
			{
				writer.WriteNil();
				return;
			}

			writer.Write(value.Sum);
		}
	}

	private class OriginalTypeConverterFactory : IMessagePackConverterFactory
	{
		public MessagePackConverter? CreateConverter(Type type, ITypeShape? shape, in ConverterContext context)
		{
			if (type == typeof(OriginalType))
			{
				Assert.IsAssignableFrom<ISurrogateTypeShape>(shape);
				return new OriginalTypeConverter();
			}

			return null;
		}
	}

	[GenerateShapeFor<OriginalType[]>]
	[GenerateShapeFor<OpenGenericDataType<int>>]
	[GenerateShapeFor<OpenGenericDataTypeWithSurrogateAndConverter<int>>]
	private partial class Witness;
}
