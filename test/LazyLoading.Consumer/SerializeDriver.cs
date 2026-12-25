// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using LazyLoading.Consumer;
using LazyLoading.Models;
using LazyLoading.Unrelated;
using Nerdbank.MessagePack;

/// <summary>
/// Serializes shaped types so the lazy-loading test can observe assemblies loaded by serialization.
/// </summary>
internal static class SerializeDriver
{
	internal static int Run()
	{
		MessagePackSerializer serializer = new();
		LocalModel local = new() { Name = "local" };
		byte[] localBytes = serializer.Serialize(local);
		LocalModel? localRoundtrip = serializer.Deserialize<LocalModel>(localBytes);
		if (localRoundtrip?.Name != "local")
		{
			return 2;
		}

		Person person = new() { Name = "pat" };
		byte[] personBytes = serializer.Serialize(person);
		Person? personRoundtrip = serializer.Deserialize<Person>(personBytes);
		if (personRoundtrip?.Name != "pat")
		{
			return 3;
		}

		UnrelatedModel unrelated = new() { Label = "later" };
		byte[] unrelatedBytes = serializer.Serialize(unrelated);
		UnrelatedModel? unrelatedRoundtrip = serializer.Deserialize<UnrelatedModel>(unrelatedBytes);
		if (unrelatedRoundtrip?.Label != "later")
		{
			return 4;
		}

		TouchDriver.PrintLoadedAssemblies();
		return 0;
	}
}
