// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

namespace Nerdbank.MessagePack;

/// <summary>
/// Records a source-generated converter factory or factory preserver nested on the annotated type.
/// </summary>
/// <remarks>
/// <para>
/// The source generator applies this attribute to data types, witnesses, and the
/// assembly shape provider. The constructor preserves the nested type so NativeAOT can activate
/// it without annotating the application's generic type arguments.
/// </para>
/// <para>
/// Generic data types prefer a PolyType associated type shape when the MSBuild stub target is
/// present. When that stub is absent, this attribute still roots the nested factory, and generated
/// preserve methods register each closed generic factory directly.
/// </para>
/// <para>
/// This attribute is not intended for application use.
/// </para>
/// </remarks>
/// <param name="factoryType">The generated nested factory or preserver type.</param>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface, AllowMultiple = true, Inherited = false)]
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class GeneratedMessagePackFactoryAttribute(
	[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.NonPublicConstructors)] Type factoryType) : Attribute
{
	/// <summary>
	/// Gets the generated nested factory or preserver type.
	/// </summary>
	[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicParameterlessConstructor | DynamicallyAccessedMemberTypes.NonPublicConstructors)]
	public Type FactoryType { get; } = factoryType;
}
