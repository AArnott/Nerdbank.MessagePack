// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using PolyType;

public partial class GeneratedObjectConverterRegistryTests
{
	[Test]
	public void RegisterFactoryRejectsNull()
	{
		SkipIfReflectionUnavailable();
		Assert.Throws<ArgumentNullException>(() => GeneratedObjectConverterFacts.RegisterFactory<NullFactoryPerson>(null!));
	}

	[Test]
	public void RegisterFactoryFillsMapAndArraySlotsIndependently()
	{
		SkipIfReflectionUnavailable();
		Assert.False(TryGetPreservedFactory<UnregisteredPerson>(arrayEncoding: false, out _));
		Assert.False(TryGetPreservedFactory<UnregisteredPerson>(arrayEncoding: true, out _));
		Assert.False(HasGeneratedFactory<UnregisteredPerson>());

		FakeFactory map = new(Nerdbank.MessagePack.ObjectEncoding.Map);
		FakeFactory array = new(Nerdbank.MessagePack.ObjectEncoding.Array);
		FakeFactory replacement = new(Nerdbank.MessagePack.ObjectEncoding.Both);
		GeneratedObjectConverterFacts.RegisterFactory<RegisteredPerson>(map);
		GeneratedObjectConverterFacts.RegisterFactory<RegisteredPerson>(array);
		GeneratedObjectConverterFacts.RegisterFactory<RegisteredPerson>(replacement);

		Assert.True(TryGetPreservedFactory<RegisteredPerson>(arrayEncoding: false, out IGeneratedObjectConverterFactory? mapFactory));
		Assert.True(TryGetPreservedFactory<RegisteredPerson>(arrayEncoding: true, out IGeneratedObjectConverterFactory? arrayFactory));
		Assert.Same(map, mapFactory);
		Assert.Same(array, arrayFactory);
		Assert.True(HasGeneratedFactory<RegisteredPerson>());
	}

	[Test]
	public void PreserveFactoryDiscoversGeneratedNestedFactory()
	{
		SkipIfReflectionUnavailable();
		InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveFactory", typeof(GeneratedObjectConverterCoverageTests.CamelCasePerson));
		InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveFactory", typeof(GeneratedObjectConverterCoverageTests.CamelCasePerson));
		InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveFactory", typeof(string));

		Assert.True(HasGeneratedFactory<GeneratedObjectConverterCoverageTests.CamelCasePerson>());
		Assert.True(
			TryGetPreservedFactory<GeneratedObjectConverterCoverageTests.CamelCasePerson>(arrayEncoding: false, out _) ||
			TryGetPreservedFactory<GeneratedObjectConverterCoverageTests.CamelCasePerson>(arrayEncoding: true, out _));
		Assert.False(HasGeneratedFactory<string>());
		Assert.NotNull(InvokeStatic(typeof(GeneratedObjectConverterFacts), "TryCreateNestedFactory", [typeof(Type)], typeof(GeneratedObjectConverterCoverageTests.CamelCasePerson)));
		Assert.Null(InvokeStatic(typeof(GeneratedObjectConverterFacts), "TryCreateNestedFactory", [typeof(Type)], typeof(string)));
	}

	[Test]
	public void PreserveFactoryDiscoversGenericAssociatedFactory()
	{
		SkipIfReflectionUnavailable();
		ITypeShape<RegistryBox<int>> shape = GetShape<RegistryBox<int>, RegistryBoxWitness>();
		InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveFactory", typeof(RegistryBox<int>));
		object? associated = InvokeStatic(typeof(GeneratedObjectConverterFacts), "TryCreateFactoryFromAssociatedShape", [typeof(ITypeShape)], shape);
		Assert.NotNull(associated);
		Assert.False((bool)InvokeStatic(typeof(GeneratedObjectConverterFacts), "ActivatePreserveFromAssociatedShape", [typeof(ITypeShape)], shape)!);
		Assert.True(HasGeneratedFactory<RegistryBox<int>>());
	}

