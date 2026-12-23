// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace ObjectEncoding.Models;

/// <summary>
/// A data type declared in an assembly that does not generate MessagePack converters.
/// </summary>
public class SharedPerson
{
	/// <summary>
	/// Gets or sets the person's name.
	/// </summary>
	public string? Name { get; set; }

	/// <summary>
	/// Gets or sets the person's age.
	/// </summary>
	public int Age { get; set; }
}
