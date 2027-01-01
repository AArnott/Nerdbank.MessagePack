// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using PolyType;

namespace ObjectEncoding.V1Models;

/// <summary>
/// A shaped type compiled without the v2 object converter generator.
/// </summary>
[GenerateShape]
public partial class V1Person
{
	/// <summary>
	/// Gets or sets a value stored by the model.
	/// </summary>
	public int Value { get; set; }
}
