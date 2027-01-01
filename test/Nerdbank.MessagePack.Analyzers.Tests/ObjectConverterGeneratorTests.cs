// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias PolyTypeSourceGenerator;

using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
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
			[DerivedTypeShape(typeof(Animal), Tag = 0)]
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

		Assert.Contains("BuildMapObjectConverter<global::KeyedBase>", source);
		Assert.DoesNotContain("BuildArrayObjectConverter<global::KeyedBase>", source);
		Assert.Contains("BuildArrayObjectConverter<global::DerivedKeyed>", source);
		Assert.Contains("ObjectEncoding.Array", source);
	}

	[Test]
	public async Task ConstructorInitializedKeyedGetterOnlyPropertyEmitsArrayFactory()
	{
		string source = await GenerateAsync(
			"""
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			public partial class KeyedCtorPerson
			{
				public KeyedCtorPerson(int id) => this.Id = id;

				[Key(0)]
				public int Id { get; }

				public string? Name { get; set; }
			}
			""",
			"KeyedCtorConsumer");

		Assert.Contains("BuildArrayObjectConverter<global::KeyedCtorPerson>", source);
		Assert.DoesNotContain("BuildMapObjectConverter<global::KeyedCtorPerson>", source);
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
		Assert.Contains("dataType.FullName == \"Sample.ExternalPerson\"", source);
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
		Assert.Contains("GeneratedMessagePackFactoryAttribute(typeof(global::Sample.Box<>.__MessagePackFactory))", source);
		Assert.Contains("RegisterFactory<global::Sample.Box<int>>", source);
		Assert.Contains("internal static object __MessagePackCreateFactory()", source);
		Assert.Contains("GeneratedMessagePackFactoryAttribute(typeof(__MessagePackPreserve))", source);
		Assert.Contains("GeneratedMessagePackObjectEncodingAttribute(global::Nerdbank.MessagePack.ObjectEncoding.Map)", source);
		int boxFactory = source.IndexOf("partial class Box<T>", StringComparison.Ordinal);
		Assert.True(boxFactory >= 0);
		string boxFactoryPrefix = source[Math.Max(0, boxFactory - 250)..boxFactory];
		Assert.Contains("GeneratedMessagePackFactoryAttribute", boxFactoryPrefix);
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
		Assert.DoesNotContain("ObjectConverterCatalog_Consumer", source);
		Assert.DoesNotContain("IGeneratedObjectConverterCatalog", source);
		Assert.Contains("internal static class ObjectConverterEncodings_Consumer", source);
		Assert.Contains("encodings = ObjectEncoding.Map;", source);
		Assert.Contains("encodings = ObjectEncoding.Array;", source);

		int encodingsStart = source.IndexOf("internal static bool TryGet(Type dataType, out ObjectEncoding encodings)", StringComparison.Ordinal);
		int encodingsEnd = source.IndexOf("internal sealed class Factory_Consumer_0", encodingsStart, StringComparison.Ordinal);
		string encodingsLookup = source[encodingsStart..encodingsEnd];
		Assert.Contains("dataType.FullName == \"Sample.MapPerson\"", encodingsLookup);
		Assert.DoesNotContain("typeof(global::Sample.MapPerson)", encodingsLookup);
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

	[Test]
	public async Task PublicStubbedFactoryDocumentsCreate()
	{
		const string source = """
			using PolyType;

			[GenerateShape]
			public partial class Box<T>
			{
				public T? Value { get; set; }
			}
			""";

		CSharpCompilation compilation = await CreateCompilationAsync(source, "StubbedFactoryConsumer");
		string stubs = FactoryStubEmitter.Emit(compilation);
		Assert.Contains("public sealed partial class __MessagePackFactory", stubs);

		compilation = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(stubs, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview)));
		GeneratorDriver driver = CSharpGeneratorDriver.Create(new ObjectConverterGenerator()).RunGenerators(compilation);
		string generated = string.Join(Environment.NewLine, driver.GetRunResult().Results.SelectMany(result => result.GeneratedSources).Select(generatedSource => generatedSource.SourceText.ToString()));
		int create = generated.IndexOf("public object? Create(object visitor, object objectShape)", StringComparison.Ordinal);
		Assert.True(create >= 0);
		Assert.Contains("/// <inheritdoc/>", generated[Math.Max(0, create - 40)..create]);
	}

	[Test]
	public async Task HidesInheritedGenericFactoriesWithNewModifier()
	{
		const string source = """
			using PolyType;

			public partial class Base<T>
			{
				public T? Value { get; set; }
			}

			public partial class Derived<T> : Base<T>
			{
			}

			[GenerateShape]
			public partial class ClosedDerived : Base<int>
			{
			}

			[GenerateShapeFor<Base<int>>]
			public partial class BaseWitness;

			[GenerateShapeFor<Derived<int>>]
			public partial class DerivedWitness;
			""";

		CSharpCompilation compilation = await CreateCompilationAsync(source, "InheritConsumer");
		string stubs = FactoryStubEmitter.Emit(compilation);
		Assert.Contains("sealed new partial class __MessagePackFactory", stubs);

		compilation = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(stubs, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview)));
		GeneratorDriver driver = CSharpGeneratorDriver.Create(new ObjectConverterGenerator()).RunGenerators(compilation);
		string generated = string.Join(Environment.NewLine, driver.GetRunResult().Results.SelectMany(result => result.GeneratedSources).Select(generatedSource => generatedSource.SourceText.ToString()));
		Assert.Contains("new partial class __MessagePackFactory", generated);
		Assert.Contains("private sealed new class __MessagePackFactory", generated);
		Assert.DoesNotContain("private new static object __MessagePackCreateFactory()", generated);
		Assert.DoesNotContain("private new static void __MessagePackCreatePreserve()", generated);
	}

	[Test]
	public async Task TupleFactoriesStayArrayEncodedWhenAssemblyRequestsMap()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			[assembly: MessagePackObjectEncoding(ObjectEncoding.Map)]

			[GenerateShapeFor<(int Left, string? Right)>]
			public partial class Witness;
			""";

		string generated = await GenerateAsync(source, "TupleConsumer");
		Assert.Contains("GetGenericTypeDefinition() == typeof(global::System.ValueTuple<,>)", generated);
		Assert.Contains("encodings = ObjectEncoding.Array;", generated);
		Assert.DoesNotContain("encodings = ObjectEncoding.Map;", generated);
	}

	[Test]
	public async Task UnannotatedWitnessKeepsNaturalMapEncoding()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			public class Person
			{
				public string? Name { get; set; }
			}

			[GenerateShapeFor<Person>]
			public partial class MapWitness;

			[GenerateShapeFor<Person>]
			[MessagePackObjectEncoding(ObjectEncoding.Array)]
			public partial class ArrayWitness;
			""";

		string generated = await GenerateAsync(source, "WitnessConsumer");
		Assert.Contains("encodings = ObjectEncoding.Both;", generated);
	}

	[Test]
	public async Task ArrayWitnessEncodingAppliesToElementType()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			public class Person
			{
				public string? Name { get; set; }
			}

			[GenerateShapeFor<Person[]>]
			[MessagePackObjectEncoding(ObjectEncoding.Both)]
			public partial class Witness;
			""";

		string generated = await GenerateAsync(source, "ArrayWitnessConsumer");
		Assert.Contains("encodings = ObjectEncoding.Both;", generated);
	}

	[Test]
	public async Task DefaultAndArrayWitnessesUnionToBoth()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			public class Person
			{
				public string? Name { get; set; }
			}

			[GenerateShapeFor<Person>]
			[MessagePackObjectEncoding(ObjectEncoding.Default)]
			public partial class DefaultWitness;

			[GenerateShapeFor<Person>]
			[MessagePackObjectEncoding(ObjectEncoding.Array)]
			public partial class ArrayWitness;
			""";

		string generated = await GenerateAsync(source, "DefaultArrayConsumer");
		Assert.Contains("encodings = ObjectEncoding.Both;", generated);
	}

	[Test]
	public async Task ClosesOpenGenericUnionCases()
	{
		const string source = """
			using PolyType;

			[DerivedTypeShape(typeof(Derived<>), Tag = 1)]
			public record Base<T>;

			public record Derived<T>(T Value) : Base<T>;

			[GenerateShapeFor<Base<int>>]
			public partial class Witness;
			""";

		string generated = await GenerateAsync(source, "UnionConsumer");
		Assert.Contains("Derived<int>", generated);
		Assert.DoesNotContain("typeof(Derived<>)", generated);
	}

	[Test]
	public async Task IncludesTypeShapeExtensionMarshalerSurrogates()
	{
		const string source = """
			using PolyType;

			[assembly: TypeShapeExtension(typeof(External), Marshaler = typeof(ExternalMarshaler))]

			public class External
			{
			}

			public class Surrogate
			{
				public int Value { get; set; }
			}

			public class ExternalMarshaler : IMarshaler<External, Surrogate?>
			{
				public Surrogate? Marshal(External? value) => value is null ? null : new Surrogate();
				public External? Unmarshal(Surrogate? value) => value is null ? null : new External();
			}

			[GenerateShapeFor<External>]
			public partial class Witness;
			""";

		string generated = await GenerateAsync(source, "ExtensionConsumer");
		Assert.Contains("Surrogate", generated);
	}

	[Test]
	public async Task HonorsObjectShapeKindOnCollectionSubclass()
	{
		const string source = """
			using System.Collections.Generic;
			using PolyType;

			[GenerateShape]
			[TypeShape(Kind = TypeShapeKind.Object)]
			public partial class ObjectList : List<int>
			{
				public string? Name { get; set; }
			}
			""";

		string generated = await GenerateAsync(source, "KindConsumer");
		Assert.Contains("ObjectList", generated);
		Assert.Contains("__MessagePackFactory", generated);
	}

	[Test]
	public async Task WitnessBothEncodingAppliesToNestedObjectMembers()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			public class Inner
			{
				public string? Name { get; set; }
			}

			public class Outer
			{
				public Inner? Child { get; set; }
			}

			[GenerateShapeFor<Outer>]
			[MessagePackObjectEncoding(ObjectEncoding.Both)]
			public partial class Witness;
			""";

		string generated = await GenerateAsync(source, "NestedWitnessConsumer");
		Assert.Contains("dataType.FullName == \"Outer\"", generated);
		Assert.Contains("dataType.FullName == \"Inner\"", generated);
		int innerIndex = generated.IndexOf("dataType.FullName == \"Inner\"", StringComparison.Ordinal);
		int innerBlockEnd = generated.IndexOf("return true;", innerIndex, StringComparison.Ordinal);
		Assert.True(innerBlockEnd > innerIndex);
		Assert.Contains("encodings = ObjectEncoding.Both;", generated[innerIndex..innerBlockEnd]);
	}

	[Test]
	public async Task GetterOnlyKeyedArrayDoesNotForceArrayEncoding()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			public partial class MixedArrayKeys
			{
				[Key(0)]
				public int[]? Values { get; }

				public string? Name { get; set; }
			}
			""";

		string generated = await GenerateAsync(source, "GetterOnlyArrayConsumer");
		Assert.Contains("dataType.FullName == \"MixedArrayKeys\"", generated);
		Assert.Contains("encodings = ObjectEncoding.Map;", generated);
		Assert.DoesNotContain("encodings = ObjectEncoding.Array;", generated);
	}

	[Test]
	public async Task GetterOnlyKeyedPropertyDoesNotForceArrayEncoding()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			public partial class MixedKeys
			{
				[Key(0)]
				public int Ignored { get; }

				public string? Name { get; set; }
			}
			""";

		string generated = await GenerateAsync(source, "GetterOnlyConsumer");
		Assert.Contains("dataType.FullName == \"MixedKeys\"", generated);
		Assert.Contains("encodings = ObjectEncoding.Map;", generated);
		Assert.DoesNotContain("encodings = ObjectEncoding.Array;", generated);
	}

	[Test]
	public async Task ObjectFactoryStaysMapEncodedWhenMemberTypeRequestsBoth()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			[MessagePackObjectEncoding(ObjectEncoding.Both)]
			public partial class Holder
			{
				public object? Value { get; set; }
			}
			""";

		string generated = await GenerateAsync(source, "ObjectMemberConsumer");
		Assert.Contains("dataType.FullName == \"System.Object\"", generated);
		Assert.Contains("encodings = ObjectEncoding.Map;", generated);
	}

	[Test]
	public async Task ProviderNameCollapsesNonWordRuns()
	{
		const string source = """
			using PolyType;

			public class ExternalPerson
			{
				public string? Name { get; set; }
			}

			[GenerateShapeFor<ExternalPerson>]
			public partial class Witness;
			""";

		string generated = await GenerateAsync(source, "My--App");
		Assert.Contains("TypeShapeProvider_My_App", generated);
		Assert.DoesNotContain("TypeShapeProvider_My__App", generated);
	}

	[Test]
	public async Task WitnessGenerateShapeForMarshalerIncludesSurrogate()
	{
		const string source = """
			using PolyType;

			public class External
			{
			}

			public class Surrogate
			{
				public int Value { get; set; }
			}

			public class ExternalMarshaler : IMarshaler<External, Surrogate?>
			{
				public Surrogate? Marshal(External? value) => value is null ? null : new Surrogate();
				public External? Unmarshal(Surrogate? value) => value is null ? null : new External();
			}

			[GenerateShapeFor<External>(Marshaler = typeof(ExternalMarshaler))]
			public partial class Witness;
			""";

		string generated = await GenerateAsync(source, "WitnessMarshalerConsumer");
		Assert.Contains("Surrogate", generated);
	}

	[Test]
	public async Task ParameterShapeNameInitializesGetterOnlyKeyedMember()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			public partial class ParameterShapePerson
			{
				public ParameterShapePerson([ParameterShape(Name = "Id")] int value) => this.Id = value;

				[Key(0)]
				public int Id { get; }
			}
			""";

		string generated = await GenerateAsync(source, "ParameterShapeConsumer");
		Assert.Contains("dataType.FullName == \"ParameterShapePerson\"", generated);
		Assert.Contains("encodings = ObjectEncoding.Array;", generated);
	}

	[Test]
	public async Task GetterOnlyKeyedCollectionWithCustomConverterDoesNotForceArrayEncoding()
	{
		const string source = """
			using System.Collections.Generic;
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			public partial class CustomCollectionPerson
			{
				public CustomCollectionPerson() => this.Values = new List<int>();

				[Key(0)]
				[MessagePackConverter(typeof(ListConverter))]
				public List<int> Values { get; }

				public string? Name { get; set; }
			}

			public sealed class ListConverter : MessagePackConverter<List<int>>
			{
				public override List<int>? Read(ref MessagePackReader reader, SerializationContext context) => new();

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
			""";

		string generated = await GenerateAsync(source, "CustomCollectionConsumer");
		Assert.Contains("dataType.FullName == \"CustomCollectionPerson\"", generated);
		Assert.Contains("encodings = ObjectEncoding.Map;", generated);
		Assert.DoesNotContain("encodings = ObjectEncoding.Array;", generated);
	}

	[Test]
	public async Task PatternWitnessIncludesReferencedAssemblyTypes()
	{
		CSharpCompilation library = await CreateCompilationAsync(
			"""
			namespace Models
			{
				public class Person
				{
					public string? Name { get; set; }
				}
			}
			""",
			"PatternModels",
			includeLibrary: false);

		string generated = await GenerateAsync(
			"""
			using PolyType;

			[GenerateShapeFor("Models.*")]
			public partial class Witness;
			""",
			"PatternConsumer",
			referencedCompilation: library);

		Assert.Contains("dataType.FullName == \"Models.Person\"", generated);
		Assert.Contains("BuildMapObjectConverter<global::Models.Person>", generated);
	}

	[Test]
	public async Task GenericFactoryAttributeUsesUnboundNestedTypeWithoutStubs()
	{
		const string source = """
			using PolyType;

			[GenerateShape]
			public partial class Box<T>
			{
				public T? Value { get; set; }
			}

			[GenerateShapeFor<Box<int>>]
			public partial class Witness;
			""";

		string generated = await GenerateAsync(source, "GenericFactoryConsumer");
		Assert.Contains("GeneratedMessagePackFactoryAttribute(typeof(global::Box<>.__MessagePackFactory))", generated);
		Assert.DoesNotContain("GeneratedMessagePackFactoryAttribute(typeof(__MessagePackFactory))", generated);
	}

	[Test]
	public async Task DataContractIgnoresKeyedNonDataMemberWhenSelectingEncoding()
	{
		const string source = """
			using System.Runtime.Serialization;
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			[DataContract]
			public partial class ContractPerson
			{
				[DataMember]
				public string? Name { get; set; }

				[Key(0)]
				public int Id { get; set; }
			}
			""";

		string generated = await GenerateAsync(source, "DataContractConsumer");
		Assert.Contains("dataType.FullName == \"ContractPerson\"", generated);
		Assert.Contains("encodings = ObjectEncoding.Map;", generated);
		Assert.DoesNotContain("encodings = ObjectEncoding.Array;", generated);
	}

	[Test]
	public async Task GetterOnlyKeyedCollectionWithoutCustomConverterEmitsBothEncodings()
	{
		const string source = """
			using System.Collections.Generic;
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			public partial class CollectionPerson
			{
				public CollectionPerson() => this.Values = new List<int>();

				[Key(0)]
				public List<int> Values { get; }
			}
			""";

		string generated = await GenerateAsync(source, "RuntimeCollectionConsumer");
		Assert.Contains("dataType.FullName == \"CollectionPerson\"", generated);
		Assert.Contains("encodings = ObjectEncoding.Both;", generated);
	}

	[Test]
	public async Task ConstructorShapeParameterlessConstructorDoesNotForceArrayEncoding()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			public partial class ConstructorShapePerson
			{
				[ConstructorShape]
				public ConstructorShapePerson()
				{
				}

				public ConstructorShapePerson(int id) => this.Id = id;

				[Key(0)]
				public int Id { get; }

				public string? Name { get; set; }
			}
			""";

		string generated = await GenerateAsync(source, "ConstructorShapeConsumer");
		Assert.Contains("dataType.FullName == \"ConstructorShapePerson\"", generated);
		Assert.Contains("encodings = ObjectEncoding.Map;", generated);
		Assert.DoesNotContain("encodings = ObjectEncoding.Array;", generated);
	}

	[Test]
	public async Task ParameterShapeClrNameFallbackInitializesGetterOnlyKeyedMember()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			public partial class ParameterShapePerson
			{
				public ParameterShapePerson([ParameterShape(Name = "wire")] int id) => this.Id = id;

				[Key(0)]
				public int Id { get; }
			}
			""";

		string generated = await GenerateAsync(source, "ParameterShapeFallbackConsumer");
		Assert.Contains("dataType.FullName == \"ParameterShapePerson\"", generated);
		Assert.Contains("encodings = ObjectEncoding.Array;", generated);
	}

	[Test]
	public async Task OpenGenericHostEmitsFactoryWithoutClosedShapeRoot()
	{
		const string source = """
			using PolyType;

			[GenerateShape]
			public partial class Box<T>
			{
				public T? Value { get; set; }
			}
			""";

		string generated = await GenerateAsync(source, "OpenGenericOnlyConsumer");
		string stubs = FactoryStubEmitter.Emit(await CreateCompilationAsync(source, "OpenGenericOnlyConsumer"));
		Assert.Contains("partial class Box<T>", generated);
		Assert.Contains("__MessagePackFactory", generated);
		Assert.Contains("AssociatedTypeShape(typeof(global::Box<>.__MessagePackFactory)", stubs);
	}

	[Test]
	public async Task CamelCaseConstructorSelectionMatchesPolyType()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			public partial class CamelPerson
			{
				public CamelPerson()
				{
				}

				public CamelPerson(int id) => this.Id = id;

				[Key(0)]
				public int Id { get; }
			}
			""";

		(string messagePack, string polyType) = await GenerateBothAsync(source, "CamelCaseConsumer");
		Assert.Contains("encodings = ObjectEncoding.Array;", messagePack);
		Assert.Contains("CamelPerson", polyType);
	}

	[Test]
	public async Task ExplicitKindNoneEmitsEmptyMapFactory()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape(Kind = TypeShapeKind.None)]
			public partial class EmptyKeyed
			{
				[Key(0)]
				public int Id { get; set; }
			}
			""";

		(string messagePack, string polyType) = await GenerateBothAsync(source, "KindNoneConsumer");
		Assert.Contains("BuildMapObjectConverter<global::EmptyKeyed>", messagePack);
		Assert.DoesNotContain("BuildArrayObjectConverter<global::EmptyKeyed>", messagePack);
		Assert.Contains("EmptyKeyed", polyType);
	}

	[Test]
	public async Task DerivedGenericUnificationMatchesPolyType()
	{
		const string source = """
			using PolyType;

			[GenerateShape]
			[DerivedTypeShape(typeof(Wrapped<>), Tag = 1)]
			public partial class Base<T>
			{
				public T? Value { get; set; }
			}

			[GenerateShape]
			public partial class Wrapped<T> : Base<System.Collections.Generic.List<T>>
			{
			}

			[GenerateShapeFor<Base<System.Collections.Generic.List<int>>>]
			public partial class Witness;
			""";

		(string messagePack, string polyType) = await GenerateBothAsync(source, "DerivedUnifyConsumer");
		Assert.Contains("Wrapped<int>", polyType);
		Assert.DoesNotContain("Wrapped<System.Collections.Generic.List<int>>", messagePack);
		Assert.Contains("Wrapped<int>", messagePack);
	}

	[Test]
	public async Task ParameterShapeNameMapsOneMember()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			public partial class ParameterShapeExclusive
			{
				public ParameterShapeExclusive([ParameterShape(Name = "Other")] int id) => this.Other = id;

				public int Other { get; set; }

				[Key(0)]
				public int Id { get; }
			}
			""";

		string generated = await GenerateAsync(source, "ParameterShapeExclusiveConsumer");
		Assert.Contains("encodings = ObjectEncoding.Map;", generated);
		Assert.DoesNotContain("encodings = ObjectEncoding.Array;", generated);
	}

	[Test]
	public async Task OpenGenericHostHonorsExplicitMapEncoding()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			[MessagePackObjectEncoding(ObjectEncoding.Map)]
			public partial class MapBox<T>
			{
				public T? Value { get; set; }
			}
			""";

		string generated = await GenerateAsync(source, "OpenGenericMapConsumer");
		Assert.Contains("ObjectEncoding.Map", generated);
		Assert.DoesNotContain("ObjectEncoding.Both", generated);
	}

	[Test]
	public async Task NestedGenericEncodingLookupUsesOutermostArguments()
	{
		const string librarySource = """
			namespace Sample
			{
				public class Outer<T>
				{
					public class Inner<U>
					{
						public T? First { get; set; }
						public U? Second { get; set; }
					}
				}
			}
			""";
		const string consumerSource = """
			using PolyType;
			using Sample;

			[GenerateShapeFor<Outer<int>.Inner<string>>]
			public partial class Witness;
			""";

		CSharpCompilation library = await CreateCompilationAsync(librarySource, "NestedGenericLibrary", includeLibrary: false);
		string generated = await GenerateAsync(consumerSource, "NestedGenericConsumer", referencedCompilation: library);
		Assert.Contains("GenericTypeArguments[0]", generated);
		Assert.Contains("GenericTypeArguments[1]", generated);
		Assert.Contains("typeof(int).Assembly", generated);
	}

	[Test]
	public async Task FrameworkGenericArgumentUsesRuntimeAssembly()
	{
		const string librarySource = """
			public class SharedBox<T>
			{
				public T? Value { get; set; }
			}
			""";
		const string consumerSource = """
			using PolyType;

			[GenerateShapeFor<SharedBox<int>>]
			public partial class Witness;

			[GenerateShapeFor<SharedBox<(int, string)>>]
			public partial class TupleWitness;
			""";

		CSharpCompilation library = await CreateCompilationAsync(librarySource, "SharedBoxLibrary", includeLibrary: false);
		string generated = await GenerateAsync(consumerSource, "SharedBoxConsumer", referencedCompilation: library);
		Assert.Contains("typeof(int).Assembly", generated);
		Assert.Contains("typeof(global::System.ValueTuple<,>)", generated);
		Assert.DoesNotContain("Assembly.GetName().Name == \"System.Runtime\"", generated);
	}

	[Test]
	public async Task WitnessKindNoneStillEmitsNaturalArrayEncoding()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			public class KeyedPerson
			{
				[Key(0)]
				public int Id { get; set; }
			}

			[GenerateShapeFor<KeyedPerson>(Kind = TypeShapeKind.None)]
			public partial class Witness;
			""";

		string generated = await GenerateAsync(source, "WitnessKindConsumer");
		Assert.Contains("BuildMapObjectConverter(shape)", generated);
		Assert.Contains("BuildArrayObjectConverter(shape)", generated);

		const string nestedSource = """
			using Nerdbank.MessagePack;
			using PolyType;

			public partial class Host
			{
				public class NestedKeyedPerson
				{
					[Key(0)]
					public int Id { get; set; }
				}
			}

			[GenerateShapeFor<Host.NestedKeyedPerson>(Kind = TypeShapeKind.None)]
			public partial class NestedWitness;
			""";

		string nestedGenerated = await GenerateAsync(nestedSource, "NestedWitnessKindConsumer");
		Assert.Contains("BuildMapObjectConverter(shape)", nestedGenerated);
		Assert.Contains("BuildArrayObjectConverter(shape)", nestedGenerated);
	}

	[Test]
	public async Task ReferencedWitnessKindNoneDoesNotOverrideLocalObjectShape()
	{
		const string librarySource = """
			using Nerdbank.MessagePack;
			using PolyType;

			public class KeyedPerson
			{
				[Key(0)]
				public int Id { get; set; }
			}

			[GenerateShapeFor<KeyedPerson>(Kind = TypeShapeKind.None)]
			public partial class LibraryWitness;
			""";
		const string consumerSource = """
			using PolyType;

			[GenerateShapeFor<KeyedPerson>]
			public partial class Witness;
			""";

		CSharpCompilation library = await CreateCompilationAsync(librarySource, "KindLibrary");
		string generated = await GenerateAsync(consumerSource, "KindConsumer", referencedCompilation: library);
		Assert.Contains("BuildArrayObjectConverter<global::KeyedPerson>", generated);
	}

	[Test]
	public async Task RecursiveGenericWitnessRegistersClosedFactorySingleton()
	{
		const string source = """
			using PolyType;

			public partial class Node<T>
			{
				public T? Value { get; set; }
				public Node<T>? Next { get; set; }
			}

			[GenerateShapeFor<Node<int>>]
			public partial class Witness;
			""";

		string generated = await GenerateAsync(source, "RecursiveGenericConsumer");
		Assert.Contains("__MessagePackFactory.Instance", generated);
		Assert.Contains("RegisterFactory<global::Node<int>>", generated);
	}

	[Test]
	public async Task UnresolvableOpenGenericDerivedTypesAreSkipped()
	{
		const string source = """
			using PolyType;

			[GenerateShape]
			[DerivedTypeShape(typeof(Unrelated<>), Tag = 1)]
			[DerivedTypeShape(typeof(UnboundParam<,>), Tag = 2)]
			[DerivedTypeShape(typeof(NeedsClass<>), Tag = 3)]
			public partial class Base<T>
			{
				public T? Value { get; set; }
			}

			public class Unrelated<T>
			{
				public T? Value { get; set; }
			}

			public class UnboundParam<T, U> : Base<T>
			{
				public U? Extra { get; set; }
			}

			public class NeedsClass<T> : Base<T>
				where T : class
			{
			}

			[GenerateShapeFor<Base<int>>]
			public partial class Witness;
			""";

		string generated = await GenerateAsync(source, "UnresolvedUnionConsumer", allowedDiagnosticIds: ["PT0013"]);
		Assert.Contains("Base<int>", generated);
		Assert.DoesNotContain("NeedsClass<int>", generated);
		Assert.DoesNotContain("Unrelated<int>", generated);
	}

	[Test]
	public async Task NestedAndArrayGenericDerivedTypesUnify()
	{
		const string source = """
			using PolyType;

			[GenerateShape]
			[DerivedTypeShape(typeof(Outer<>.Inner<>), Tag = 1)]
			[DerivedTypeShape(typeof(ArrayDerived<>), Tag = 2)]
			public partial class Base<T>
			{
				public T? Value { get; set; }
			}

			public class Outer<T>
			{
				public class Inner<U> : Base<U>
				{
					public T? Marker { get; set; }
				}
			}

			public class ArrayDerived<T> : Base<T[]>
			{
			}

			[GenerateShapeFor<Base<string>>]
			public partial class StringWitness;

			[GenerateShapeFor<Base<int[]>>]
			public partial class ArrayWitness;
			""";

		string generated = await GenerateAsync(source, "NestedUnionConsumer", allowedDiagnosticIds: ["PT0013"]);
		Assert.Contains("ArrayDerived<int>", generated);
	}

	[Test]
	public async Task GenericGetterOnlyTypeParameterEmitsBothEncodings()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			public partial class Box<T>
			{
				[Key(0)]
				public T Value { get; }
			}

			[GenerateShape]
			[MessagePackObjectEncoding(ObjectEncoding.Map)]
			public partial class ExplicitMapBox<T>
			{
				[Key(0)]
				public T Value { get; }
			}

			[GenerateShape]
			public partial class ConstructedBox<T>
			{
				public ConstructedBox(T value) => this.Value = value;

				[Key(0)]
				public T Value { get; }
			}

			[GenerateShapeFor<Box<int>>]
			public partial class BoxWitness;

			[GenerateShapeFor<ExplicitMapBox<int>>]
			public partial class ExplicitWitness;

			[GenerateShapeFor<ConstructedBox<int>>]
			public partial class ConstructedWitness;
			""";

		string generated = await GenerateAsync(source, "GenericGetterOnlyConsumer");
		Assert.Contains("ObjectEncoding.Both", GetGeneratedTypeBlock(generated, "partial class Box<T>"));
		Assert.Contains("ObjectEncoding.Map", GetGeneratedTypeBlock(generated, "partial class ExplicitMapBox<T>"));
		Assert.DoesNotContain("ObjectEncoding.Both", GetGeneratedTypeBlock(generated, "partial class ExplicitMapBox<T>"));
		Assert.Contains("ObjectEncoding.Array", GetGeneratedTypeBlock(generated, "partial class ConstructedBox<T>"));
	}

	[Test]
	public async Task NumericConversionDoesNotSatisfyGenericConstraint()
	{
		const string source = """
			using System;
			using PolyType;

			[GenerateShape]
			[DerivedTypeShape(typeof(ConstrainedPair<,>), Tag = 1)]
			public partial class PairBase<T, U>
			{
				public T? First { get; set; }

				public U? Second { get; set; }
			}

			public class ConstrainedPair<T, U> : PairBase<T, U>
				where T : U
			{
			}

			[GenerateShapeFor<PairBase<int, long>>]
			public partial class NumericWitness;

			[GenerateShapeFor<PairBase<string, object>>]
			public partial class ReferenceWitness;

			[GenerateShapeFor<PairBase<int, IComparable<int>>>]
			public partial class BoxingWitness;
			""";

		string generated = await GenerateAsync(source, "ConstraintConsumer", checkGeneratedCompileErrors: false);
		Assert.DoesNotContain("ConstrainedPair<int, long>", generated);
		Assert.Contains("ConstrainedPair<string, object>", generated);
		Assert.Contains("ConstrainedPair<int, global::System.IComparable<int>>", generated);
	}

	[Test]
	public async Task PatternExpansionIncludesMicrosoftNamedAssembly()
	{
		const string librarySource = """
			namespace Microsoft.SampleModels
			{
				public class ExternalPerson
				{
					public string? Name { get; set; }
				}
			}
			""";
		const string consumerSource = """
			using PolyType;

			[GenerateShapeFor("Microsoft.SampleModels.*")]
			public partial class Witness;
			""";

		CSharpCompilation library = await CreateCompilationAsync(librarySource, "Microsoft.SampleModels", includeLibrary: false);
		string generated = await GenerateAsync(consumerSource, "MicrosoftPatternConsumer", referencedCompilation: library);
		Assert.Contains("Microsoft.SampleModels.ExternalPerson", generated);
	}

	private static async Task<(string MessagePack, string PolyType)> GenerateBothAsync(string source, string assemblyName)
	{
		string messagePack = await GenerateAsync(source, assemblyName);
		CSharpCompilation compilation = await CreateCompilationAsync(source, assemblyName);
		CSharpParseOptions parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
		GeneratorDriver driver = CSharpGeneratorDriver.Create(
			[new PolyTypeSourceGenerator::PolyType.SourceGenerator.PolyTypeGenerator().AsSourceGenerator()],
			parseOptions: parseOptions)
			.RunGenerators(compilation);
		StringBuilder polyType = new();
		foreach (GeneratedSourceResult generatedSource in driver.GetRunResult().Results.SelectMany(static result => result.GeneratedSources))
		{
			polyType.AppendLine(generatedSource.SourceText.ToString());
		}

		return (messagePack, polyType.ToString());
	}

	private static string GetGeneratedTypeBlock(string generated, string declaration)
	{
		int declarationIndex = generated.IndexOf(declaration, StringComparison.Ordinal);
		Assert.True(declarationIndex >= 0, $"Generated source does not contain '{declaration}'.");
		int start = generated.LastIndexOf("GeneratedMessagePackObjectEncodingAttribute", declarationIndex, StringComparison.Ordinal);
		Assert.True(start >= 0, $"Generated source does not record an encoding for '{declaration}'.");
		int end = generated.IndexOf("partial class ", declarationIndex + declaration.Length, StringComparison.Ordinal);
		return end < 0 ? generated[start..] : generated[start..end];
	}

	private static async Task<string> GenerateAsync(string source, string assemblyName, bool includeLibrary = true, CSharpCompilation? referencedCompilation = null, string[]? allowedDiagnosticIds = null, bool checkGeneratedCompileErrors = true)
	{
		CSharpCompilation compilation = await CreateCompilationAsync(source, assemblyName, includeLibrary, referencedCompilation);
		CSharpParseOptions parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
		List<ISourceGenerator> generators = [new ObjectConverterGenerator().AsSourceGenerator()];
		if (includeLibrary)
		{
			generators.Add(new PolyTypeSourceGenerator::PolyType.SourceGenerator.PolyTypeGenerator().AsSourceGenerator());
		}

		GeneratorDriver driver = CSharpGeneratorDriver.Create(generators, parseOptions: parseOptions)
			.RunGeneratorsAndUpdateCompilation(compilation, out Compilation updatedCompilation, out ImmutableArray<Diagnostic> diagnostics);
		Diagnostic[] generatorErrors =
		[
			.. diagnostics.Where(diagnostic =>
				diagnostic.Severity == DiagnosticSeverity.Error &&
				(allowedDiagnosticIds is null || !allowedDiagnosticIds.Contains(diagnostic.Id, StringComparer.Ordinal))),
		];
		if (generatorErrors.Length > 0)
		{
			throw new InvalidOperationException(string.Join(Environment.NewLine, generatorErrors.Select(static error => error.ToString())));
		}

		GeneratorDriverRunResult result = driver.GetRunResult();
		StringBuilder generated = new();
		HashSet<SyntaxTree> generatedTrees = [];
		foreach (GeneratedSourceResult generatedSource in result.Results.SelectMany(generatorResult => generatorResult.GeneratedSources))
		{
			generatedTrees.Add(generatedSource.SyntaxTree);
			if (generatedSource.HintName.StartsWith("Nerdbank.MessagePack.", StringComparison.Ordinal))
			{
				generated.AppendLine(generatedSource.SourceText.ToString());
			}
		}

		if (includeLibrary && checkGeneratedCompileErrors && generatedTrees.Count > 0)
		{
			Diagnostic[] errors =
			[
				.. updatedCompilation.GetDiagnostics().Where(diagnostic =>
					diagnostic.Severity == DiagnosticSeverity.Error &&
					diagnostic.Location.SourceTree is { } tree &&
					generatedTrees.Contains(tree)),
			];
			if (errors.Length > 0)
			{
				throw new InvalidOperationException(string.Join(Environment.NewLine, errors.Select(static error => error.ToString())));
			}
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
