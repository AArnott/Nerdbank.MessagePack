# Features

* Serializes in the compact and fast [MessagePack format](https://msgpack.io/).
* **No attributes required** on your data types. Optional attributes allow customization and improve performance.
* **Supports the latest C# syntax** including `required` and `init` properties, `record` classes and structs, and primary constructors.
* This library is [perf-optimized](performance.md) and is **among the fastest** MessagePack serialization libraries available for .NET.
* Works *great* in your **NativeAOT**, trimmed, **SignalR** or **ASP.NET Core MVC** applications or [**Unity**](unity.md) games.
* Many [C# analyzers](../analyzers/index.md) to help you avoid common mistakes.
* [Great security](security.md) for deserializing untrusted data.
* [Polymorphic deserialization](unions.md) lets you deserialize derived types, F# unions and [C# unions](unions.md#c-union-types).
* True async and [streaming serialization and deserialization](streaming-deserialization.md) for large or over-time sequences keeps your apps responsive and memory pressure low.
* Deserialize [just the fragment you require](targeted-deserialization.md) with intuitive LINQ expressions.
* [Preserve reference equality](xref:Nerdbank.MessagePack.MessagePackSerializer.PreserveReferences) across serialization/deserialization (optional).
* [Forward compatible data retention](customizing-serialization.md#retaining-unrecognized-data) allows you to deserialize and re-serialize data without dropping properties you didn't know about.
* [Structural equality checking](structural-equality.md) and hashing *for arbitrary types* gives you deep by-value equality semantics without hand-authoring `Equals` and `GetHashCode` overrides.
* **No mutable statics** ensures your code runs properly no matter what other code might run in the same process.
* Only serialize properties with [non-default values](xref:Nerdbank.MessagePack.MessagePackSerializer.SerializeDefaultValues) (optional).
* Primitive msgpack reader and writer APIs for low-level scenarios.
* Author custom converters for advanced scenarios.

## Feature comparison

See how this library compares to other .NET MessagePack libraries.
The MessagePack-CSharp column describes v4.

In many cases, the ✅ or ❌ in the table below are hyperlinks to the relevant documentation or an issue you can vote up to request the feature.

Feature                   | Nerdbank.MessagePack | MessagePack-CSharp  | Serde.NET
--------------------------|:--------------------:|:-------------------:|:-----------:|
Optimized for high performance | [🌗](performance.md) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#performance) | ✅
Contractless data types   | [✅](getting-started.md)[^1] | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#without-attributes-contractless) | ❌ |
Attributed data types     | [✅](customizing-serialization.md) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#object-serialization) | [✅](https://serdedotnet.github.io/generator/options.html)
Polymorphic serialization | [✅](unions.md) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#union)[^3] | [✅](https://serdedotnet.github.io/data-model.html)
Duck-typed polymorphic serialization | [✅](unions.md#duck-typing) | ❌ | ❌ |
F# union type support     | [✅](fsharp.md) | ❌ | ❌ |
C# union type support     | [✅](unions.md#c-union-types) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#union) | ❌ |
Typeless serialization    | [✅](xref:Nerdbank.MessagePack.OptionalConverters.WithObjectConverter*) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#typeless) | ❌ |
`dynamic` serialization    | [✅](getting-started.md#untyped-deserialization) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#untyped-deserialization) | ❌ |
Forward compatible data retention | [✅](customizing-serialization.md#retaining-unrecognized-data) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#unknown-members) | ❌ |
Property name transformations | [✅](xref:Nerdbank.MessagePack.MessagePackSerializer.PropertyNamingPolicy) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#object-serialization) | ❌ |
Skip serializing default values | [✅](xref:Nerdbank.MessagePack.MessagePackSerializer.SerializeDefaultValues) | [❌](https://github.com/Cysharp/MessagePack-CSharp/issues/678) | 🌗 |
Required and non-nullable property deserialization guaranteed | [✅](xref:Nerdbank.MessagePack.MessagePackSerializer.DeserializeDefaultValues) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#init-and-required-members) | ✅ |
Dynamically use maps or arrays for most compact format | [✅](customizing-serialization.md#array-or-map) | [❌](https://github.com/Cysharp/MessagePack-CSharp/issues/1953) | ❌ |
Surrogate types for automatic serialization of unserializable types | [✅](surrogate-types.md) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#surrogates) | [✅](https://serdedotnet.github.io/foreign-types.html) |
Custom converters         | [✅](custom-converters.md) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#low-level-api-imessagepackformatter) | [✅](https://serdedotnet.github.io/customization.html)
Stateful converters       | [✅](custom-converters.md#stateful-converters) | ❌ | ❌ |
Deserialization callback  | [✅](xref:Nerdbank.MessagePack.IMessagePackSerializationCallbacks) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#serialization-callback) | ❌ |
MsgPack extensions        | ✅ | ✅ | ❌ |
LZ4 compression           | [❌](https://github.com/AArnott/Nerdbank.MessagePack/issues/34) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#compression) | ❌ |
Trim-safe                 | ✅ | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#native-aot) | ✅ |
NativeAOT ready           | ✅ | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#native-aot) | ✅ |
Unity                     | [✅](unity.md)[^2] | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#unity-support) | ❔ |
Async                     | [✅](xref:Nerdbank.MessagePack.MessagePackSerializer.SerializeAsync*) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#high-level-api-messagepackserializer) | ❌ |
Endless streaming serialization and deserialization | [✅](streaming-deserialization.md) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#multiple-messagepack-structures-on-a-single-stream) | ❌ |
Targeted partial deserialization | [✅](targeted-deserialization.md) | ❌ | ❌ |
Reference preservation    | [✅](xref:Nerdbank.MessagePack.MessagePackSerializer.PreserveReferences) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#circular-references) | ❌ |
Cyclical references       | [✅](xref:Nerdbank.MessagePack.MessagePackSerializer.PreserveReferences) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#circular-references) | ❌ |
JSON schema export        | [✅](xref:Nerdbank.MessagePack.MessagePackSerializer.GetJsonSchema*) | ❌ | ❌ |
Secure defaults           | [✅](security.md) | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#security) | ❌ |
Automatic hash collection deserialization in secure mode | ✅ | ✅ | ❌ |
Automatic collision-resistant hash function for arbitrary types | [✅](xref:Nerdbank.MessagePack.StructuralEqualityComparer) | ❌ | ❌ |
Rejection of data that defines multiple values for the same property | [✅](security.md#multiple-values-for-the-same-property) | ✅ | ❌ |
Free of mutable statics   | ✅ | [✅](https://github.com/Cysharp/MessagePack-CSharp?tab=readme-ov-file#high-level-api-messagepackserializer) | ✅ |
Structural `IEqualityComparer<T>` for arbitrary types | ✅ | ❌ | ❌ |

Security is a complex subject.
[Learn more about how to secure your deserializer](security.md).

[^1]: Nerdbank.MessagePack's approach is more likely to be correct by default and more flexible to fixing when it is not.
[^2]: See our [unity doc](unity.md) for instructions.
[^3]: MessagePack-CSharp is limited to derived types that can be attributed on the base type, whereas Nerdbank.MessagePack allows for dynamically identifying derived types at runtime.
