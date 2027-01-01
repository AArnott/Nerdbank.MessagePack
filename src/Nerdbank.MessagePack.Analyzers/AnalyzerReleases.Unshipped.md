; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
NBMsgPack001 | Usage | Error | Apply `[Key]` consistently across members
NBMsgPack002 | Usage | Warning | Avoid `[Key]` on non-serialized members
NBMsgPack003 | Usage | Error | `[Key]` index must be unique
NBMsgPack020 | Usage | Error | `[MessagePackConverter]` type must be compatible converter
NBMsgPack021 | Usage | Error | `[MessagePackConverter]` type missing default constructor
NBMsgPack030 | Usage | Warning | Converters should not call top-level `MessagePackSerializer` methods
NBMsgPack031 | Usage | Warning | Converters should read or write exactly one msgpack structure
NBMsgPack032 | Usage | Info | Converters should override GetJsonSchema
NBMsgPack033 | Usage | Error | Async converters should return the MessagePackWriter
NBMsgPack034 | Usage | Error | Async converters should not reuse MessagePackWriter after returning it
NBMsgPack035 | Usage | Error | Async converters should return readers
NBMsgPack036 | Usage | Error | Async converters should not reuse readers after returning them
NBMsgPack037 | Usage | Warning | Async converters should override PreferAsyncSerialization
NBMsgPack050 | Usage | Warning | Use ref parameters for ref structs
NBMsgPack051 | Usage | Warning | Prefer modern .NET APIs
NBMsgPack060 | Usage | Error | `UnusedDataPacket` member should have a property shape
NBMsgPack061 | Usage | Error | `UnusedDataPacket` member should not have a KeyAttribute
NBMsgPack062 | Usage | Warning | `UnusedDataPacket` properties should be private
NBMsgPack070 | Usage | Error | UseComparerAttribute type must not be an open generic
NBMsgPack071 | Usage | Error | UseComparerAttribute member name must point to a valid property
NBMsgPack072 | Usage | Error | UseComparerAttribute must specify a compatible comparer
NBMsgPack073 | Usage | Error | UseComparerAttribute type must not be abstract unless using static member
NBMsgPack100 | Migration | Info | Migrate MessagePack-CSharp formatter
NBMsgPack101 | Migration | Info | Migrate to MessagePackConverterAttribute
NBMsgPack102 | Migration | Info | Remove use of MessagePackObjectAttribute
NBMsgPack103 | Migration | Info | Use newer KeyAttribute
NBMsgPack104 | Migration | Info | Remove use of IgnoreMemberAttribute
NBMsgPack105 | Migration | Info | Implement IMessagePackSerializationCallbacks
NBMsgPack106 | Migration | Info | Use ConstructorShapeAttribute
NBMsgPack110 | Usage | Warning | Add DefaultValueAttribute when using non-default initializers
NBMsgPack120 | Usage | Error | IMessagePackSerializationCallbacks is only supported on reference types
NBMsgPack130 | Usage | Warning | Object encoding setting requires MessagePackObjectEncoding
NBMsgPack140 | Usage | Warning | Union discriminator must be a matching constant
NBMsgPack141 | Usage | Error | Union discriminator must be one get-only member
NBMsgPack142 | Usage | Error | Union discriminator value type is not supported
NBMsgPack143 | Usage | Error | Union cases must share a discriminator name and distinct values
NBMsgPack144 | Usage | Warning | Key the union discriminator at 0
