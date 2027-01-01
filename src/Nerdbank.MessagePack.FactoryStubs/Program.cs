// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Nerdbank.MessagePack.Analyzers;

if (args.Length < 2)
{
	Console.Error.WriteLine("Usage: Nerdbank.MessagePack.FactoryStubs <output-path> <response-file>");
	return 1;
}

string outputPath = args[0];
string responsePath = args[1];
List<string> sources = [];
List<string> references = [];
List<string> defines = [];
foreach (string rawLine in File.ReadAllLines(responsePath))
{
	string line = rawLine.Trim();
	if (line.Length == 0)
	{
		continue;
	}

	if (line.StartsWith("source:", StringComparison.Ordinal))
	{
		sources.Add(line.Substring("source:".Length));
	}
	else if (line.StartsWith("reference:", StringComparison.Ordinal))
	{
		references.Add(line.Substring("reference:".Length));
	}
	else if (line.StartsWith("define:", StringComparison.Ordinal))
	{
		defines.Add(line.Substring("define:".Length));
	}
}

List<SyntaxTree> trees = [];
CSharpParseOptions parseOptions = CSharpParseOptions.Default
	.WithLanguageVersion(LanguageVersion.Preview)
	.WithPreprocessorSymbols(defines);
foreach (string source in sources)
{
	if (File.Exists(source))
	{
		trees.Add(CSharpSyntaxTree.ParseText(File.ReadAllText(source), parseOptions, source));
	}
}

List<MetadataReference> metadataReferences = [];
foreach (string reference in references.Distinct(StringComparer.OrdinalIgnoreCase))
{
	if (File.Exists(reference))
	{
		metadataReferences.Add(MetadataReference.CreateFromFile(reference));
	}
}

CSharpCompilation compilation = CSharpCompilation.Create(
	"FactoryStubCompilation",
	trees,
	metadataReferences,
	new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

string generated = FactoryStubEmitter.Emit(compilation);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
if (!File.Exists(outputPath) || File.ReadAllText(outputPath) != generated)
{
	File.WriteAllText(outputPath, generated);
}
else
{
	File.SetLastWriteTimeUtc(outputPath, DateTime.UtcNow);
}

return 0;
