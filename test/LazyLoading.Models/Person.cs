// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using PolyType;

namespace LazyLoading.Models;

/// <summary>
/// A shaped model defined in a referenced assembly.
/// </summary>
[GenerateShape]
public partial class Person
{
	/// <summary>
	/// Gets or sets the person's name.
	/// </summary>
	public string? Name { get; set; }
}
