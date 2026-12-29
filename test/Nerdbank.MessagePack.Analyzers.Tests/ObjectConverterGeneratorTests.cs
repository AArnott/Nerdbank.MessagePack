// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Nerdbank.MessagePack.Analyzers;
using PolyType;
using Xunit;

public class ObjectConverterGeneratorTests
{
	private const string LibrarySource = """
		using PolyType;

		namespace Sample
		{
			[GenerateShape]
			public partial class LibraryShape
			{
				public int Value { get; set; }
			}
		}
		""";

	private const string RichSource = """
		using System;
		using System.Collections.Generic;
		using Nerdbank.MessagePack;
		using PolyType;

		namespace Sample
		{
			[GenerateShape]
			public partial class MapPerson
			{
				public string? Name { get; set; }

				public int Age { get; set; }

				public MapPerson? Friend { get; set; }

				public List<int>? Scores { get; set; }

				public Dictionary<string, int>? Labels { get; set; }

				public int? Maybe { get; set; }

				public object? Extra { get; set; }

				public (int Left, string? Right) Pair { get; set; }

				public int[]? Values { get; set; }

				public int[,]? Grid { get; set; }

				[PropertyShape(Name = "nick")]
				public string? Nick { get; set; }

				[PropertyShape(Ignore = true)]
				public string? Secret { get; set; }

				[PropertyShape(Name = "flag")]
				public int FlagField;

				public NonPartialPoint Point { get; set; }
			}

			[GenerateShape]
			public partial record KeyedRecord([property: Key(0)] int Id, [property: Key(1)] string? Name);

			[GenerateShape]
			[DerivedTypeShape(typeof(Dog), Name = "dog", Tag = 1)]
			[DerivedTypeShape(typeof(Animal))]
			public partial class Animal
			{
				public string? Name { get; set; }
			}

			[GenerateShape]
			public partial class Dog : Animal
			{
				public int Bark { get; set; }
			}

			[GenerateShape]
			public partial class Box<T>
			{
				public T? Value { get; set; }
			}

			[GenerateShape]
			public partial interface IWidget
			{
				int Id { get; }
			}

			[GenerateShape]
			public partial struct PointStruct
			{
				public int X;

				public int Y;
			}

			[GenerateShape]
			public partial record struct RecordStruct(int X);

			[GenerateShape]
			public partial class BaseHost
			{
				[GenerateShape]
				public partial class Nested : BaseHost
				{
					public int Value { get; set; }
				}
			}

			[GenerateShape(Marshaler = typeof(SurrogateHolder.Marshaler))]
			public partial class SurrogateHolder
			{
				public int A { get; set; }

				public partial record struct Surrogate(int A);

				public partial class Marshaler : IMarshaler<SurrogateHolder, Surrogate?>
				{
					public SurrogateHolder? Unmarshal(Surrogate? value) => null;

					public Surrogate? Marshal(SurrogateHolder? value) => null;
				}
			}

			[TypeShape(Marshaler = typeof(OpenGenericDataType<>.Marshaler))]
			public partial class OpenGenericDataType<T>
			{
				public T? Value { get; set; }

				public partial record struct Surrogate(T? Value);

				public partial class Marshaler : IMarshaler<OpenGenericDataType<T>, Surrogate?>
				{
					public OpenGenericDataType<T>? Unmarshal(Surrogate? value) => null;

					public Surrogate? Marshal(OpenGenericDataType<T>? value) => null;
				}
			}

			[GenerateShape(Marshaler = typeof(GenericMarshaler<>))]
			public partial class GenericHolder<T>
			{
				public T? Value { get; set; }
			}

			public partial class GenericMarshaler<T> : IMarshaler<GenericHolder<T>, int?>
			{
				public GenericHolder<T>? Unmarshal(int? value) => null;

				public int? Marshal(GenericHolder<T>? value) => null;
			}

			[GenerateShape]
			[MessagePackConverter(typeof(CustomConverted.Converter))]
			public partial class CustomConverted
			{
				public int A { get; set; }

				public partial class Converter : MessagePackConverter<CustomConverted>
				{
					public override CustomConverted? Read(ref MessagePackReader reader, SerializationContext context) => null;

					public override void Write(ref MessagePackWriter writer, in CustomConverted? value, SerializationContext context)
					{
					}

					public override System.Text.Json.Nodes.JsonObject? GetJsonSchema(JsonSchemaContext context, ITypeShape typeShape) => null;
				}
			}

			public partial class ShapeableLeaf : IShapeable<ShapeableLeaf>
			{
				public int Value { get; set; }

				public static ITypeShape<ShapeableLeaf> GetTypeShape() => throw new NotImplementedException();
			}

			[GenerateShape]
			public partial class ConstructorShaped
			{
				public int A { get; }

				public int B { get; }

				[ConstructorShape]
				public ConstructorShaped(int a, int b)
				{
					this.A = a;
					this.B = b;
				}
			}

			[GenerateShapeFor<Box<int>>]
			[GenerateShapeFor<OpenGenericDataType<int>>]
			[GenerateShapeFor<GenericHolder<string>>]
			[GenerateShapeFor<MapPerson[]>]
			[GenerateShapeFor<int[,]>]
			[GenerateShapeFor<object>]
			[GenerateShapeFor<(int, string)>]
			[GenerateShapeFor(typeof(NonPartialPoint))]
			[GenerateShapeFor("*PatternHi?")]
			[GenerateShapeFor("*Nope*")]
			[GenerateShapeFor("")]
			public partial class Witness;

			public class NonPartialWitness
			{
			}

			public class PatternHit
			{
				public int X { get; set; }
			}

			public class PatternMiss
			{
				public int Y { get; set; }
			}

			public class NonPartialPoint
			{
				public int X { get; set; }

				public int Y { get; set; }
			}

			[GenerateShape]
			public partial union Pet(Cat, Dog);

			[GenerateShape]
			public partial class Cat
			{
				public string? Name { get; set; }
			}
		}
		""";

