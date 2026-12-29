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

			(bool hasMapOptIn, bool hasArrayOptIn) = CompilationHasEncodings(context.Compilation);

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

	private static (bool Map, bool Array) CompilationHasEncodings(Compilation compilation)
	{
		bool map = false;
		bool array = false;
		ConsiderAssembly(compilation.Assembly, ref map, ref array);
		if (map && array)
		{
			return (true, true);
		}

		foreach (IAssemblySymbol referenced in compilation.SourceModule.ReferencedAssemblySymbols)
		{
			if (IsFrameworkAssembly(referenced))
			{
				continue;
			}

			ConsiderAssembly(referenced, ref map, ref array);
			if (map && array)
			{
				break;
			}
		}

		return (map, array);
	}

	private static void ConsiderAssembly(IAssemblySymbol assembly, ref bool map, ref bool array)
	{
		ConsiderSymbol(assembly, ref map, ref array);
		ConsiderNamespace(assembly.GlobalNamespace, ref map, ref array);
	}

	private static void ConsiderNamespace(INamespaceSymbol ns, ref bool map, ref bool array)
	{
		foreach (INamedTypeSymbol type in ns.GetTypeMembers())
		{
			ConsiderType(type, ref map, ref array);
			if (map && array)
			{
				return;
			}
		}

		foreach (INamespaceSymbol child in ns.GetNamespaceMembers())
		{
			ConsiderNamespace(child, ref map, ref array);
			if (map && array)
			{
				return;
			}
		}
	}

	private static void ConsiderType(INamedTypeSymbol type, ref bool map, ref bool array)
	{
		ConsiderSymbol(type, ref map, ref array);
		foreach (INamedTypeSymbol nested in type.GetTypeMembers())
		{
			ConsiderType(nested, ref map, ref array);
			if (map && array)
			{
				return;
			}
		}
	}

	private static void ConsiderSymbol(ISymbol symbol, ref bool map, ref bool array)
	{
		foreach (AttributeData attribute in symbol.GetAttributes())
		{
			if (attribute.AttributeClass?.Name != "MessagePackObjectEncodingAttribute" ||
				attribute.AttributeClass.ContainingNamespace?.ToDisplayString() != "Nerdbank.MessagePack" ||
				attribute.ConstructorArguments is not [{ Value: int value }])
			{
				continue;
			}

			map |= (value & 1) != 0;
			array |= (value & 2) != 0;
		}
	}

	private static bool IsFrameworkAssembly(IAssemblySymbol assembly)
	{
		string name = assembly.Identity.Name;
		return name is "mscorlib" or "netstandard" or "System" or "WindowsBase" ||
			name.StartsWith("System.", StringComparison.Ordinal) ||
			name.StartsWith("Microsoft.", StringComparison.Ordinal);
	}
}
