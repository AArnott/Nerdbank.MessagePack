// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias PolyTypeSourceGenerator;

using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Nerdbank.MessagePack;
using Nerdbank.MessagePack.Analyzers;
using PolyType;
using Xunit;

public class ObjectConverterGeneratorCoverageTests
{
	[Test]
	public async Task EmptyCompilationEmitsNoFactoryStubs()
	{
		CSharpCompilation compilation = await CreateCompilationAsync("public class Plain { }", "EmptyConsumer");
		Assert.Equal(string.Empty, FactoryStubEmitter.Emit(compilation));
	}

	[Test]
	public async Task DataContractFieldsAndIgnoredMembersFollowInclusionRules()
	{
		const string source = """
			using System.Runtime.Serialization;
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			[DataContract]
			public partial class ContractFields
			{
				[DataMember]
				public int Included;

				[DataMember]
				public readonly int ReadOnlyField;

				[IgnoreDataMember]
				public int IgnoredField;

				public int NotAMember;
			}

			[GenerateShape]
			public partial class ShapedFields
			{
				[PropertyShape]
				public int Visible;

				[PropertyShape(Ignore = true)]
				public int Hidden;

				[IgnoreDataMember]
				public int AlsoHidden;
			}
			""";

		string generated = await GenerateAsync(source, "FieldConsumer");
		Assert.Contains("ContractFields", generated);
		Assert.Contains("ShapedFields", generated);
	}

