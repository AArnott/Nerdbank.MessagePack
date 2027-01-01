// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using LazyLoading.Consumer;
using LazyLoading.Models;

/// <summary>
/// Touches shaped types without referencing MessagePack APIs, so JIT of this path cannot load the serializer.
/// </summary>
internal static class TouchDriver
{
	internal static int Run()
	{
		LocalModel local = new() { Name = "local" };
		Person person = new() { Name = "pat" };
		Console.WriteLine(local.Name + ":" + person.Name);
		PrintLoadedAssemblies();
		return 0;
	}

	internal static void PrintLoadedAssemblies()
	{
		foreach (string? name in AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetName().Name).OrderBy(name => name, StringComparer.Ordinal))
		{
			Console.WriteLine("ASM " + name);
		}
	}
}
