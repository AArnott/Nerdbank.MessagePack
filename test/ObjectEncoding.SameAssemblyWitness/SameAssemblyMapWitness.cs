// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Nerdbank.MessagePack;
using PolyType;

namespace ObjectEncoding.SameAssemblyWitness;

/// <summary>
/// Witness that generates a map converter for <see cref="MapWitnessPerson"/>.
/// </summary>
[GenerateShapeFor<MapWitnessPerson>]
[MessagePackObjectEncoding(Nerdbank.MessagePack.ObjectEncoding.Map)]
public partial class SameAssemblyMapWitness;
