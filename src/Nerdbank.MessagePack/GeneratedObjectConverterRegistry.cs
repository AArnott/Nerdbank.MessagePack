// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402 // File may only contain a single type
#pragma warning disable SA1649 // File name should match first type name

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

namespace Nerdbank.MessagePack;

/// <summary>
/// A factory that creates the MessagePack converter for one source-generated user-defined type.
/// </summary>
/// <remarks>
/// This interface is implemented by source-generated code and is not intended for user implementations.
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public interface IGeneratedObjectConverterFactory
{
	/// <summary>
	/// Creates the converter for the generated type.
	/// </summary>
	/// <param name="visitor">The converter-building context supplied by the serializer.</param>
	/// <param name="objectShape">The object shape for the generated type.</param>
	/// <returns>The converter creation result.</returns>
	object? Create(object visitor, object objectShape);
}

/// <summary>
/// The serializer context used by generated object converter factories to construct map or array converters.
/// </summary>
/// <remarks>
/// This interface is implemented by the serializer and is not intended for user implementations.
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public interface IGeneratedObjectConverterContext
{
	/// <summary>
	/// Builds a map-encoding converter for <typeparamref name="T"/>.
	/// </summary>
	/// <typeparam name="T">The object type.</typeparam>
	/// <param name="objectShape">The object shape.</param>
	/// <returns>The converter creation result.</returns>
	object? BuildMapObjectConverter<T>(IObjectTypeShape<T> objectShape);

	/// <summary>
	/// Builds an array-encoding converter for <typeparamref name="T"/>.
	/// </summary>
	/// <typeparam name="T">The object type.</typeparam>
	/// <param name="objectShape">The object shape.</param>
	/// <returns>The converter creation result.</returns>
	object? BuildArrayObjectConverter<T>(IObjectTypeShape<T> objectShape);
}

/// <summary>
/// Stores source-generated object converter factories keyed by data type.
/// </summary>
/// <remarks>
/// Source generators call <see cref="Register"/> so NativeAOT applications
/// root only the converter required by each user-defined type.
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class GeneratedObjectConverterRegistry
{
	private static readonly Dictionary<Type, IGeneratedObjectConverterFactory> Factories = new();

	/// <summary>
	/// Registers a generated converter factory for <paramref name="dataType"/>.
	/// </summary>
	/// <param name="dataType">The user-defined type.</param>
	/// <param name="factory">The generated factory.</param>
	public static void Register(Type dataType, IGeneratedObjectConverterFactory factory)
	{
		if (dataType is null)
		{
			throw new ArgumentNullException(nameof(dataType));
		}

		if (factory is null)
		{
			throw new ArgumentNullException(nameof(factory));
		}

		lock (Factories)
		{
			Factories[dataType] = factory;
		}
	}

	/// <summary>
	/// Looks up a generated converter factory for <paramref name="dataType"/>.
	/// </summary>
	/// <param name="dataType">The user-defined type.</param>
	/// <param name="factory">Receives the factory when one is registered.</param>
	/// <returns><see langword="true"/> when a factory is registered.</returns>
	internal static bool TryGetFactory(Type dataType, [NotNullWhen(true)] out IGeneratedObjectConverterFactory? factory)
	{
		lock (Factories)
		{
			return Factories.TryGetValue(dataType, out factory);
		}
	}
}
