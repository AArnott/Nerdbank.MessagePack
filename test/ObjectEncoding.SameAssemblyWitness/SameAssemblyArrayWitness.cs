// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Nerdbank.MessagePack;
using PolyType;

namespace ObjectEncoding.SameAssemblyWitness;

/// <summary>
/// Witness that generates an array converter for <see cref="ArrayWitnessPerson"/>.
/// </summary>
[GenerateShapeFor<ArrayWitnessPerson>]
[MessagePackObjectEncoding(Nerdbank.MessagePack.ObjectEncoding.Array)]
public partial class SameAssemblyArrayWitness;
