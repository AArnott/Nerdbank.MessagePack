// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if !DOCFX

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

namespace Nerdbank.MessagePack;

/// <summary>
/// Extension members for the <see cref="StructuralEqualityComparer"/> class.
/// </summary>
public static class StructuralEqualityComparerExtensions
{
	extension(StructuralEqualityComparer)
	{
		/// <summary>
		/// Gets a deep by-value equality comparer for the type <typeparamref name="T"/>, without hash collision resistance.
		/// </summary>
		/// <typeparam name="T">The type to be compared.</typeparam>
		/// <returns>The equality comparer.</returns>
		/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
		/// <remarks>
		/// <para>
		/// This overload should only be used when <typeparamref name="T"/> is decorated with a <see cref="GenerateShapeAttribute"/>.
		/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="GetDefault{T, TProvider}"/> instead,
		/// or use <see cref="StructuralEqualityComparer.GetDefault{T}(ITypeShape{T})"/> for an option that does not require source generation.
		/// </para>
		/// <para>
		/// See the remarks on <see cref="StructuralEqualityComparer"/> for important notes about correctness of this implementation.
		/// </para>
		/// </remarks>
#if NET
		[EditorBrowsable(EditorBrowsableState.Never)]
		[Obsolete("Use the StructuralEqualityComparer.GetDefault<T>() method instead. Check that T actually has a [GenerateShape] attribute or otherwise implements IShapeable<T> to avoid a runtime failure.", error: true)]
#endif
		public static IEqualityComparer<T> GetDefault<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicMethods)] T>()
		{
			GeneratedObjectConverterFacts.PreserveObjectFactory<T>();
			return (IEqualityComparer<T>)StructuralEqualityComparer.DefaultEqualityComparerCache.GetOrAdd(TypeShapeResolver.ResolveDynamicOrThrow<T>())!;
		}

		/// <summary>
		/// Gets a deep by-value equality comparer for the type <typeparamref name="T"/>, with hash collision resistance.
		/// </summary>
		/// <typeparam name="T">The type to be compared.</typeparam>
		/// <returns>The equality comparer.</returns>
		/// <exception cref="NotSupportedException">Thrown if <typeparamref name="T"/> has no type shape created via the <see cref="GenerateShapeAttribute"/> source generator.</exception>
		/// <remarks>
		/// <para>
		/// This overload should only be used when <typeparamref name="T"/> is decorated with a <see cref="GenerateShapeAttribute"/>.
		/// For non-decorated types, apply <see cref="GenerateShapeForAttribute{T}"/> to a witness type and call <see cref="GetHashCollisionResistant{T, TProvider}"/> instead,
		/// or use <see cref="StructuralEqualityComparer.GetHashCollisionResistant{T}(ITypeShape{T})"/> for an option that does not require source generation.
		/// </para>
		/// <para>
		/// See the remarks on <see cref="StructuralEqualityComparer"/> for important notes about correctness of this implementation.
		/// </para>
		/// </remarks>
#if NET
		[EditorBrowsable(EditorBrowsableState.Never)]
		[Obsolete("Use the StructuralEqualityComparer.GetHashCollisionResistant<T>() method instead. Check that T actually has a [GenerateShape] attribute or otherwise implements IShapeable<T> to avoid a runtime failure.", error: true)]
#endif
		public static IEqualityComparer<T> GetHashCollisionResistant<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicMethods)] T>()
		{
			GeneratedObjectConverterFacts.PreserveObjectFactory<T>();
			return (IEqualityComparer<T>)StructuralEqualityComparer.HashCollisionResistantEqualityComparerCache.GetOrAdd(TypeShapeResolver.ResolveDynamicOrThrow<T>())!;
		}

		/// <summary>
		/// Gets a deep by-value equality comparer for the type <typeparamref name="T"/>, without hash collision resistance.
		/// </summary>
		/// <typeparam name="T">The type to be compared.</typeparam>
		/// <typeparam name="TProvider">The witness type that provides the shape for <typeparamref name="T"/>.</typeparam>
		/// <returns>An equality comparer.</returns>
		/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
		/// <remarks>
		/// <para>
		/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
		/// Use <see cref="StructuralEqualityComparer.GetDefault{T}(ITypeShape{T})"/> for an option that does not require source generation.
		/// </para>
		/// <para>
		/// See the remarks on <see cref="StructuralEqualityComparer"/> for important notes about correctness of this implementation.
		/// </para>
		/// </remarks>
#if NET
		[EditorBrowsable(EditorBrowsableState.Never)]
		[Obsolete("Use the StructuralEqualityComparer.GetDefault<T, TProvider>() method instead. Check that TProvider actually has a [GenerateShapeFor<T>] attribute or otherwise implements IShapeable<T> to avoid a runtime failure.", error: true)]
#endif
		[UnconditionalSuppressMessage("Trimming", "IL2091", Justification = "Witness overloads preserve factories through TProvider. Annotating T would analyze BCL types such as JsonNode, Guid, and BigInteger.")]
		public static IEqualityComparer<T> GetDefault<T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>()
		{
			GeneratedObjectConverterFacts.PreserveObjectProviderFactories<TProvider>();
			return (IEqualityComparer<T>)StructuralEqualityComparer.DefaultEqualityComparerCache.GetOrAdd(TypeShapeResolver.ResolveDynamicOrThrow<T, TProvider>())!;
		}

		/// <summary>
		/// Gets a deep by-value equality comparer for the type <typeparamref name="T"/>, with hash collision resistance.
		/// </summary>
		/// <typeparam name="T">The type to be compared.</typeparam>
		/// <typeparam name="TProvider">The witness type that provides the shape for <typeparamref name="T"/>.</typeparam>
		/// <returns>An equality comparer.</returns>
		/// <exception cref="NotSupportedException">Thrown if <typeparamref name="TProvider"/> has no <see cref="GenerateShapeForAttribute{T}"/> source generator attribute for <typeparamref name="T"/>.</exception>
		/// <remarks>
		/// <para>
		/// This overload should only be used when <typeparamref name="TProvider"/> is decorated with a <see cref="GenerateShapeForAttribute{T}"/>.
		/// Use <see cref="StructuralEqualityComparer.GetHashCollisionResistant{T}(ITypeShape{T})"/> for an option that does not require source generation.
		/// </para>
		/// <para>
		/// See the remarks on <see cref="StructuralEqualityComparer"/> for important notes about correctness of this implementation.
		/// </para>
		/// </remarks>
#if NET
		[EditorBrowsable(EditorBrowsableState.Never)]
		[Obsolete("Use the StructuralEqualityComparer.GetHashCollisionResistant<T, TProvider>() method instead. Check that TProvider actually has a [GenerateShapeFor<T>] attribute or otherwise implements IShapeable<T> to avoid a runtime failure.", error: true)]
#endif
		[UnconditionalSuppressMessage("Trimming", "IL2091", Justification = "Witness overloads preserve factories through TProvider. Annotating T would analyze BCL types such as JsonNode, Guid, and BigInteger.")]
		public static IEqualityComparer<T> GetHashCollisionResistant<T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicMethods)] TProvider>()
		{
			GeneratedObjectConverterFacts.PreserveObjectProviderFactories<TProvider>();
			return (IEqualityComparer<T>)StructuralEqualityComparer.HashCollisionResistantEqualityComparerCache.GetOrAdd(TypeShapeResolver.ResolveDynamicOrThrow<T, TProvider>())!;
		}
	}
}

#endif
