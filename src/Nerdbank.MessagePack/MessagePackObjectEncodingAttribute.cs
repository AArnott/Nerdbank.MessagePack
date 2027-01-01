// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Nerdbank.MessagePack;

/// <summary>
/// Selects which MessagePack object encodings the source generator emits for a type.
/// </summary>
/// <remarks>
/// <see cref="Default"/> emits only the type's natural encoding: a map for types without <see cref="KeyAttribute"/>,
/// and an array for types whose serialized members use <see cref="KeyAttribute"/>.
/// A more specific attribute overrides a broader one: a type attribute wins over a witness attribute,
/// and a witness attribute wins over an assembly attribute.
/// </remarks>
[Flags]
public enum ObjectEncoding
{
	/// <summary>
	/// Emit only the type's natural map or array encoding.
	/// </summary>
	Default = 0,

	/// <summary>
	/// Emit a map-encoding converter factory.
	/// </summary>
	Map = 1,

	/// <summary>
	/// Emit an array-encoding converter factory.
	/// </summary>
	Array = 2,

	/// <summary>
	/// Emit both map-encoding and array-encoding converter factories.
	/// </summary>
	Both = Map | Array,
}

/// <summary>
/// Opts a type, witness, or assembly into generated MessagePack object converter factories for the selected encodings.
/// </summary>
/// <remarks>
/// <para>
/// Generated factories bake one encoding so NativeAOT can omit the unused map or array converter.
/// Apply this attribute when a serializer must use the other encoding, or both, because of
/// <see cref="MessagePackSerializer.PerfOverSchemaStability"/> or <see cref="MessagePackSerializer.IgnoreKeyAttributes"/>.
/// </para>
/// <para>
/// The attribute may be applied to an assembly, a data type, or a witness type that declares
/// <c>GenerateShape</c> or <c>GenerateShapeFor</c>.
/// </para>
/// </remarks>
/// <param name="encoding">The encodings to generate.</param>
[AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface, AllowMultiple = false, Inherited = false)]
public sealed class MessagePackObjectEncodingAttribute(ObjectEncoding encoding) : Attribute
{
	/// <summary>
	/// Gets the encodings this attribute requests.
	/// </summary>
	public ObjectEncoding Encoding { get; } = encoding;
}
