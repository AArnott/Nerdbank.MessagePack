// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace ObjectEncoding.Models;

/// <summary>
/// A generic data type declared in an assembly that does not generate MessagePack converters.
/// </summary>
/// <typeparam name="T">The boxed value type.</typeparam>
public class SharedBox<T>
{
	/// <summary>
	/// Gets or sets the boxed value.
	/// </summary>
	public T? Value { get; set; }
}
