// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using PolyType;

namespace LazyLoading.Unrelated;

/// <summary>
/// A shaped type in an assembly that the lazy-loading consumer references but does not use until serialization of this type.
/// </summary>
[GenerateShape]
public partial class UnrelatedModel
{
	/// <summary>
	/// Gets or sets a label used only to keep the type non-empty.
	/// </summary>
	public string? Label { get; set; }
}