	[Test]
	public void PreserveProviderFactoriesActivatesWitnessAndNestedWitness()
	{
		SkipIfReflectionUnavailable();
		InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveProviderFactories", typeof(GeneratedObjectConverterCoverageTests.CoverageWitness), Type.EmptyTypes);
		InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveProviderFactories", typeof(GeneratedObjectConverterCoverageTests.CoverageWitness), Type.EmptyTypes);
		InvokeStatic(typeof(GeneratedObjectConverterFacts), "PreserveProviderFactories", [typeof(ITypeShapeProvider)], new object?[] { null });
		InvokeStatic(typeof(GeneratedObjectConverterFacts), "PreserveProviderFactories", [typeof(ITypeShapeProvider)], GetShape<GeneratedObjectConverterCoverageTests.CamelCasePerson>().Provider);
		InvokeStatic(typeof(GeneratedObjectConverterFacts), "PreserveProviderFactories", [typeof(ITypeShapeProvider)], GetShape<RegistryBox<int>, RegistryBoxWitness>().Provider);
		InvokeStatic(typeof(GeneratedObjectConverterFacts), "ActivatePreserveType", [typeof(Type)], typeof(NestedWitnessHost.NestedWitness));
		InvokeStatic(typeof(GeneratedObjectConverterFacts), "ActivatePreserveType", [typeof(Type)], typeof(NestedWitnessHost.NestedWitness));
		InvokeStatic(typeof(GeneratedObjectConverterFacts), "ActivatePreserveType", [typeof(Type)], typeof(string));
		Assert.False((bool)InvokeStatic(typeof(GeneratedObjectConverterFacts), "ActivatePreserveFromAssociatedShape", [typeof(ITypeShape)], GetShape<GeneratedObjectConverterCoverageTests.CamelCasePerson>())!);
		Assert.Null(InvokeStatic(typeof(GeneratedObjectConverterFacts), "TryCreateFactoryFromAssociatedShape", [typeof(ITypeShape)], GetShape<GeneratedObjectConverterCoverageTests.CamelCasePerson>()));
	}

	[Test]
	public void PreserveFactoriesForConstructionWalksShapeProvider()
	{
		SkipIfReflectionUnavailable();
		InvokeStatic(typeof(GeneratedObjectConverterFacts), "PreserveFactoriesForConstruction", [typeof(ITypeShape)], GetShape<GeneratedObjectConverterCoverageTests.ArrayRootPerson>());
		InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveFactory", typeof(GeneratedObjectConverterCoverageTests.ArrayRootPerson));
		Assert.True(HasGeneratedFactory<GeneratedObjectConverterCoverageTests.ArrayRootPerson>());
	}

