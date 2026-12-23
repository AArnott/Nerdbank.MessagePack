// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Nerdbank.MessagePack;
using ObjectEncoding.Models;
using PolyType;

/// <summary>
/// Witness that generates a map converter for <see cref="SharedPerson"/>.
/// </summary>
[GenerateShapeFor<SharedPerson>]
[MessagePackObjectEncoding(Nerdbank.MessagePack.ObjectEncoding.Map)]
public partial class MapWitness;
