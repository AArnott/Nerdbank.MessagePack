// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable DuckTyping // Experimental API
#pragma warning disable SA1402 // File may only contain a single type
#pragma warning disable SA1649 // File name should match first type name

using Nerdbank.MessagePack.Converters;

namespace Nerdbank.MessagePack;

/// <summary>
/// Builds converters for <see cref="DerivedTypeDuckTyping"/> unions.
/// </summary>
internal interface IDuckTypingUnionFactory
{
	/// <summary>
	/// Returns whether <paramref name="converter"/> already applies a duck-typing union.
	/// </summary>
	/// <param name="converter">The converter to inspect.</param>
	/// <returns><see langword="true"/> when <paramref name="converter"/> is a duck-typing union converter.</returns>
	bool IsConverter(MessagePackConverter converter);

	/// <summary>
	/// Creates the duck-typing converter for <typeparamref name="TBase"/>.
	/// </summary>
	/// <typeparam name="TBase">The union base type.</typeparam>
	/// <param name="visitor">The visitor that builds case converters.</param>
	/// <param name="duckTyping">The duck-typing union.</param>
	/// <param name="baseTypeConverter">The converter for the base type.</param>
	/// <returns>The union converter, or a failure.</returns>
	ConverterResult Create<TBase>(StandardVisitor visitor, DerivedTypeDuckTyping duckTyping, MessagePackConverter<TBase> baseTypeConverter);
}

/// <summary>
/// Roots duck-typing converter construction only after an application constructs <see cref="DerivedTypeDuckTyping"/>.
/// </summary>
/// <remarks>
/// <see cref="StandardVisitor"/> calls this type instead of <see cref="ShapeBasedUnionConverter{TUnion}"/> directly.
/// Applications that never construct a duck-typing union can trim the converter and its classifier.
/// </remarks>
internal static class DuckTypingUnionActivation
{
	private static IDuckTypingUnionFactory? factory;

	/// <summary>
	/// Gets the factory registered by <see cref="DerivedTypeDuckTyping"/>, or <see langword="null"/> when no duck-typing union has been constructed.
	/// </summary>
	internal static IDuckTypingUnionFactory? Factory => Volatile.Read(ref factory);

	/// <summary>
	/// Registers the duck-typing converter factory.
	/// </summary>
	/// <remarks>
	/// Called from the <see cref="DerivedTypeDuckTyping"/> constructor so NativeAOT keeps the factory only when that constructor is used.
	/// </remarks>
	internal static void Register()
		=> Interlocked.CompareExchange(ref factory, StandardVisitor.DuckTypingUnionFactory.Instance, null);

	/// <summary>
	/// Builds the converter for a duck-typing union.
	/// </summary>
	/// <typeparam name="TBase">The union base type.</typeparam>
	/// <param name="visitor">The visitor that builds case converters.</param>
	/// <param name="duckTyping">The duck-typing union.</param>
	/// <param name="baseTypeConverter">The converter for the base type.</param>
	/// <returns>The union converter, or a failure.</returns>
	internal static ConverterResult Create<TBase>(StandardVisitor visitor, DerivedTypeDuckTyping duckTyping, MessagePackConverter<TBase> baseTypeConverter)
	{
		IDuckTypingUnionFactory? registered = Factory;
		if (registered is null)
		{
			return ConverterResult.Err(new NotSupportedException($"Duck typing for '{typeof(TBase).FullName}' is unavailable because no {nameof(DerivedTypeDuckTyping)} instance was constructed."));
		}

		return registered.Create(visitor, duckTyping, baseTypeConverter);
	}
}

/// <content>
/// Duck-typing converter factory. Nested so it can call the private converter builder.
/// </content>
internal partial class StandardVisitor
{
	/// <summary>
	/// The duck-typing converter factory.
	/// </summary>
	/// <remarks>
	/// This type is referenced only from <see cref="DerivedTypeDuckTyping"/> so NativeAOT can trim it from applications that never construct that mapping.
	/// </remarks>
	internal sealed class DuckTypingUnionFactory : IDuckTypingUnionFactory
	{
		/// <summary>
		/// Gets the singleton factory.
		/// </summary>
		internal static DuckTypingUnionFactory Instance { get; } = new();

		/// <inheritdoc/>
		public bool IsConverter(MessagePackConverter converter)
		{
			for (Type? type = converter.GetType(); type is not null; type = type.BaseType)
			{
				if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ShapeBasedUnionConverter<>))
				{
					return true;
				}
			}

			return false;
		}

		/// <inheritdoc/>
		public ConverterResult Create<TBase>(StandardVisitor visitor, DerivedTypeDuckTyping duckTyping, MessagePackConverter<TBase> baseTypeConverter)
			=> visitor.CreateDuckTypingUnionConverter(duckTyping, baseTypeConverter);
	}
}