	[Test]
	public void ConcurrentPreserveFactoryWaitsForInitialization()
	{
		SkipIfReflectionUnavailable();
		Task[] tasks = new Task[8];
		for (int i = 0; i < tasks.Length; i++)
		{
			tasks[i] = Task.Run(() => InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveFactory", typeof(GeneratedObjectConverterCoverageTests.GetterOnlyCollectionPerson)));
		}

		Task.WaitAll(tasks);
		Assert.True(HasGeneratedFactory<GeneratedObjectConverterCoverageTests.GetterOnlyCollectionPerson>());

		Task[] providerTasks = new Task[8];
		for (int i = 0; i < providerTasks.Length; i++)
		{
			providerTasks[i] = Task.Run(() => InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveProviderFactories", typeof(RegistryBoxWitness), Type.EmptyTypes));
		}

		Task.WaitAll(providerTasks);
	}

	[Test]
	public void NestedFactoryLookupUsesAttributedFactoryTypes()
	{
		SkipIfReflectionUnavailable();
		object? factory = InvokeStatic(typeof(GeneratedObjectConverterFacts), "TryCreateNestedFactory", [typeof(Type)], typeof(AttributeFactoryPerson));
		Assert.NotNull(factory);
		Assert.Null(InvokeStatic(typeof(GeneratedObjectConverterFacts), "TryCreateNestedFactory", [typeof(Type)], typeof(IgnoredAttributeFactoryPerson)));
		InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveFactory", typeof(AttributeFactoryPerson));
		Assert.True(HasGeneratedFactory<AttributeFactoryPerson>());
	}

	[Test]
	public void RecursivePreserveReturnsWhileInitializationIsInProgress()
	{
		SkipIfReflectionUnavailable();
		InvokeStatic(typeof(GeneratedObjectConverterFacts), "ActivatePreserveType", [typeof(Type)], typeof(RecursiveFactoryPerson));
		InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveProviderFactories", typeof(RecursiveProviderPerson), Type.EmptyTypes);
	}

	[Test]
	public void ConcurrentMutuallyRecursivePreservationDoesNotDeadlock()
	{
		SkipIfReflectionUnavailable();
		Task factoryA = Task.Run(() => InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveFactory", typeof(MutualFactoryA)));
		Task factoryB = Task.Run(() => InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveFactory", typeof(MutualFactoryB)));
		Assert.True(Task.WaitAll([factoryA, factoryB], TimeSpan.FromSeconds(10)));

		Task providerA = Task.Run(() => InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveProviderFactories", typeof(MutualProviderA), Type.EmptyTypes));
		Task providerB = Task.Run(() => InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveProviderFactories", typeof(MutualProviderB), Type.EmptyTypes));
		Assert.True(Task.WaitAll([providerA, providerB], TimeSpan.FromSeconds(10)));
	}

	[Test]
#if NET
	[UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Test detects and skips when dynamic code isn't supported.")]
#endif
	public void AssociatedShapeLookupsCoverGenericFactoryAndPreserveBranches()
	{
		SkipIfReflectionUnavailable();
		ITypeShape plain = PolyType.ReflectionProvider.ReflectionTypeShapeProvider.Default.GetTypeShape<PlainGeneric<int>>();
		Assert.Null(InvokeStatic(typeof(GeneratedObjectConverterFacts), "TryCreateFactoryFromAssociatedShape", [typeof(ITypeShape)], plain));
		Assert.False((bool)InvokeStatic(typeof(GeneratedObjectConverterFacts), "ActivatePreserveFromAssociatedShape", [typeof(ITypeShape)], plain)!);

		ITypeShape factoryOnly = PolyType.ReflectionProvider.ReflectionTypeShapeProvider.Default.GetTypeShape<AssociatedFactoryBox<int>>();
		InvokeStatic(typeof(GeneratedObjectConverterFacts), "TryCreateFactoryFromAssociatedShape", [typeof(ITypeShape)], factoryOnly);

		ITypeShape preserveOnly = PolyType.ReflectionProvider.ReflectionTypeShapeProvider.Default.GetTypeShape<AssociatedPreserveBox<int>>();
		InvokeStatic(typeof(GeneratedObjectConverterFacts), "ActivatePreserveFromAssociatedShape", [typeof(ITypeShape)], preserveOnly);
	}

	private static void SkipIfReflectionUnavailable()
	{
#if NET
		if (!System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeCompiled)
		{
			Skip.Test("Registry reflection tests require runtime code generation.");
		}
#endif
	}

	[UnconditionalSuppressMessage("Trimming", "IL2060", Justification = "Test skips when dynamic code is unavailable.")]
	[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Test skips when dynamic code is unavailable.")]
	[UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Test skips when dynamic code is unavailable.")]
	private static bool TryGetPreservedFactory<T>(bool arrayEncoding, out IGeneratedObjectConverterFactory? factory)
	{
		object?[] args = [arrayEncoding, null];
		bool found = (bool)typeof(GeneratedObjectConverterFacts)
			.GetMethod("TryGetPreservedFactory", BindingFlags.NonPublic | BindingFlags.Static)!
			.MakeGenericMethod(typeof(T))
			.Invoke(null, args)!;
		factory = (IGeneratedObjectConverterFactory?)args[1];
		return found;
	}

	private static bool HasGeneratedFactory<T>()
		=> (bool)InvokeGeneric(typeof(GeneratedObjectConverterFacts), "HasGeneratedFactory", typeof(T))!;

	[UnconditionalSuppressMessage("Trimming", "IL2060", Justification = "Test skips when dynamic code is unavailable.")]
	[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Test skips when dynamic code is unavailable.")]
	[UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Test skips when dynamic code is unavailable.")]
	private static object? InvokeGeneric(Type declaringType, string methodName, Type typeArgument, params object?[] args)
		=> InvokeGeneric(declaringType, methodName, typeArgument, Type.EmptyTypes, args);

	[UnconditionalSuppressMessage("Trimming", "IL2060", Justification = "Test skips when dynamic code is unavailable.")]
	[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Test skips when dynamic code is unavailable.")]
	[UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Test skips when dynamic code is unavailable.")]
	private static object? InvokeGeneric(Type declaringType, string methodName, Type typeArgument, Type[] parameterTypes, params object?[] args)
		=> declaringType.GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, binder: null, parameterTypes, modifiers: null)!
			.MakeGenericMethod(typeArgument)
			.Invoke(null, args.Length == 0 ? null : args);

	[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Test skips when dynamic code is unavailable.")]
	private static object? InvokeStatic(Type declaringType, string methodName, Type[] parameterTypes, params object?[] args)
		=> declaringType.GetMethod(methodName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, binder: null, parameterTypes, modifiers: null)!
			.Invoke(null, args);

	private static ITypeShape<T> GetShape<T>()
#if NET
		where T : IShapeable<T>
		=> T.GetTypeShape();
#else
		=> TypeShapeResolver.ResolveDynamicOrThrow<T>();
#endif

	private static ITypeShape<T> GetShape<T, TProvider>()
#if NET
		where TProvider : IShapeable<T>
		=> TProvider.GetTypeShape();
#else
		=> TypeShapeResolver.ResolveDynamicOrThrow<T, TProvider>();
#endif

	private sealed class FakeFactory(Nerdbank.MessagePack.ObjectEncoding encodings) : IGeneratedObjectConverterFactory
	{
		public Nerdbank.MessagePack.ObjectEncoding Encodings => encodings;

		public object? Create(object visitor, object objectShape) => null;
	}

	private sealed class NullFactoryPerson;

	private sealed class RegisteredPerson;

	private sealed class UnregisteredPerson;

	[GeneratedMessagePackFactory(typeof(__MessagePackFactory))]
	[GeneratedMessagePackFactory(typeof(UnrelatedFactory))]
	[GeneratedMessagePackFactory(typeof(GenericFactory<>))]
	private sealed class AttributeFactoryPerson
	{
#pragma warning disable SA1300 // The runtime registry looks up this generated nested type name.
		private sealed class __MessagePackFactory : IGeneratedObjectConverterFactory
#pragma warning restore SA1300
		{
			public Nerdbank.MessagePack.ObjectEncoding Encodings => Nerdbank.MessagePack.ObjectEncoding.Both;

			public object? Create(object visitor, object objectShape) => null;
		}

		private sealed class UnrelatedFactory;

		private sealed class GenericFactory<T>;
	}

	[GeneratedMessagePackFactory(typeof(IgnoredAttributeFactoryPerson.UnrelatedFactory))]
	private sealed class IgnoredAttributeFactoryPerson
	{
		private sealed class UnrelatedFactory;
	}

	private sealed class RecursiveFactoryPerson
	{
#pragma warning disable SA1300 // The runtime registry looks up this generated method name.
		private static void __MessagePackCreatePreserve()
			=> InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveFactory", typeof(RecursiveFactoryPerson));
#pragma warning restore SA1300
	}

	private sealed class RecursiveProviderPerson
	{
#pragma warning disable SA1300 // The runtime registry looks up this generated method name.
		private static void __MessagePackCreatePreserve()
			=> InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveProviderFactories", typeof(RecursiveProviderPerson), Type.EmptyTypes);
#pragma warning restore SA1300
	}

	private sealed class MutualFactoryA
	{
#pragma warning disable SA1300 // The runtime registry looks up this generated method name.
		private static void __MessagePackCreatePreserve()
		{
			Thread.Sleep(50);
			InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveFactory", typeof(MutualFactoryB));
		}
#pragma warning restore SA1300
	}

	private sealed class MutualFactoryB
	{
#pragma warning disable SA1300 // The runtime registry looks up this generated method name.
		private static void __MessagePackCreatePreserve()
		{
			Thread.Sleep(50);
			InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveFactory", typeof(MutualFactoryA));
		}
#pragma warning restore SA1300
	}

	private sealed class MutualProviderA
	{
#pragma warning disable SA1300 // The runtime registry looks up this generated method name.
		private static void __MessagePackCreatePreserve()
		{
			Thread.Sleep(50);
			InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveProviderFactories", typeof(MutualProviderB), Type.EmptyTypes);
		}
#pragma warning restore SA1300
	}

	private sealed class MutualProviderB
	{
#pragma warning disable SA1300 // The runtime registry looks up this generated method name.
		private static void __MessagePackCreatePreserve()
		{
			Thread.Sleep(50);
			InvokeGeneric(typeof(GeneratedObjectConverterFacts), "PreserveProviderFactories", typeof(MutualProviderA), Type.EmptyTypes);
		}
#pragma warning restore SA1300
	}
}
