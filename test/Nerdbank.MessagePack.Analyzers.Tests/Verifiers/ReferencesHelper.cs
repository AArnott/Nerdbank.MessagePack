// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using PolyType;

internal static class ReferencesHelper
{
#if NET
	internal static ReferenceAssemblies References = new(
		"net10.0",
		new PackageIdentity("Microsoft.NETCore.App.Ref", "10.0.0"),
		Path.Combine("ref", "net10.0"));
#else
	internal static ReferenceAssemblies References = ReferenceAssemblies.NetFramework.Net472.Default
		.WithPackages([
			new PackageIdentity("System.Memory", "4.6.3"),
			new PackageIdentity("System.Runtime.Serialization.Primitives", "4.3.0"),

			// Keep this pin aligned with the library's System.Text.Json PackageVersion so net472 analyzer tests do not hit CS1705.
			// renovate: datasource=nuget depName=System.Text.Json
			new PackageIdentity("System.Text.Json", "10.0.16"),
		]);
#endif

	internal static IEnumerable<MetadataReference> GetReferences()
	{
		yield return MetadataReference.CreateFromFile(typeof(MessagePackSerializer).Assembly.Location);
		yield return MetadataReference.CreateFromFile(typeof(GenerateShapeAttribute).Assembly.Location);
	}
}
