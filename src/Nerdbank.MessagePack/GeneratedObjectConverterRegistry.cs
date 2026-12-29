// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#pragma warning disable SA1402 // File may only contain a single type
#pragma warning disable SA1649 // File name should match first type name

using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft;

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
	/// Gets the map and/or array encodings this factory can build.
	/// </summary>
	ObjectEncoding Encodings { get; }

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

	/// <summary>
	/// Returns whether the current serializer settings select array encoding for <typeparamref name="T"/>.
	/// </summary>
	/// <typeparam name="T">The object type.</typeparam>
	/// <param name="objectShape">The object shape.</param>
	/// <returns><see langword="true"/> when the converter should use array encoding.</returns>
	bool UseArrayEncoding<T>(IObjectTypeShape<T> objectShape);
}

/// <summary>
/// A source-generated catalog of object converter factories for one assembly.
/// </summary>
/// <remarks>
/// <para>
/// A dedicated generated catalog type implements this interface so the serializer can
/// discover per-type factories at serialization time.
/// </para>
/// <para>
/// The catalog is queried only after serialization begins, which keeps
/// <c>Nerdbank.MessagePack</c> unloaded while application code merely touches shaped types
/// or retrieves their PolyType shapes.
/// </para>
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public interface IGeneratedObjectConverterCatalog
{
	/// <summary>
	/// Looks up a generated converter factory for <paramref name="dataType"/> and the requested encoding.
	/// </summary>
	/// <param name="dataType">The user-defined type.</param>
	/// <param name="arrayEncoding"><see langword="true"/> to look up the array factory; otherwise the map factory.</param>
	/// <param name="factory">Receives the factory when one is generated for the requested encoding.</param>
	/// <returns><see langword="true"/> when a factory is available for the requested encoding.</returns>
	/// <remarks>
	/// This runtime <see cref="Type"/> lookup is intended for reflection fallbacks.
	/// NativeAOT callers must use <see cref="TryGetFactory{T}"/> so unused shaped types stay trimmable.
	/// </remarks>
	bool TryGetFactory(Type dataType, bool arrayEncoding, [NotNullWhen(true)] out IGeneratedObjectConverterFactory? factory);

	/// <summary>
	/// Looks up a generated converter factory for <typeparamref name="T"/> and the requested encoding.
	/// </summary>
	/// <typeparam name="T">The user-defined type.</typeparam>
	/// <param name="arrayEncoding"><see langword="true"/> to look up the array factory; otherwise the map factory.</param>
	/// <param name="factory">Receives the factory when one is generated for the requested encoding.</param>
	/// <returns><see langword="true"/> when a factory is available for the requested encoding.</returns>
	/// <remarks>
	/// The generic type argument lets the NativeAOT compiler discard factory branches for types
	/// that the application never serializes.
	/// </remarks>
	bool TryGetFactory<T>(bool arrayEncoding, [NotNullWhen(true)] out IGeneratedObjectConverterFactory? factory);
}

