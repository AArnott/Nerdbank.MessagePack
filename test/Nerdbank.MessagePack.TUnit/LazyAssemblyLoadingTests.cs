// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if NET
using System.Diagnostics;
using System.Reflection;
#endif

/// <summary>
/// Verifies that generated converter hooks do not load <c>Nerdbank.MessagePack</c> until serialization runs.
/// </summary>
public partial class LazyAssemblyLoadingTests
{
	/// <summary>
	/// Touching a consumer assembly and constructing shaped types must not load MessagePack or unrelated shaped assemblies.
	/// </summary>
	[Test]
	public void TouchingShapedTypesDoesNotLoadMessagePackOrUnrelatedAssemblies()
	{
#if NET
		if (!System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported)
		{
			Skip.Test("Lazy assembly-loading verification requires a JIT process that can launch the consumer assembly.");
			return;
		}
#else
		Skip.Test("Lazy assembly-loading verification launches a modern .NET consumer process.");
#endif

#if NET
		string consumerPath = GetConsumerAssemblyPath();
		ProcessResult touch = RunConsumer(consumerPath, "touch");
		Assert.Equal(0, touch.ExitCode);
		Assert.Contains("LazyLoading.Consumer", touch.Assemblies);
		Assert.Contains("LazyLoading.Models", touch.Assemblies);
		Assert.DoesNotContain("Nerdbank.MessagePack", touch.Assemblies);
		Assert.DoesNotContain("LazyLoading.Unrelated", touch.Assemblies);

		ProcessResult shape = RunConsumer(consumerPath, "shape");
		Assert.Equal(0, shape.ExitCode);
		Assert.Contains("LazyLoading.Consumer", shape.Assemblies);
		Assert.Contains("LazyLoading.Models", shape.Assemblies);
		Assert.Contains("PolyType", shape.Assemblies);
		Assert.DoesNotContain("Nerdbank.MessagePack", shape.Assemblies);
		Assert.DoesNotContain("LazyLoading.Unrelated", shape.Assemblies);

		ProcessResult serialize = RunConsumer(consumerPath, "serialize");
		Assert.Equal(0, serialize.ExitCode);
		Assert.Contains("Nerdbank.MessagePack", serialize.Assemblies);
		Assert.Contains("LazyLoading.Unrelated", serialize.Assemblies);
#endif
	}

#if NET
	private static string GetConsumerAssemblyPath()
	{
		string? configuredPath = typeof(LazyAssemblyLoadingTests).Assembly
			.GetCustomAttributes<AssemblyMetadataAttribute>()
			.FirstOrDefault(attribute => attribute.Key == "LazyLoadingConsumerPath")
			?.Value;
		Assert.False(string.IsNullOrEmpty(configuredPath), "The TUnit project must supply LazyLoadingConsumerPath metadata.");
		Assert.True(File.Exists(configuredPath), $"The lazy-loading consumer assembly was not found at '{configuredPath}'.");
		return configuredPath!;
	}

	private static ProcessResult RunConsumer(string consumerPath, string argument)
	{
		ProcessStartInfo startInfo = new()
		{
			FileName = "dotnet",
			ArgumentList = { "exec", consumerPath, argument },
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
		};

		using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException("Failed to start the lazy-loading consumer process.");
		Task<string> errorTask = process.StandardError.ReadToEndAsync();
		string output = process.StandardOutput.ReadToEnd();
		string error = errorTask.GetAwaiter().GetResult();
		process.WaitForExit();
		if (process.ExitCode != 0)
		{
			Assert.Fail($"Consumer process '{argument}' failed with exit code {process.ExitCode}.{Environment.NewLine}{output}{Environment.NewLine}{error}");
		}

		HashSet<string> assemblies = output
			.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
			.Where(line => line.StartsWith("ASM ", StringComparison.Ordinal))
			.Select(line => line.Substring(4))
			.ToHashSet(StringComparer.Ordinal);
		Assert.True(assemblies.Count > 0, $"Consumer process '{argument}' did not report loaded assemblies.{Environment.NewLine}{output}{Environment.NewLine}{error}");
		return new ProcessResult(process.ExitCode, assemblies);
	}

	private sealed partial record ProcessResult(int ExitCode, HashSet<string> Assemblies);
#endif
}
