// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Nerdbank.MessagePack.Analyzers;

/// <summary>
/// Flags serializer settings that select a non-default object encoding unless the compilation opts into that encoding.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class ObjectEncodingAnalyzer : DiagnosticAnalyzer
{
	/// <summary>
	/// Diagnostic ID for a serializer setting that needs a matching object-encoding opt-in.
	/// </summary>
	public const string DiagnosticId = "NBMsgPack130";

	/// <summary>
	/// Descriptor for <see cref="DiagnosticId"/>.
	/// </summary>
	public static readonly DiagnosticDescriptor Descriptor = new(
		id: DiagnosticId,
		title: Strings.NBMsgPack130_Title,
		messageFormat: Strings.NBMsgPack130_MessageFormat,
		category: "Usage",
		defaultSeverity: DiagnosticSeverity.Warning,
		isEnabledByDefault: true,
		helpLinkUri: AnalyzerUtilities.GetHelpLink(DiagnosticId));

	/// <inheritdoc/>
	public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Descriptor];

	/// <inheritdoc/>
	public override void Initialize(AnalysisContext context)
	{
		context.EnableConcurrentExecution();
		context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);

		context.RegisterCompilationStartAction(static context =>
		{
			INamedTypeSymbol? serializer = context.Compilation.GetTypeByMetadataName("Nerdbank.MessagePack.MessagePackSerializer");
			if (serializer is null)
			{
				return;
			}

			bool hasMapOptIn = CompilationHasEncoding(context.Compilation, map: true);
			bool hasArrayOptIn = CompilationHasEncoding(context.Compilation, map: false);

			context.RegisterOperationAction(
				context => AnalyzeAssignment(context, serializer, hasMapOptIn, hasArrayOptIn),
				OperationKind.SimpleAssignment);
		});
	}

	private static void AnalyzeAssignment(OperationAnalysisContext context, INamedTypeSymbol serializer, bool hasMapOptIn, bool hasArrayOptIn)
	{
		if (context.Operation is not ISimpleAssignmentOperation assignment ||
			assignment.Target is not IPropertyReferenceOperation property ||
			!SymbolEqualityComparer.Default.Equals(property.Property.ContainingType, serializer))
		{
			return;
		}

		bool needsMap;
		if (property.Property.Name == "IgnoreKeyAttributes")
		{
			needsMap = true;
		}
		else if (property.Property.Name == "PerfOverSchemaStability")
		{
			needsMap = false;
		}
		else
		{
			return;
		}

		if (!RequiresOptIn(assignment.Value))
		{
			return;
		}

		if (needsMap ? hasMapOptIn : hasArrayOptIn)
		{
			return;
		}

		string encoding = needsMap ? "Map" : "Array";
		context.ReportDiagnostic(Diagnostic.Create(Descriptor, assignment.Syntax.GetLocation(), property.Property.Name, encoding));
	}

	private static bool RequiresOptIn(IOperation value)
	{
		if (value.ConstantValue is { HasValue: true, Value: bool flag })
		{
			return flag;
		}

		return value.ConstantValue.HasValue is false;
	}

	private static bool CompilationHasEncoding(Compilation compilation, bool map)
	{
		if (SymbolHasEncoding(compilation.Assembly, map))
		{
			return true;
		}

		if (NamespaceHasEncoding(compilation.Assembly.GlobalNamespace, map))
		{
			return true;
		}

		foreach (IAssemblySymbol referenced in compilation.SourceModule.ReferencedAssemblySymbols)
		{
			if (SymbolHasEncoding(referenced, map) || NamespaceHasEncoding(referenced.GlobalNamespace, map))
			{
				return true;
			}
		}

		return false;
	}

	private static bool NamespaceHasEncoding(INamespaceSymbol ns, bool map)
	{
		foreach (INamedTypeSymbol type in ns.GetTypeMembers())
		{
			if (TypeHasEncoding(type, map))
			{
				return true;
			}
		}

		foreach (INamespaceSymbol child in ns.GetNamespaceMembers())
		{
			if (NamespaceHasEncoding(child, map))
			{
				return true;
			}
		}

		return false;
	}

	private static bool TypeHasEncoding(INamedTypeSymbol type, bool map)
	{
		if (SymbolHasEncoding(type, map))
		{
			return true;
		}

		foreach (INamedTypeSymbol nested in type.GetTypeMembers())
		{
			if (TypeHasEncoding(nested, map))
			{
				return true;
			}
		}

		return false;
	}

	private static bool SymbolHasEncoding(ISymbol symbol, bool map)
	{
		foreach (AttributeData attribute in symbol.GetAttributes())
		{
			if (attribute.AttributeClass?.Name != "MessagePackObjectEncodingAttribute" ||
				attribute.AttributeClass.ContainingNamespace?.ToDisplayString() != "Nerdbank.MessagePack" ||
				attribute.ConstructorArguments is not [{ Value: int value }])
			{
				continue;
			}

			int required = map ? 1 : 2;
			if ((value & required) != 0)
			{
				return true;
			}
		}

		return false;
	}
}
