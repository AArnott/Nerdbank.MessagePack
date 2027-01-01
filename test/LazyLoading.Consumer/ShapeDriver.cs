// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using LazyLoading.Consumer;
using LazyLoading.Models;
using PolyType;

/// <summary>
/// Retrieves PolyType shapes for shaped types without invoking MessagePack serialization.
/// </summary>
internal static class ShapeDriver
{
	internal static int Run()
	{
		LocalModel local = new() { Name = "local" };
		Person person = new() { Name = "pat" };
		_ = GetShape<LocalModel>();
		_ = GetShape<Person>();
		Console.WriteLine(local.Name + ":" + person.Name);
		TouchDriver.PrintLoadedAssemblies();
		return 0;
	}

	private static ITypeShape<T> GetShape<T>()
		where T : IShapeable<T>
		=> T.GetTypeShape();
}
