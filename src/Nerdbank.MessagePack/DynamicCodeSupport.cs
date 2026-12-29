// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Runtime.CompilerServices;

namespace Nerdbank.MessagePack;

/// <summary>
/// Reports whether the current runtime can emit dynamic code.
/// </summary>
internal static class DynamicCodeSupport
{
#if !NET
	/// <summary>
	/// Caches the downlevel runtime's dynamic-code capability.
	/// </summary>
	private static readonly bool DownlevelIsSupported = DetectDownlevelSupport();
#endif

	/// <summary>
	/// Gets a value indicating whether reflection-based generic instantiation is available.
	/// </summary>
	internal static bool IsSupported =>
#if NET
		RuntimeFeature.IsDynamicCodeSupported;
#else
		DownlevelIsSupported;
#endif

#if !NET

	/// <summary>
	/// Detects whether the current downlevel runtime supports dynamic code.
	/// </summary>
	/// <returns>
	/// <see langword="false"/> when the runtime reports that dynamic code is unavailable;
	/// otherwise <see langword="true"/>.
	/// </returns>
	/// <remarks>
	/// .NET 8 and .NET 9 applications consume the netstandard2.0 library asset, including NativeAOT.
	/// Those runtimes expose <c>RuntimeFeature.IsDynamicCodeSupported</c> even though this target framework does not.
	/// </remarks>
	private static bool DetectDownlevelSupport()
	{
		Type? runtimeFeature = Type.GetType("System.Runtime.CompilerServices.RuntimeFeature");
		PropertyInfo? property = runtimeFeature?.GetProperty("IsDynamicCodeSupported", BindingFlags.Public | BindingFlags.Static);
		return property?.GetValue(null) is not false;
	}
#endif
}
