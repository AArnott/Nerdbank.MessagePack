// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel;

namespace Nerdbank.MessagePack;

/// <summary>
/// Records the MessagePack object encodings compiled for a source-generated type.
/// </summary>
/// <remarks>
/// The source generator applies this attribute to partial types that host a nested converter factory.
/// JIT runtimes read it to emulate NativeAOT encoding limits without instantiating generated factories.
/// This attribute is not intended for application use.
/// </remarks>
/// <param name="encoding">The encodings compiled for the type.</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface, AllowMultiple = false, Inherited = false)]
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class GeneratedMessagePackObjectEncodingAttribute(ObjectEncoding encoding) : Attribute
{
	/// <summary>
	/// Gets the encodings compiled for the type.
	/// </summary>
	public ObjectEncoding Encoding { get; } = encoding;
}
