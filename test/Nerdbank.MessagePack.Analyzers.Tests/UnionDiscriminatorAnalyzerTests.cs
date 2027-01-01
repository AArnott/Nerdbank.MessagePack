// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using VerifyCS = CodeFixVerifier<Nerdbank.MessagePack.Analyzers.UnionDiscriminatorAnalyzer, Nerdbank.MessagePack.Analyzers.CodeFixes.UnionDiscriminatorCodeFix>;

public class UnionDiscriminatorAnalyzerTests
{
	[Test]
	public async Task MatchingConstant_HasNoDiagnostic()
	{
		string source = """
			using Nerdbank.MessagePack;

			public class Create
			{
				[UnionDiscriminator("create")]
				public string Kind => "create";

				public string Uri { get; set; }
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task MismatchedConstant_WarnsAndCodeFixes()
	{
		string source = """
			using Nerdbank.MessagePack;

			public class Create
			{
				[UnionDiscriminator("delete")]
				public string {|NBMsgPack140:Kind|} => "create";
			}
			""";

		string fixedSource = """
			using Nerdbank.MessagePack;

			public class Create
			{
				[UnionDiscriminator("create")]
				public string Kind => "create";
			}
			""";

		await VerifyCS.VerifyCodeFixAsync(source, fixedSource);
	}

	[Test]
	public async Task TargetTypedDefault_CodeFixUsesTheConstantValue()
	{
		string source = """
			using Nerdbank.MessagePack;

			public class Create
			{
				[UnionDiscriminator(true)]
				public bool {|NBMsgPack140:Kind|} => default;
			}
			""";

		string fixedSource = """
			using Nerdbank.MessagePack;

			public class Create
			{
				[UnionDiscriminator(false)]
				public bool Kind => default;
			}
			""";

		await VerifyCS.VerifyCodeFixAsync(source, fixedSource);
	}

	[Test]
	public async Task NullConstant_HasNoCodeFix()
	{
		string source = """
			#nullable enable
			using Nerdbank.MessagePack;

			public class Create
			{
				[UnionDiscriminator("create")]
				public string? {|NBMsgPack140:Kind|} => null;
			}
			""";

		await VerifyCS.VerifyNoCodeFixAsync(source, VerifyCS.Diagnostic("NBMsgPack140").WithSpan(7, 17, 7, 21).WithArguments("Kind"));
	}

	[Test]
	public async Task ThisExpression_CodeFixUsesTheEvaluatedConstant()
	{
		string source = """
			using Nerdbank.MessagePack;

			public class Create
			{
				[UnionDiscriminator("delete")]
				public string {|NBMsgPack140:Kind|} => nameof(this.Kind);
			}
			""";

		string fixedSource = """
			using Nerdbank.MessagePack;

			public class Create
			{
				[UnionDiscriminator("Kind")]
				public string Kind => nameof(this.Kind);
			}
			""";

		await VerifyCS.VerifyCodeFixAsync(source, fixedSource);
	}

	[Test]
	public async Task BaseExpression_CodeFixUsesTheEvaluatedConstant()
	{
		string source = """
			using Nerdbank.MessagePack;

			public class Create
			{
				[UnionDiscriminator("delete")]
				public string {|NBMsgPack140:Kind|} => nameof(base.ToString);
			}
			""";

		string fixedSource = """
			using Nerdbank.MessagePack;

			public class Create
			{
				[UnionDiscriminator("ToString")]
				public string Kind => nameof(base.ToString);
			}
			""";

		await VerifyCS.VerifyCodeFixAsync(source, fixedSource);
	}

	[Test]
	public async Task EnumDefault_CodeFixUsesTheEnumMember()
	{
		string source = """
			using Nerdbank.MessagePack;

			public enum Op { Create, Delete }

			public class Create
			{
				[UnionDiscriminator(Op.Delete)]
				public Op {|NBMsgPack140:Kind|} => default;
			}
			""";

		string fixedSource = """
			using Nerdbank.MessagePack;

			public enum Op { Create, Delete }

			public class Create
			{
				[UnionDiscriminator(Op.Create)]
				public Op Kind => default;
			}
			""";

		await VerifyCS.VerifyCodeFixAsync(source, fixedSource);
	}

	[Test]
	public async Task LongDefault_CodeFixUsesALongLiteral()
	{
		string source = """
			using Nerdbank.MessagePack;

			public class Create
			{
				[UnionDiscriminator(2L)]
				public long {|NBMsgPack140:Kind|} => default;
			}
			""";

		string fixedSource = """
			using Nerdbank.MessagePack;

			public class Create
			{
				[UnionDiscriminator(0L)]
				public long Kind => default;
			}
			""";

		await VerifyCS.VerifyCodeFixAsync(source, fixedSource);
	}

	[Test]
	public async Task UnsignedDefaults_CodeFixKeepsTheWidth()
	{
		string source = """
			using Nerdbank.MessagePack;

			public class FromUInt
			{
				[UnionDiscriminator(2U)]
				public uint {|NBMsgPack140:Kind|} => default;
			}

			public class FromULong
			{
				[UnionDiscriminator(2UL)]
				public ulong {|NBMsgPack140:Kind|} => default;
			}
			""";

		string fixedSource = """
			using Nerdbank.MessagePack;

			public class FromUInt
			{
				[UnionDiscriminator(0U)]
				public uint Kind => default;
			}

			public class FromULong
			{
				[UnionDiscriminator(0UL)]
				public ulong Kind => default;
			}
			""";

		await VerifyCS.VerifyCodeFixAsync(source, fixedSource);
	}

	[Test]
	public async Task EnumOutsideTheCompilationUnit_CodeFixKeepsTheQualification()
	{
		string source = """
			using Nerdbank.MessagePack;

			namespace Operations
			{
				public enum Op
				{
					Create,
					Delete,
				}
			}

			public class Create
			{
				[UnionDiscriminator(Operations.Op.Delete)]
				public Operations.Op {|NBMsgPack140:Kind|} => default;
			}
			""";

		string fixedSource = """
			using Nerdbank.MessagePack;

			namespace Operations
			{
				public enum Op
				{
					Create,
					Delete,
				}
			}

			public class Create
			{
				[UnionDiscriminator(Operations.Op.Create)]
				public Operations.Op Kind => default;
			}
			""";

		await VerifyCS.VerifyCodeFixAsync(source, fixedSource);
	}

	[Test]
	public async Task KeywordEnumMember_CodeFixEscapesTheName()
	{
		string source = """
			using Nerdbank.MessagePack;

			public enum Op
			{
				@default,
				Create,
			}

			public class Create
			{
				[UnionDiscriminator(Op.Create)]
				public Op {|NBMsgPack140:Kind|} => default;
			}
			""";

		string fixedSource = """
			using Nerdbank.MessagePack;

			public enum Op
			{
				@default,
				Create,
			}

			public class Create
			{
				[UnionDiscriminator(Op.@default)]
				public Op Kind => default;
			}
			""";

		await VerifyCS.VerifyCodeFixAsync(source, fixedSource);
	}

	[Test]
	public async Task IntegerWidths_AreTheSameScalar()
	{
		string source = """
			using Nerdbank.MessagePack;

			public class FromByte { [UnionDiscriminator((byte)1)] public int Kind => 1; }
			public class FromSByte { [UnionDiscriminator((sbyte)1)] public short Kind => 1; }
			public class FromShort { [UnionDiscriminator((short)1)] public long Kind => 1; }
			public class FromUShort { [UnionDiscriminator((ushort)1)] public int Kind => 1; }
			public class FromUInt { [UnionDiscriminator(1U)] public long Kind => 1; }
			public class FromULong { [UnionDiscriminator(1UL)] public int Kind => 1; }
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task StaticProperty_DoesNotCollideWithATypeLevelDiscriminator()
	{
		string source = """
			using Nerdbank.MessagePack;

			[UnionDiscriminator("Kind", "create")]
			public class Create
			{
				public static string Kind => "metadata";

				public string Uri { get; set; }
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task FloatingPointArgument_IsAnUnsupportedType()
	{
		string source = """
			using Nerdbank.MessagePack;

			public class Create
			{
				[UnionDiscriminator(1.0)]
				public int {|NBMsgPack142:Kind|} => 1;
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task PartialFiles_ValidConstantIsNotReportedBecauseAnIgnoredMemberIsFirst()
	{
		VerifyCS.Test test = new()
		{
			TestBehaviors = TestBehaviors.SkipGeneratedSourcesCheck,
		};
		test.TestState.Sources.Add("""
			using PolyType;
			using Nerdbank.MessagePack;

			public partial class Create
			{
				[PropertyShape(Ignore = true), UnionDiscriminator("ignored")]
				public string Hidden => "ignored";
			}
			""");
		test.TestState.Sources.Add("""
			using Nerdbank.MessagePack;

			public partial class Create
			{
				[UnionDiscriminator("create")]
				public string Kind => "create";
			}
			""");

		await test.RunAsync();
	}

	[Test]
	public async Task MissingKeyOnKeyedType_IsAnError()
	{
		string source = """
			using Nerdbank.MessagePack;

			public class Create
			{
				[Key(0)]
				public string Uri { get; set; }

				[UnionDiscriminator("create")]
				public string {|NBMsgPack141:Kind|} => "create";
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task GetterOnlyKey_DoesNotForceAKeyedDiscriminator()
	{
		string source = """
			using Nerdbank.MessagePack;

			[UnionDiscriminator("Kind", "create")]
			public class Create
			{
				[Key(0)]
				public int Computed => 1;

				public string Uri { get; set; }
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task GetterOnlyCollection_StillRequiresAKeyedDiscriminator()
	{
		string source = """
			using System.Collections.Generic;
			using Nerdbank.MessagePack;

			[UnionDiscriminator("Kind", "create")]
			public class {|NBMsgPack141:Create|}
			{
				[Key(0)]
				public List<int> Items { get; } = new();

				public string Uri { get; set; }
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task ConstructorBoundKey_RequiresAKeyedDiscriminator()
	{
		string source = """
			using Nerdbank.MessagePack;

			[UnionDiscriminator("Kind", "create")]
			public class {|NBMsgPack141:Create|}
			{
				public Create(int computed) => this.Computed = computed;

				[Key(0)]
				public int Computed { get; }

				public string Uri { get; set; }
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task KeyOtherThanZero_Warns()
	{
		string source = """
			using Nerdbank.MessagePack;

			public class Create
			{
				[Key(0)]
				public string Uri { get; set; }

				[Key(1), UnionDiscriminator("create")]
				public string {|NBMsgPack144:Kind|} => "create";
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task DuplicateValues_AreAnError()
	{
		string source = """
			using PolyType;
			using Nerdbank.MessagePack;

			[DerivedTypeShape(typeof(Create))]
			[DerivedTypeShape(typeof(Delete))]
			public partial class {|NBMsgPack143:Change|}
			{
			}

			public partial class Create
			{
				[UnionDiscriminator("create")]
				public string Kind => "create";
			}

			public partial class Delete
			{
				[UnionDiscriminator("create")]
				public string Kind => "create";
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task DifferentEnumNames_AreNotDuplicates()
	{
		string source = """
			using PolyType;
			using Nerdbank.MessagePack;

			public enum CreateKind { Create = 0 }
			public enum DeleteKind { Delete = 0 }

			[DerivedTypeShape(typeof(Create))]
			[DerivedTypeShape(typeof(Delete))]
			public partial class Change
			{
			}

			public partial class Create
			{
				[UnionDiscriminator(CreateKind.Create)]
				public CreateKind Kind => CreateKind.Create;
			}

			public partial class Delete
			{
				[UnionDiscriminator(DeleteKind.Delete)]
				public DeleteKind Kind => DeleteKind.Delete;
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task SameEnumMemberNameAndNumber_AreDuplicates()
	{
		string source = """
			using PolyType;
			using Nerdbank.MessagePack;

			public enum CreateKind { Create = 0 }
			public enum AlsoCreate { Create = 0 }

			[DerivedTypeShape(typeof(Create))]
			[DerivedTypeShape(typeof(Delete))]
			public partial class {|NBMsgPack143:Change|}
			{
			}

			public partial class Create
			{
				[UnionDiscriminator(CreateKind.Create)]
				public CreateKind Kind => CreateKind.Create;
			}

			public partial class Delete
			{
				[UnionDiscriminator(AlsoCreate.Create)]
				public AlsoCreate Kind => AlsoCreate.Create;
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task RenamedEnumMembers_AreNotDuplicates()
	{
		string source = """
			using PolyType;
			using Nerdbank.MessagePack;

			public enum CreateKind
			{
				[EnumMemberShape(Name = "create")]
				Create = 0,
			}

			public enum AlsoCreate
			{
				[EnumMemberShape(Name = "delete")]
				Create = 0,
			}

			[DerivedTypeShape(typeof(Create))]
			[DerivedTypeShape(typeof(Delete))]
			public partial class Change
			{
			}

			public partial class Create
			{
				[UnionDiscriminator(CreateKind.Create)]
				public CreateKind Kind => CreateKind.Create;
			}

			public partial class Delete
			{
				[UnionDiscriminator(AlsoCreate.Create)]
				public AlsoCreate Kind => AlsoCreate.Create;
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task CustomConverter_IsNotADuplicate()
	{
		string source = """
			using PolyType;
			using Nerdbank.MessagePack;

			[DerivedTypeShape(typeof(Plain))]
			[DerivedTypeShape(typeof(Encoded))]
			public partial class Change
			{
			}

			public partial class Plain
			{
				[UnionDiscriminator(1)]
				public int Code => 1;
			}

			public partial class Encoded
			{
				[MessagePackConverter(typeof(XorIntConverter))]
				[UnionDiscriminator(1)]
				public int Code => 1;
			}

			public class XorIntConverter : MessagePackConverter<int>
			{
				public override int Read(ref MessagePackReader reader, SerializationContext context) => reader.ReadInt32();

				public override void Write(ref MessagePackWriter writer, in int value, SerializationContext context) => writer.Write(value);
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task IgnoredKey_DoesNotMakeTheTypeKeyed()
	{
		string source = """
			using PolyType;
			using Nerdbank.MessagePack;

			public class Create
			{
				[Key(0), PropertyShape(Ignore = true)]
				public int Hidden { get; set; }

				[UnionDiscriminator("create")]
				public string Kind => "create";
			}

			[UnionDiscriminator("Kind", "create")]
			public class Named
			{
				[Key(0), PropertyShape(Ignore = true)]
				public int Hidden { get; set; }
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task ArrayConstant_IsAnUnsupportedType()
	{
		string source = """
			using Nerdbank.MessagePack;

			[UnionDiscriminator("Kind", new int[] { 1 })]
			public class {|NBMsgPack142:Named|}
			{
			}

			public class Member
			{
				[UnionDiscriminator(new int[] { 1 })]
				public int {|NBMsgPack142:Kind|} => 1;
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task EnumTypeConverter_IsNotADuplicate()
	{
		string source = """
			using PolyType;
			using Nerdbank.MessagePack;

			[MessagePackConverter(typeof(CustomKindConverter))]
			public enum CreateKind { Create = 0 }

			public enum DeleteKind { Create = 0 }

			[DerivedTypeShape(typeof(Create))]
			[DerivedTypeShape(typeof(Delete))]
			public partial class Change
			{
			}

			public partial class Create
			{
				[UnionDiscriminator(CreateKind.Create)]
				public CreateKind Kind => CreateKind.Create;
			}

			public partial class Delete
			{
				[UnionDiscriminator(DeleteKind.Create)]
				public DeleteKind Kind => DeleteKind.Create;
			}

			public class CustomKindConverter : MessagePackConverter<CreateKind>
			{
				public override CreateKind Read(ref MessagePackReader reader, SerializationContext context) => CreateKind.Create;

				public override void Write(ref MessagePackWriter writer, in CreateKind value, SerializationContext context) => writer.Write("custom");
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task SameCaseConstructorParameter_IsRejected()
	{
		string source = """
			using Nerdbank.MessagePack;

			public class Create
			{
				public Create(string Kind) => this.KindValue = Kind;

				[UnionDiscriminator("create")]
				public string {|NBMsgPack141:Kind|} => "create";

				public string KindValue { get; }
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task IgnoredDataMemberKey_DoesNotMakeTheTypeKeyed()
	{
		string source = """
			using System.Runtime.Serialization;
			using Nerdbank.MessagePack;

			[UnionDiscriminator("Kind", "create")]
			public class Named
			{
				[IgnoreDataMember, Key(0)]
				public int Hidden { get; set; }
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task IgnoredMemberDiscriminator_IsNotASecondDeclaration()
	{
		string source = """
			using System.Runtime.Serialization;
			using Nerdbank.MessagePack;

			[UnionDiscriminator("Kind", "create")]
			public class Named
			{
				[IgnoreDataMember, UnionDiscriminator("unused")]
				public string Other => "unused";
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task DataContractExcludesAnUndecoratedDiscriminator()
	{
		string source = """
			using System.Runtime.Serialization;
			using Nerdbank.MessagePack;

			[DataContract, UnionDiscriminator("Kind", "create")]
			public class Named
			{
				[UnionDiscriminator("unused")]
				public string Other => "unused";

				[DataMember]
				public string Uri { get; set; }
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task ConstantField_IsStillRejected()
	{
		string source = """
			using Nerdbank.MessagePack;

			[UnionDiscriminator("Kind", "create")]
			public class Named
			{
				[UnionDiscriminator("unused")]
				public const string {|NBMsgPack141:Other|} = "unused";
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task ParameterRenamedAwayFromTheDiscriminator_IsAccepted()
	{
		string source = """
			using PolyType;
			using Nerdbank.MessagePack;

			public class Create
			{
				public Create([ParameterShape(Name = "Payload")] string kind) => this.Payload = kind;

				[UnionDiscriminator("create")]
				public string Kind => "create";

				public string Payload { get; }
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task ParameterRenamedToTheDiscriminator_IsRejected()
	{
		string source = """
			using PolyType;
			using Nerdbank.MessagePack;

			public class Create
			{
				public Create([ParameterShape(Name = "Kind")] string payload) => this.Payload = payload;

				[UnionDiscriminator("create")]
				public string {|NBMsgPack141:Kind|} => "create";

				public string Payload { get; }
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task ConcreteBase_DifferentDiscriminatorName_IsAnError()
	{
		string source = """
			using PolyType;
			using Nerdbank.MessagePack;

			[DerivedTypeShape(typeof(ActionDerived))]
			[UnionDiscriminator("Kind", "base")]
			public partial record {|NBMsgPack143:ConcreteNamedBase|}
			{
			}

			[UnionDiscriminator("Action", "go")]
			public partial record ActionDerived : ConcreteNamedBase;
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task ConcreteBase_SharedName_IsAccepted()
	{
		string source = """
			using PolyType;
			using Nerdbank.MessagePack;

			[DerivedTypeShape(typeof(EditDerived))]
			[UnionDiscriminator("Kind", "base")]
			public partial record ConcreteSharedBase
			{
			}

			[UnionDiscriminator("Kind", "edit")]
			public partial record EditDerived : ConcreteSharedBase;
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task AbstractBase_IsNotIncluded()
	{
		string source = """
			using PolyType;
			using Nerdbank.MessagePack;

			[DerivedTypeShape(typeof(ActionDerived))]
			[UnionDiscriminator("Kind", "base")]
			public abstract partial record AbstractNamedBase;

			[UnionDiscriminator("Action", "go")]
			public partial record ActionDerived : AbstractNamedBase;
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task InheritedDiscriminator_IsPartOfTheDerivedContract()
	{
		string source = """
			using Nerdbank.MessagePack;

			public class BaseChange
			{
				[UnionDiscriminator("create")]
				public string Kind => "create";
			}

			public class {|NBMsgPack141:DerivedDelete|} : BaseChange
			{
				[UnionDiscriminator("delete")]
				public string Other => "delete";
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task InheritedDiscriminators_MustAgreeAcrossUnionCases()
	{
		string source = """
			using PolyType;
			using Nerdbank.MessagePack;

			[DerivedTypeShape(typeof(CreateCase))]
			[DerivedTypeShape(typeof(DeleteCase))]
			public abstract partial class {|NBMsgPack143:FileChange|}
			{
			}

			public class CreateBase
			{
				[UnionDiscriminator("create")]
				public string Kind => "create";
			}

			public class CreateCase : CreateBase
			{
			}

			public class DeleteCase : CreateBase
			{
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}
}