/// <summary>
/// Constants shared by the serializer and generated converter factories.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class GeneratedObjectConverterFacts
{
	/// <summary>
	/// The nested type name used for a source-generated converter factory on a partial data type.
	/// </summary>
	public const string NestedFactoryTypeName = "__MessagePackFactory";

	/// <summary>
	/// The nested type name used for a source-generated factory preserver on a partial witness or collection type.
	/// </summary>
	public const string NestedPreserveTypeName = "__MessagePackPreserve";

	/// <summary>
	/// The static method name that constructs a generated nested converter factory.
	/// </summary>
	/// <remarks>
	/// Generic factories are activated through a PolyType associated type shape.
	/// This method remains for non-generic types and for JIT fallback.
	/// </remarks>
	public const string NestedFactoryMethodName = "__MessagePackCreateFactory";

	/// <summary>
	/// The static method name that activates a generated nested factory preserver.
	/// </summary>
	public const string NestedPreserveMethodName = "__MessagePackCreatePreserve";

	/// <summary>
	/// Map and array factories discovered or registered for runtime <see cref="Type"/> lookup.
	/// </summary>
	private static readonly ConditionalWeakTable<Type, GeneratedFactorySlots> FactoriesByType = new();

	/// <summary>
	/// Ensures the generated converter factory for <typeparamref name="T"/> is available to the serializer.
	/// </summary>
	/// <typeparam name="T">The data type whose nested factory should be preserved.</typeparam>
	/// <remarks>
	/// Converter construction calls this so JIT can discover a nested factory.
	/// NativeAOT activates generic factories through the type's associated shape, and non-generic
	/// factories through <see cref="GeneratedMessagePackFactoryAttribute"/>.
	/// </remarks>
	public static void PreserveFactory<T>()
		=> GeneratedObjectConverterCache<T>.EnsureInitialized();

	/// <summary>
	/// Registers a generated converter factory for a type that cannot host a nested factory.
	/// </summary>
	/// <typeparam name="T">The data type.</typeparam>
	/// <param name="factory">The generated factory for <typeparamref name="T"/>.</param>
	/// <remarks>
	/// Tuples, BCL types, and types from other assemblies cannot receive a nested factory.
	/// Generated witness and parent-type preserves call this so NativeAOT keeps only the
	/// external factories reachable from types the application actually serializes.
	/// The factory fills the map slot, the array slot, or both, according to <see cref="IGeneratedObjectConverterFactory.Encodings"/>.
	/// A later registration for the other encoding fills the empty slot and leaves the first slot unchanged.
	/// </remarks>
	public static void RegisterFactory<T>(IGeneratedObjectConverterFactory factory)
	{
		Requires.NotNull(factory);
		GeneratedObjectConverterCache<T>.Register(factory);
	}

	/// <summary>
	/// Ensures generated converter factories required by <typeparamref name="TProvider"/> are available to the serializer.
	/// </summary>
	/// <typeparam name="TProvider">The witness type that supplies the serialized shape.</typeparam>
	/// <remarks>
	/// Collection roots such as arrays cannot host a nested factory. The witness type carries a nested
	/// preserver that keeps the element factories NativeAOT would otherwise trim.
	/// NativeAOT callers must use <see cref="PreserveObjectProviderFactories{TProvider}"/> so that nested preserver is kept.
	/// </remarks>
	public static void PreserveProviderFactories<TProvider>()
		=> GeneratedProviderPreserveCache<TProvider>.EnsureInitialized();

	/// <summary>
	/// Gets a previously registered or nested converter factory for <paramref name="dataType"/> and the requested encoding.
	/// </summary>
	/// <param name="dataType">The data type.</param>
	/// <param name="arrayEncoding"><see langword="true"/> to look up the array factory; otherwise the map factory.</param>
	/// <param name="factory">Receives the factory when one is available for the requested encoding.</param>
	/// <returns><see langword="true"/> when a factory is available for the requested encoding.</returns>
	/// <remarks>
	/// This lookup avoids statically referencing every generated factory, which keeps NativeAOT
	/// from rooting unused map and array converters.
	/// </remarks>
	public static bool TryGetRegisteredFactory(Type dataType, bool arrayEncoding, [NotNullWhen(true)] out IGeneratedObjectConverterFactory? factory)
	{
		Requires.NotNull(dataType);
		if (FactoriesByType.TryGetValue(dataType, out GeneratedFactorySlots? slots) && slots.TryGet(arrayEncoding, out factory))
		{
			return true;
		}

		IGeneratedObjectConverterFactory? nested = TryCreateNestedFactory(dataType);
		if (nested is not null)
		{
			RememberFactory(dataType, nested);
			if (FactoriesByType.TryGetValue(dataType, out slots) && slots.TryGet(arrayEncoding, out factory))
			{
				return true;
			}
		}

		factory = null;
		return false;
	}

	/// <summary>
	/// Gets the preserved converter factory for <typeparamref name="T"/> and the requested encoding, if one exists.
	/// </summary>
	/// <typeparam name="T">The data type.</typeparam>
	/// <param name="arrayEncoding"><see langword="true"/> to look up the array factory; otherwise the map factory.</param>
	/// <param name="factory">Receives the factory when one is available for the requested encoding.</param>
	/// <returns><see langword="true"/> when a factory is available for the requested encoding.</returns>
	[UnconditionalSuppressMessage("Trimming", "IL2091", Justification = "NativeAOT preserves nested factories through DAM-annotated serializer entry points. Converter construction populates this cache before VisitObject looks it up.")]
	public static bool TryGetPreservedFactory<T>(bool arrayEncoding, [NotNullWhen(true)] out IGeneratedObjectConverterFactory? factory)
		=> GeneratedObjectConverterCache<T>.TryGet(arrayEncoding, out factory);

	/// <summary>
	/// Returns whether any v2-generated map or array factory has been preserved or registered for <typeparamref name="T"/>.
	/// </summary>
	/// <typeparam name="T">The data type.</typeparam>
	/// <returns><see langword="true"/> when at least one generated factory slot is filled.</returns>
	[UnconditionalSuppressMessage("Trimming", "IL2091", Justification = "NativeAOT preserves nested factories through DAM-annotated serializer entry points. Converter construction populates this cache before VisitObject looks it up.")]
	public static bool HasGeneratedFactory<T>()
		=> GeneratedObjectConverterCache<T>.HasAny;

	/// <summary>
	/// Ensures the generated converter factory for an object type is available to the serializer.
	/// </summary>
	/// <typeparam name="T">The object type whose nested factory should be preserved.</typeparam>
	/// <remarks>
	/// IShapeable serializer entry points and generated factories call this so NativeAOT preserves
	/// nested factories for user-defined object types without inspecting unrelated BCL types.
	/// </remarks>
	public static void PreserveObjectFactory<T>()
	{
		if (DynamicCodeSupport.IsSupported)
		{
			return;
		}

		GeneratedObjectConverterCache<T>.EnsureInitialized();
	}

	/// <summary>
	/// Ensures generated converter factories required by an object witness type are available to the serializer.
	/// </summary>
	/// <typeparam name="TProvider">The witness type whose nested factory preserver should be preserved.</typeparam>
	public static void PreserveObjectProviderFactories<TProvider>()
	{
		if (DynamicCodeSupport.IsSupported)
		{
			return;
		}

		GeneratedProviderPreserveCache<TProvider>.EnsureInitialized();
	}

	/// <summary>
	/// Ensures generated converter factories required by <paramref name="provider"/> are available when the provider type was preserved.
	/// </summary>
	/// <param name="provider">The shape provider supplied for the current serialization.</param>
	/// <remarks>
	/// PolyType exposes shapes through a top-level <c>TypeShapeProvider_*</c> type. This library emits a
	/// factory preserver on that provider for types that cannot host a nested factory, and also walks
	/// declaring types so a nested witness preserver is found when one exists. NativeAOT keeps the
	/// provider preserver through a generated <c>DynamicDependency</c> when application code uses the provider.
	/// </remarks>
	[UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "NativeAOT preserves witness nested types through PreserveProviderFactories<TProvider>(). This runtime Type lookup is the JIT fallback.")]
	[UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Walking declaring types finds the witness that hosts the nested factory preserver.")]
	internal static void PreserveProviderFactories(ITypeShapeProvider? provider)
	{
		if (provider is null)
		{
			return;
		}

		for (Type? type = provider.GetType(); type is not null; type = type.DeclaringType)
		{
			ActivatePreserveType(type);
		}
	}

	/// <summary>
	/// Preserves generated factories required to construct a converter for <paramref name="shape"/>.
	/// </summary>
	/// <param name="shape">The shape whose converter is about to be built.</param>
	/// <remarks>
	/// This runs only on converter cache misses so steady-state serialization does no factory discovery.
	/// </remarks>
	[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "NativeAOT preserves nested factories through associated type shapes and GeneratedMessagePackFactoryAttribute. Construction-time lookup reflects over those preserved members.")]
	[UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "The open nested factory and preserve types are kept by PolyType associated type shapes.")]
	internal static void PreserveFactoriesForConstruction(ITypeShape shape)
	{
		Requires.NotNull(shape);
		PreserveProviderFactories(shape.Provider);
		ActivatePreserveType(shape.Type);
		ActivatePreserveFromAssociatedShape(shape);
		if (TryCreateFactoryFromAssociatedShape(shape) is IGeneratedObjectConverterFactory associated)
		{
			RememberFactory(shape.Type, associated);
		}
		else if (TryCreateNestedFactory(shape.Type) is IGeneratedObjectConverterFactory nested)
		{
			RememberFactory(shape.Type, nested);
		}
	}

	/// <summary>
	/// Activates a generic nested factory preserver through the shape's associated type.
	/// </summary>
	/// <param name="shape">The shape of the witness or data type.</param>
	/// <returns><see langword="true"/> when an associated preserve type was activated.</returns>
	/// <remarks>
	/// The associated type is the open nested preserver. PolyType closes it with the shape's type
	/// arguments and returns a constructor delegate, so activation does not construct a generic type.
	/// </remarks>
	[UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "The open nested preserve type is kept by the PolyType associated type shape.")]
	internal static bool ActivatePreserveFromAssociatedShape(ITypeShape shape)
	{
		Type type = shape.Type;
		if (!type.IsGenericType)
		{
			return false;
		}

		Type definition = type.GetGenericTypeDefinition();
		Type? nested = definition.GetNestedType(NestedPreserveTypeName, BindingFlags.Public | BindingFlags.NonPublic);
		if (nested is null)
		{
			return false;
		}

		if ((shape.GetAssociatedTypeShape(nested) as IObjectTypeShape)?.GetDefaultConstructor() is not Func<object> constructor)
		{
			return false;
		}

		constructor();
		return true;
	}

	/// <summary>
	/// Records a factory for later <see cref="Type"/> lookup.
	/// </summary>
	/// <param name="dataType">The data type.</param>
	/// <param name="factory">The generated factory.</param>
	internal static void RememberFactory(Type dataType, IGeneratedObjectConverterFactory factory)
	{
		GeneratedFactorySlots slots = FactoriesByType.GetValue(dataType, static _ => new GeneratedFactorySlots());
		slots.Add(factory);
	}

	/// <summary>
	/// Activates the nested factory preserver on <paramref name="type"/>, if one was generated.
	/// </summary>
	/// <param name="type">The witness or data type that may host a nested preserver.</param>
	[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "JIT lookup reflects over nested factory preservers that trimming does not remove. NativeAOT preserves those members through GeneratedMessagePackFactoryAttribute.")]
	internal static void ActivatePreserveType(Type type)
	{
		if (TryActivateAttributedNestedType(type))
		{
			return;
		}

		MethodInfo? createPreserve = type.GetMethod(NestedPreserveMethodName, BindingFlags.NonPublic | BindingFlags.Static);
		if (createPreserve is not null && !createPreserve.ContainsGenericParameters)
		{
			createPreserve.Invoke(null, null);
		}
	}

	/// <summary>
	/// Creates the generated nested converter factory for <paramref name="type"/>, if one exists.
	/// </summary>
	/// <param name="type">The data type that may host a generated factory.</param>
	/// <returns>The factory, or <see langword="null"/> when none was generated.</returns>
	[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "JIT lookup reflects over nested factories that trimming does not remove. NativeAOT preserves generic factories through associated type shapes and non-generic factories through GeneratedMessagePackFactoryAttribute.")]
	[UnconditionalSuppressMessage("Trimming", "IL2072", Justification = "JIT lookup reflects over nested factories that trimming does not remove. NativeAOT preserves generic factories through associated type shapes and non-generic factories through GeneratedMessagePackFactoryAttribute.")]
	internal static IGeneratedObjectConverterFactory? TryCreateNestedFactory(Type type)
	{
		MethodInfo? createFactory = type.GetMethod(NestedFactoryMethodName, BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public);
		if (createFactory is not null && !createFactory.ContainsGenericParameters)
		{
			return createFactory.Invoke(null, null) as IGeneratedObjectConverterFactory;
		}

		foreach (GeneratedMessagePackFactoryAttribute attribute in type.GetCustomAttributes<GeneratedMessagePackFactoryAttribute>())
		{
			if (attribute.FactoryType.ContainsGenericParameters || attribute.FactoryType.Name != NestedFactoryTypeName)
			{
				continue;
			}

			if (Activator.CreateInstance(attribute.FactoryType, nonPublic: true) is IGeneratedObjectConverterFactory factory)
			{
				return factory;
			}
		}

		return null;
	}

	/// <summary>
	/// Activates a generic nested factory through the shape's associated type.
	/// </summary>
	/// <param name="shape">The shape of the data type.</param>
	/// <returns>The factory, or <see langword="null"/> when no associated factory shape exists.</returns>
	/// <remarks>
	/// The associated type is the open nested factory. PolyType closes it with the shape's type
	/// arguments and returns a constructor delegate, so activation does not construct a generic type.
	/// </remarks>
	[UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "The open nested factory type is kept by the PolyType associated type shape.")]
	internal static IGeneratedObjectConverterFactory? TryCreateFactoryFromAssociatedShape(ITypeShape shape)
	{
		Type type = shape.Type;
		if (!type.IsGenericType)
		{
			return null;
		}

		Type definition = type.GetGenericTypeDefinition();
		Type? nested = definition.GetNestedType(NestedFactoryTypeName, BindingFlags.Public | BindingFlags.NonPublic);
		if (nested is null)
		{
			return null;
		}

		if ((shape.GetAssociatedTypeShape(nested) as IObjectTypeShape)?.GetDefaultConstructor() is not Func<object> constructor)
		{
			return null;
		}

		return constructor() as IGeneratedObjectConverterFactory;
	}

	/// <summary>
	/// Activates a non-generic nested factory or preserver recorded by <see cref="GeneratedMessagePackFactoryAttribute"/>.
	/// </summary>
	/// <param name="type">The type that may carry the attribute.</param>
	/// <returns><see langword="true"/> when a non-generic nested type was activated.</returns>
	private static bool TryActivateAttributedNestedType(Type type)
	{
		bool activated = false;
		foreach (GeneratedMessagePackFactoryAttribute attribute in type.GetCustomAttributes<GeneratedMessagePackFactoryAttribute>())
		{
			if (attribute.FactoryType.ContainsGenericParameters || attribute.FactoryType.Name != NestedPreserveTypeName)
			{
				continue;
			}

			Activator.CreateInstance(attribute.FactoryType, nonPublic: true);
			activated = true;
		}

		return activated;
	}
}

