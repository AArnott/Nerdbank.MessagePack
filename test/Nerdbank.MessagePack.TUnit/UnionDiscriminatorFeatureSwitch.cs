// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;

// JIT tests leave union discriminators enabled, so they execute UnionDiscriminatorVisitor and never
// enter the StandardVisitor methods it overrides. NativeAOT coverage files are empty. A coverage run
// sets NBMP_UNION_DISCRIMINATORS=0 to record that path.
internal static class UnionDiscriminatorFeatureSwitch
{
	[ModuleInitializer]
	internal static void Apply()
	{
		if (Environment.GetEnvironmentVariable("NBMP_UNION_DISCRIMINATORS") == "0")
		{
			AppContext.SetSwitch("Feature.MessagePack.UnionDiscriminators", false);
		}
	}
}
