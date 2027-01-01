# NBMsgPack130: Object encoding setting requires MessagePackObjectEncoding

Generated object converters bake one map or array encoding.
Setting <xref:Nerdbank.MessagePack.MessagePackSerializer.PerfOverSchemaStability> requests array encoding.
Setting <xref:Nerdbank.MessagePack.MessagePackSerializer.IgnoreKeyAttributes> requests map encoding.

This warning is reported when either property is set to `true`, or to a value the compiler cannot prove is `false`, and the compilation has no matching <xref:Nerdbank.MessagePack.MessagePackObjectEncodingAttribute>.
A constant `false` assignment is not reported.

## Resolution

Apply `[MessagePackObjectEncoding]` with <xref:Nerdbank.MessagePack.ObjectEncoding.Array>, <xref:Nerdbank.MessagePack.ObjectEncoding.Map>, or <xref:Nerdbank.MessagePack.ObjectEncoding.Both> on the assembly, the data type, or the witness that generates the shape.
See [Generated object encodings](../docs/customizing-serialization.md#generated-object-encodings).