/// <summary>
/// Stores the generated map and array converter factories for one data type.
/// </summary>
/// <typeparam name="T">The data type.</typeparam>
internal static class GeneratedObjectConverterCache<T>
{
	/// <summary>
	/// Gets the generated map factory for <typeparamref name="T"/>, if one has been preserved.
	/// </summary>
	internal static IGeneratedObjectConverterFactory? MapFactory { get; private set; }

	/// <summary>
	/// Gets the generated array factory for <typeparamref name="T"/>, if one has been preserved.
	/// </summary>
	internal static IGeneratedObjectConverterFactory? ArrayFactory { get; private set; }

	/// <summary>
	/// Gets a value indicating whether either generated factory slot is filled.
	/// </summary>
	internal static bool HasAny => MapFactory is not null || ArrayFactory is not null;

	/// <summary>
	/// Gets or sets a value indicating whether the nested factory preserver for <typeparamref name="T"/> has already run.
	/// </summary>
	private static bool PreserveInitialized { get; set; }

	/// <summary>
	/// Gets or sets a value indicating whether the nested factory for <typeparamref name="T"/> has already been consulted.
	/// </summary>
	private static bool NestedFactoryInitialized { get; set; }

	/// <summary>
	/// Discovers and caches the nested factory for <typeparamref name="T"/> when one exists.
	/// </summary>
	internal static void EnsureInitialized()
	{
		if (!PreserveInitialized)
		{
			PreserveInitialized = true;
			GeneratedObjectConverterFacts.ActivatePreserveType(typeof(T));
		}

		if (NestedFactoryInitialized)
		{
			return;
		}

		NestedFactoryInitialized = true;
		IGeneratedObjectConverterFactory? nested = GeneratedObjectConverterFacts.TryCreateNestedFactory(typeof(T));
		if (nested is not null)
		{
			Register(nested);
		}
	}

