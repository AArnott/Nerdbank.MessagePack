// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using VerifyCS = CodeFixVerifier<Nerdbank.MessagePack.Analyzers.ObjectEncodingAnalyzer, Microsoft.CodeAnalysis.Testing.EmptyCodeFixProvider>;

public class ObjectEncodingAnalyzerTests
{
	[Test]
	public async Task ConstantTrueWithoutOptInWarns()
	{
		string source = /* lang=c#-test */ """
			using Nerdbank.MessagePack;

			class C
			{
				void M()
				{
					_ = new MessagePackSerializer { [|PerfOverSchemaStability = true|] };
					_ = new MessagePackSerializer { [|IgnoreKeyAttributes = true|] };
				}
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task ConstantFalseDoesNotWarn()
	{
		string source = /* lang=c#-test */ """
			using Nerdbank.MessagePack;

			class C
			{
				void M()
				{
					_ = new MessagePackSerializer { PerfOverSchemaStability = false, IgnoreKeyAttributes = false };
				}
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task NonConstantAssignmentWarns()
	{
		string source = /* lang=c#-test */ """
			using Nerdbank.MessagePack;

			class C
			{
				void M(bool flag, MessagePackSerializer serializer)
				{
					_ = serializer with { [|PerfOverSchemaStability = flag|] };
					_ = serializer with { [|IgnoreKeyAttributes = flag|] };
				}
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}

	[Test]
	public async Task MatchingAttributeSuppressesWarning()
	{
		string source = /* lang=c#-test */ """
			using Nerdbank.MessagePack;

			[assembly: MessagePackObjectEncoding(ObjectEncoding.Both)]

			class C
			{
				void M(bool flag)
				{
					_ = new MessagePackSerializer { PerfOverSchemaStability = true, IgnoreKeyAttributes = true };
					_ = new MessagePackSerializer { PerfOverSchemaStability = flag };
				}
			}
			""";

		await VerifyCS.VerifyAnalyzerAsync(source);
	}
}