	[Test]
	public async Task LibraryAssemblyProducesNoFactories()
	{
		string source = await GenerateAsync(RichSource, "Nerdbank.MessagePack");

		Assert.Equal(string.Empty, source);
	}

	[Test]
	public async Task MissingLibraryReferenceProducesNoFactories()
	{
		string source = await GenerateAsync("public class Untouched { }", "Consumer", includeLibrary: false);

		Assert.Equal(string.Empty, source);
	}

	[Test]
	public async Task CompilationWithoutShapesProducesNoFactories()
	{
		string source = await GenerateAsync("public class Untouched { }", "Consumer");

		Assert.Equal(string.Empty, source);
	}

	[Test]
	public async Task AssemblyEncodingBothEmitsMapAndArrayBuilders()
	{
		string source = await GenerateAsync(
			"""
			using Nerdbank.MessagePack;
			using PolyType;

			[assembly: MessagePackObjectEncoding(ObjectEncoding.Both)]

			[GenerateShape]
			public partial class Person
			{
				public string? Name { get; set; }
			}
			""",
			"AssemblyBoth");

		Assert.Contains("ObjectEncoding.Both", source);
		Assert.Contains("BuildMapObjectConverter", source);
		Assert.Contains("BuildArrayObjectConverter", source);
	}

	[Test]
	public async Task TypeEncodingOverridesAssemblyEncoding()
	{
		string source = await GenerateAsync(
			"""
			using Nerdbank.MessagePack;
			using PolyType;

			[assembly: MessagePackObjectEncoding(ObjectEncoding.Both)]

			[GenerateShape]
			[MessagePackObjectEncoding(ObjectEncoding.Array)]
			public partial class Person
			{
				public string? Name { get; set; }
			}
			""",
			"TypeOverridesAssembly");

		Assert.Contains("ObjectEncoding.Array", source);
		Assert.Contains("BuildArrayObjectConverter<global::Person>", source);
		Assert.DoesNotContain("BuildMapObjectConverter<global::Person>", source);
	}

	[Test]
	public async Task KeyedGetterOnlyUnionBaseEmitsArrayFactory()
	{
		string source = await GenerateAsync(
			"""
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			[DerivedTypeShape(typeof(DerivedKeyed))]
			public abstract partial class KeyedBase
			{
				protected KeyedBase(int id) => this.Id = id;

				[Key(0)]
				public int Id { get; private set; }
			}

			[GenerateShape]
			public partial class DerivedKeyed : KeyedBase
			{
				public DerivedKeyed(int id) : base(id) { }
			}
			""",
			"KeyedUnionBase");

		Assert.Contains("BuildArrayObjectConverter<global::KeyedBase>", source);
		Assert.DoesNotContain("BuildMapObjectConverter<global::KeyedBase>", source);
		Assert.Contains("ObjectEncoding.Array", source);
	}