	/// <summary>
	/// Records a generated factory in the map slot, the array slot, or both.
	/// </summary>
	/// <param name="factory">The generated factory.</param>
	internal static void Register(IGeneratedObjectConverterFactory factory)
	{
		if ((factory.Encodings & ObjectEncoding.Map) != 0)
		{
			MapFactory ??= factory;
		}

		if ((factory.Encodings & ObjectEncoding.Array) != 0)
		{
			ArrayFactory ??= factory;
		}

		GeneratedObjectConverterFacts.RememberFactory(typeof(T), factory);
	}

	/// <summary>
	/// Gets the preserved factory for the requested encoding.
	/// </summary>
	/// <param name="arrayEncoding"><see langword="true"/> to return the array factory.</param>
	/// <param name="factory">Receives the factory when the requested slot is filled.</param>
	/// <returns><see langword="true"/> when the requested slot is filled.</returns>
	internal static bool TryGet(bool arrayEncoding, [NotNullWhen(true)] out IGeneratedObjectConverterFactory? factory)
	{
		factory = arrayEncoding ? ArrayFactory : MapFactory;
		return factory is not null;
	}
}

/// <summary>
/// Tracks whether the nested factory preserver for one witness type has run.
/// </summary>
/// <typeparam name="TProvider">The witness type.</typeparam>
internal static class GeneratedProviderPreserveCache<TProvider>
{
	/// <summary>
	/// Gets or sets a value indicating whether preservation has already run for <typeparamref name="TProvider"/>.
	/// </summary>
	private static bool Initialized { get; set; }

