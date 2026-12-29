// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Nerdbank.MessagePack;
using PolyType;

MessagePackSerializer serializer = new();
Box<int> value = new() { Value = 3 };
ITypeShape<Box<int>> shape = BoxWitness.GeneratedTypeShapeProvider.GetTypeShapeOrThrow<Box<int>>();
byte[] bytes = Wrapper.Wrap(serializer, value, shape);
Console.WriteLine(bytes.Length);

public partial class Box<T>
{
	public T? Value { get; set; }
}

internal static class Wrapper
{
	internal static byte[] Wrap<T>(MessagePackSerializer serializer, T value, ITypeShape<T> shape)
		=> serializer.Serialize(value, shape);
}

[GenerateShapeFor<Box<int>>]
internal partial class BoxWitness;