	[Test]
	public async Task WitnessEncodingSelectsFactoryForExternalType()
	{
		CSharpCompilation library = await CreateCompilationAsync(
			"""
			namespace Sample
			{
				public class ExternalPerson
				{
					public string? Name { get; set; }
				}
			}
			""",
			"ExternalModels",
			includeLibrary: false);

		string source = await GenerateAsync(
			"""
			using Nerdbank.MessagePack;
			using PolyType;
			using Sample;

			[GenerateShapeFor<ExternalPerson>]
			[MessagePackObjectEncoding(ObjectEncoding.Array)]
			public partial class Witness;
			""",
			"WitnessArray",
			referencedCompilation: library);

		Assert.Contains("BuildArrayObjectConverter<global::Sample.ExternalPerson>", source);
		Assert.DoesNotContain("BuildMapObjectConverter<global::Sample.ExternalPerson>", source);
		Assert.Contains("ObjectEncoding.Array", source);
		Assert.Contains("internal static class ObjectConverterEncodings_WitnessArray", source);
		Assert.Contains("typeof(global::Sample.ExternalPerson)", source);
		Assert.Contains("encodings = ObjectEncoding.Array;", source);
		Assert.DoesNotContain("GeneratedMessagePackObjectEncodingAttribute", source);
	}

	[Test]
	public async Task EmitsNestedFactoriesCatalogAndWitnessPreserver()
	{
		CSharpCompilation library = await CreateCompilationAsync(LibrarySource, "ShapeLibrary");
		CSharpCompilation compilation = await CreateCompilationAsync(RichSource, "Consumer", referencedCompilation: library);
		string source = await GenerateAsync(RichSource, "Consumer", referencedCompilation: library);

		Assert.Contains("__MessagePackFactory", source);
		Assert.Contains("__MessagePackCreateFactory", source);
		Assert.Contains("__MessagePackCreatePreserve", source);
		Assert.Contains("BuildMapObjectConverter<global::Sample.MapPerson>", source);
		Assert.Contains("BuildArrayObjectConverter<global::Sample.KeyedRecord>", source);
		Assert.Contains("RegisterFactory<global::Sample.NonPartialPoint>", source);
		Assert.Contains("PreserveObjectFactory<global::Sample.MapPerson>", source);
		Assert.Contains("global::Sample.LibraryShape", source);
		Assert.Contains("partial class Box<T>", source);
		Assert.Contains("partial interface IWidget", source);
		Assert.Contains("partial record struct RecordStruct", source);
		Assert.Contains("partial struct PointStruct", source);
		Assert.Contains("partial union Pet", source);
		Assert.Contains("private sealed new class __MessagePackFactory", source);
		Assert.Contains("GeneratedMessagePackFactoryAttribute(typeof(__MessagePackFactory))", source);
		Assert.Contains("GeneratedMessagePackFactoryAttribute(typeof(__MessagePackPreserve))", source);
		Assert.Contains("GeneratedMessagePackObjectEncodingAttribute(global::Nerdbank.MessagePack.ObjectEncoding.Map)", source);
		int boxFactory = source.IndexOf("partial class Box<T>", StringComparison.Ordinal);
		Assert.True(boxFactory >= 0);
		string boxFactorySource = source[boxFactory..];
		int boxFactoryEnd = boxFactorySource.IndexOf("__MessagePackCreateFactory", StringComparison.Ordinal);
		Assert.True(boxFactoryEnd >= 0);
		Assert.DoesNotContain("GeneratedMessagePackFactoryAttribute", boxFactorySource[..boxFactoryEnd]);
		Assert.Contains("TypeShapeProvider_Consumer", source);
		Assert.Contains("__MessagePackCreatePreserve()", source);
		Assert.Contains("RegisterFactory<global::Sample.NonPartialPoint>", source);

		// DynamicDependency is unavailable on .NET Framework, where NativeAOT trimming is not used.
		if (compilation.GetTypeByMetadataName("System.Diagnostics.CodeAnalysis.DynamicDependencyAttribute") is { DeclaredAccessibility: Accessibility.Public })
		{
			Assert.Contains("DynamicDependency", source);
		}
		else
		{
			Assert.DoesNotContain("DynamicDependency", source);
		}

		Assert.DoesNotContain("[ModuleInitializer]", source);
		Assert.DoesNotContain("static ObjectConverterCatalog_Consumer()", source);
		Assert.Contains("internal sealed class ObjectConverterCatalog_Consumer", source);
		Assert.Contains("internal static class ObjectConverterEncodings_Consumer", source);
		Assert.Contains("encodings = ObjectEncoding.Map;", source);
		Assert.Contains("encodings = ObjectEncoding.Array;", source);

		int catalogStart = source.IndexOf("public bool TryGetFactory(Type dataType", StringComparison.Ordinal);
		int catalogEnd = source.IndexOf("public bool TryGetFactory<T>", catalogStart, StringComparison.Ordinal);
		string typeLookup = source[catalogStart..catalogEnd];
		Assert.Contains("TryGetRegisteredFactory", typeLookup);
		Assert.DoesNotContain("Factory_Consumer_0", typeLookup);

		int encodingsStart = source.IndexOf("internal static bool TryGet(Type dataType, out ObjectEncoding encodings)", StringComparison.Ordinal);
		int encodingsEnd = source.IndexOf("internal sealed class Factory_Consumer_0", encodingsStart, StringComparison.Ordinal);
		string encodingsLookup = source[encodingsStart..encodingsEnd];
		Assert.Contains("typeof(global::Sample.MapPerson)", encodingsLookup);
		Assert.DoesNotContain("Factory_Consumer_0", encodingsLookup);
		Assert.DoesNotContain("BuildMapObjectConverter", encodingsLookup);
		Assert.DoesNotContain("BuildArrayObjectConverter", encodingsLookup);
	}