	/// <summary>
	/// Activates the nested factory preserver for <typeparamref name="TProvider"/> once.
	/// </summary>
	internal static void EnsureInitialized()
	{
		if (Initialized)
		{
			return;
		}

		Initialized = true;
		GeneratedObjectConverterFacts.ActivatePreserveType(typeof(TProvider));
	}
}

/// <summary>
/// Map and array factory slots for one runtime <see cref="Type"/>.
/// </summary>
internal sealed class GeneratedFactorySlots
{
	/// <summary>
	/// Gets or sets the map factory.
	/// </summary>
	internal IGeneratedObjectConverterFactory? MapFactory { get; set; }

	/// <summary>
	/// Gets or sets the array factory.
	/// </summary>
	internal IGeneratedObjectConverterFactory? ArrayFactory { get; set; }

	/// <summary>
	/// Fills any empty slot that <paramref name="factory"/> can serve.
	/// </summary>
	/// <param name="factory">The generated factory.</param>
	internal void Add(IGeneratedObjectConverterFactory factory)
	{
		if ((factory.Encodings & ObjectEncoding.Map) != 0)
		{
			this.MapFactory ??= factory;
		}

		if ((factory.Encodings & ObjectEncoding.Array) != 0)
		{
			this.ArrayFactory ??= factory;
		}
	}

	/// <summary>
	/// Gets the factory for the requested encoding.
	/// </summary>
	/// <param name="arrayEncoding"><see langword="true"/> to return the array factory.</param>
	/// <param name="factory">Receives the factory when the requested slot is filled.</param>
	/// <returns><see langword="true"/> when the requested slot is filled.</returns>
	internal bool TryGet(bool arrayEncoding, [NotNullWhen(true)] out IGeneratedObjectConverterFactory? factory)
	{
		factory = arrayEncoding ? this.ArrayFactory : this.MapFactory;
		return factory is not null;
	}
}
