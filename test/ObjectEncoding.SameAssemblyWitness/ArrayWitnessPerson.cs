// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace ObjectEncoding.SameAssemblyWitness;

/// <summary>
/// A same-assembly type whose encoding is selected only by a witness.
/// </summary>
public class ArrayWitnessPerson
{
	/// <summary>
	/// Gets or sets the person's name.
	/// </summary>
	public string? Name { get; set; }
}