	[Test]
	public async Task GenericKindNoneAndWitnessKindNoneEmitEmptyMapFactories()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape(Kind = TypeShapeKind.None)]
			public partial class EmptyBox<T>
			{
				[Key(0)]
				public T? Value { get; set; }
			}

			[GenerateShapeFor(typeof(WitnessNone), Kind = TypeShapeKind.None)]
			public partial class Witness;

			[GenerateShape]
			public partial class WitnessNone
			{
				[Key(0)]
				public int Id { get; set; }
			}

			[GenerateShapeFor<EmptyBox<int>>]
			public partial class ClosedWitness;
			""";

		string generated = await GenerateAsync(source, "GenericNoneConsumer");
		Assert.Contains("BuildMapObjectConverter(shape)", generated);
		Assert.Contains("BuildArrayObjectConverter(shape)", generated);
		Assert.Contains("BuildMapObjectConverter<global::EmptyBox<int>>", generated);
		Assert.DoesNotContain("BuildArrayObjectConverter<global::EmptyBox<int>>", generated);
		Assert.Contains("EmptyBox", generated);
	}

	[Test]
	public async Task UnionOptionalAndArrayMembersAreTraversed()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			public partial class Container
			{
				public int? Maybe { get; set; }

				public Leaf[]? Items { get; set; }

				public Choice? Choice { get; set; }
			}

			[GenerateShape]
			public partial class Leaf
			{
				public string? Name { get; set; }
			}

			[GenerateShape]
			public union Choice(Leaf, string);
			""";

		string generated = await GenerateAsync(source, "UnionOptionalConsumer");
		Assert.Contains("Container", generated);
		Assert.Contains("Leaf", generated);
	}

	[Test]
	public async Task InternalGenericHostAndPreserveWitnessEmitStubs()
	{
		const string source = """
			using System.Collections.Generic;
			using PolyType;

			[GenerateShape]
			internal partial class HiddenBox<T>
			{
				public T? Value { get; set; }
			}

			[GenerateShape]
			public partial class PublicBox<T>
			{
				public List<T>? Values { get; set; }
			}

			[GenerateShapeFor<PublicBox<int>[]>]
			internal partial class ArrayWitness;
			""";

		CSharpCompilation compilation = await CreateCompilationAsync(source, "StubCoverageConsumer");
		string stubs = FactoryStubEmitter.Emit(compilation);
		Assert.Contains("HiddenBox", stubs);
		Assert.Contains("PublicBox", stubs);
	}

	[Test]
	public async Task ReferencedTypeShapeExtensionAndMarshalerAreIncluded()
	{
		const string librarySource = """
			using PolyType;

			[assembly: TypeShapeExtension(typeof(ExternalNone), Kind = TypeShapeKind.None)]

			public class ExternalNone
			{
				public int Id { get; set; }
			}

			public class ExternalModel
			{
				public string? Name { get; set; }
			}

			public class ExternalSurrogate
			{
				public string? Name { get; set; }
			}

			public class ExternalMarshaler : IMarshaler<ExternalModel, ExternalSurrogate?>
			{
				public ExternalSurrogate? Marshal(ExternalModel? value) => value is null ? null : new ExternalSurrogate { Name = value.Name };

				public ExternalModel? Unmarshal(ExternalSurrogate? value) => value is null ? null : new ExternalModel { Name = value.Name };
			}
			""";
		const string consumerSource = """
			using PolyType;

			[assembly: TypeShapeExtension(typeof(ExternalModel), Marshaler = typeof(ExternalMarshaler))]

			[GenerateShapeFor<ExternalModel>]
			public partial class Witness;
			""";

		CSharpCompilation library = await CreateCompilationAsync(librarySource, "ExtensionLibrary", includeLibrary: false);
		string generated = await GenerateAsync(consumerSource, "ExtensionCoverageConsumer", referencedCompilation: library);
		Assert.Contains("ExternalSurrogate", generated);
	}

	[Test]
	public async Task AssemblyNameWithTrailingSeparatorUsesPolyTypeProviderName()
	{
		const string source = """
			using PolyType;

			[GenerateShape]
			public partial class Named
			{
				public int Value { get; set; }
			}
			""";

		string generated = await GenerateAsync(source, "My.App-");
		Assert.Contains("Named", generated);
	}

	[Test]
	public async Task UnusedDataPacketMemberDoesNotForceArrayEncoding()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			public partial class PacketPerson
			{
				public string? Name { get; set; }

				[PropertyShape]
				private UnusedDataPacket? UnusedData { get; set; }
			}
			""";

		string generated = await GenerateAsync(source, "PacketConsumer");
		Assert.Contains("PacketPerson", generated);
		Assert.Contains("encodings = ObjectEncoding.Map;", generated);
		Assert.DoesNotContain("BuildMapObjectConverter<global::Nerdbank.MessagePack.UnusedDataPacket>", generated);
	}

	[Test]
	public async Task OpenGenericDerivedTypesCoverUnificationBranches()
	{
		const string source = """
			using System;
			using PolyType;

			[GenerateShape]
			[DerivedTypeShape(typeof(ClassDerived<>), Tag = 1)]
			[DerivedTypeShape(typeof(StructDerived<>), Tag = 2)]
			[DerivedTypeShape(typeof(UnmanagedDerived<>), Tag = 3)]
			[DerivedTypeShape(typeof(NewDerived<>), Tag = 4)]
			[DerivedTypeShape(typeof(ComparableDerived<>), Tag = 5)]
			[DerivedTypeShape(typeof(Outer<>.Inner<>), Tag = 6)]
			[DerivedTypeShape(typeof(RankDerived<>), Tag = 7)]
			[DerivedTypeShape(typeof(AmbiguousDerived<,>), Tag = 8)]
			[DerivedTypeShape(typeof(UnusedParamDerived<,>), Tag = 9)]
			[DerivedTypeShape(typeof(PointerDerived<>), Tag = 10)]
			[DerivedTypeShape(typeof(NestedConstraintDerived<>), Tag = 11)]
			public partial class UnifyBase<T>
			{
				public T? Value { get; set; }
			}

			public class ClassDerived<T> : UnifyBase<T> where T : class { }
			public class StructDerived<T> : UnifyBase<T> where T : struct { }
			public class UnmanagedDerived<T> : UnifyBase<T> where T : unmanaged { }
			public class NewDerived<T> : UnifyBase<T> where T : new() { }
			public class ComparableDerived<T> : UnifyBase<T> where T : IComparable<T> { }
			public class Outer<T>
			{
				public class Inner<U> : UnifyBase<U> { }
			}
			public class RankDerived<T> : UnifyBase<T[,]> { }
			public class AmbiguousDerived<T, U> : UnifyBase<T>, IExtra<U> { }
			public interface IExtra<T> { }
			public class UnusedParamDerived<T, U> : UnifyBase<T> { }
			public unsafe class PointerDerived<T> : UnifyBase<T> where T : unmanaged { }
			public class NestedConstraintDerived<T> : UnifyBase<T> where T : Outer<int>.Inner<string> { }

			public class NoDefaultCtor
			{
				public NoDefaultCtor(int value) { }
			}

			[GenerateShapeFor<UnifyBase<string>>]
			public partial class StringWitness;

			[GenerateShapeFor<UnifyBase<int>>]
			public partial class IntWitness;

			[GenerateShapeFor<UnifyBase<int[]>>]
			public partial class ArrayWitness;

			[GenerateShapeFor<UnifyBase<NoDefaultCtor>>]
			public partial class CtorWitness;
			""";

		CSharpCompilation compilation = await CreateCompilationAsync(source, "UnifyCoverageConsumer", allowUnsafe: true);
		string generated = await GenerateAsync(compilation);
		Assert.Contains("ClassDerived<string>", generated);
		Assert.Contains("StructDerived<int>", generated);
		Assert.Contains("UnmanagedDerived<int>", generated);
		Assert.Contains("ComparableDerived<int>", generated);
		Assert.DoesNotContain("ClassDerived<int>", generated);
		Assert.DoesNotContain("StructDerived<string>", generated);
		Assert.DoesNotContain("NewDerived<NoDefaultCtor>", generated);
		Assert.DoesNotContain("UnusedParamDerived<", generated);
		Assert.DoesNotContain("AmbiguousDerived<", generated);
	}

	[Test]
	public async Task ConstructorParameterMapperCoversDuplicateAndCamelCaseNames()
	{
		const string source = """
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			public partial class DuplicateShapeNames
			{
				public DuplicateShapeNames([ParameterShape(Name = "wire")] int first, [ParameterShape(Name = "wire")] int second)
				{
					this.First = first;
					this.Second = second;
				}

				[PropertyShape(Name = "wire")]
				public int First { get; }

				public int Second { get; }
			}

			[GenerateShape]
			public partial class CamelCaseNames
			{
				public CamelCaseNames(int http_code, int xmlHttpRequest, int already_lower)
				{
					this.HttpCode = http_code;
					this.XMLHttpRequest = xmlHttpRequest;
					this.AlreadyLower = already_lower;
				}

				public int HttpCode { get; }
				public int XMLHttpRequest { get; }
				public int AlreadyLower { get; }
			}

			[GenerateShape]
			public partial class UnmatchedConstructor
			{
				public UnmatchedConstructor(int other) => this.Value = other;

				public int Value { get; set; }
			}
			""";

		string generated = await GenerateAsync(source, "MapperCoverageConsumer");
		Assert.Contains("DuplicateShapeNames", generated);
		Assert.Contains("CamelCaseNames", generated);
		Assert.Contains("UnmatchedConstructor", generated);
	}

	[Test]
	public async Task ExplicitShapeKindsAndGenericPreserveStubsAreEmitted()
	{
		const string source = """
			using System;
			using System.Collections.Generic;
			using PolyType;

			[GenerateShape(Kind = TypeShapeKind.Enum)]
			public enum Color { Red }

			[GenerateShape(Kind = TypeShapeKind.Optional)]
			public partial struct MaybeInt
			{
				public bool HasValue;
				public int Value;
			}

			[GenerateShapeFor<List<int>>]
			public partial class ListWitness;

			[GenerateShapeFor<Dictionary<string, int>>]
			public partial class DictionaryWitness;

			[GenerateShape]
			public union Choice(int, string);

			[GenerateShape(Kind = TypeShapeKind.Delegate)]
			public delegate int Transform(int value);

			[GenerateShape]
			public partial class GenericWitnessHost<T>
			{
			}

			[GenerateShapeFor<GenericWitnessHost<int>[]>]
			public partial class ArrayPreserveWitness<T>;
			""";

		CSharpCompilation compilation = await CreateCompilationAsync(source, "KindCoverageConsumer");
		string generated = await GenerateAsync(compilation);
		string stubs = FactoryStubEmitter.Emit(compilation);
		Assert.Contains("ArrayPreserveWitness", generated);
		Assert.Contains("__MessagePackPreserve", stubs);
	}

	[Test]
	public async Task GetterOnlyDictionaryAndUnresolvedDerivedTypeAreHandled()
	{
		const string source = """
			using System.Collections.Generic;
			using Nerdbank.MessagePack;
			using PolyType;

			[GenerateShape]
			[DerivedTypeShape(typeof(Unrelated<>), Tag = 1)]
			public partial class Node<T>
			{
				public T? Value { get; set; }
			}

			public partial class Unrelated<T>
			{
				public T? Other { get; set; }
			}

			[GenerateShape]
			public partial class MapPerson
			{
				[Key(0)]
				public Dictionary<string, int> Values { get; } = new();
			}

			[GenerateShapeFor<Node<int>>]
			public partial class Witness;
			""";

		string generated = await GenerateAsync(source, "DerivedCoverageConsumer");
		Assert.Contains("MapPerson", generated);
		Assert.DoesNotContain("Unrelated<", generated);
	}

	private static async Task<string> GenerateAsync(string source, string assemblyName, bool includeLibrary = true, CSharpCompilation? referencedCompilation = null)
		=> await GenerateAsync(await CreateCompilationAsync(source, assemblyName, includeLibrary, referencedCompilation));

	private static async Task<string> GenerateAsync(CSharpCompilation compilation, bool includeLibrary = true)
	{
		CSharpParseOptions parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
		List<ISourceGenerator> generators = [new ObjectConverterGenerator().AsSourceGenerator()];
		if (includeLibrary)
		{
			generators.Add(new PolyTypeSourceGenerator::PolyType.SourceGenerator.PolyTypeGenerator().AsSourceGenerator());
		}

		GeneratorDriver driver = CSharpGeneratorDriver.Create(generators, parseOptions: parseOptions).RunGenerators(compilation);
		StringBuilder generated = new();
		foreach (GeneratedSourceResult generatedSource in driver.GetRunResult().Results.SelectMany(static result => result.GeneratedSources))
		{
			if (generatedSource.HintName.StartsWith("Nerdbank.MessagePack.", StringComparison.Ordinal))
			{
				generated.AppendLine(generatedSource.SourceText.ToString());
			}
		}

		return generated.ToString();
	}

	private static async Task<CSharpCompilation> CreateCompilationAsync(string source, string assemblyName, bool includeLibrary = true, CSharpCompilation? referencedCompilation = null, bool allowUnsafe = false)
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
			new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: allowUnsafe));
	}
}