	[Test]
	public async Task EmitsAssociatedTypeStubsForGenericHosts()
	{
		CSharpCompilation compilation = await CreateCompilationAsync(RichSource, "Consumer");
		string stubs = FactoryStubEmitter.Emit(compilation);

		Assert.Contains("AssociatedTypeShape(typeof(global::Sample.Box<>.__MessagePackFactory)", stubs);
		Assert.Contains("partial class Box<T>", stubs);
		Assert.Contains("partial class __MessagePackFactory", stubs);
		Assert.DoesNotContain("Sample.MapPerson", stubs);
	}

	private static async Task<string> GenerateAsync(string source, string assemblyName, bool includeLibrary = true, CSharpCompilation? referencedCompilation = null)
	{
		CSharpCompilation compilation = await CreateCompilationAsync(source, assemblyName, includeLibrary, referencedCompilation);
		GeneratorDriver driver = CSharpGeneratorDriver.Create(new ObjectConverterGenerator())
			.RunGenerators(compilation);
		GeneratorDriverRunResult result = driver.GetRunResult();
		if (result.Diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
		{
			throw new InvalidOperationException(string.Join(Environment.NewLine, result.Diagnostics));
		}

		StringBuilder generated = new();
		foreach (GeneratedSourceResult generatedSource in result.Results.SelectMany(generatorResult => generatorResult.GeneratedSources))
		{
			generated.AppendLine(generatedSource.SourceText.ToString());
		}

		return generated.ToString();
	}

	private static async Task<CSharpCompilation> CreateCompilationAsync(string source, string assemblyName, bool includeLibrary = true, CSharpCompilation? referencedCompilation = null)
	{
		List<MetadataReference> references = [.. await ReferencesHelper.References.ResolveAsync(language: null, CancellationToken.None)];
		references.Add(MetadataReference.CreateFromFile(typeof(GenerateShapeAttribute).Assembly.Location));
		if (includeLibrary)
		{
			references.Add(MetadataReference.CreateFromFile(typeof(MessagePackSerializer).Assembly.Location));
		}

		if (referencedCompilation is not null)
		{
			references.Add(referencedCompilation.ToMetadataReference());
		}

		return CSharpCompilation.Create(
			assemblyName,
			[CSharpSyntaxTree.ParseText(source, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview))],
			references,
			new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
	}
}
