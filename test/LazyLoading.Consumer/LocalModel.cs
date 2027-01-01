// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using PolyType;

namespace LazyLoading.Consumer;

/// <summary>
/// A shaped type defined in the lazy-loading consumer assembly.
/// </summary>
[GenerateShape]
public partial class LocalModel
{
	/// <summary>
	/// Gets or sets the model name.
	/// </summary>
	public string? Name { get; set; }
}
