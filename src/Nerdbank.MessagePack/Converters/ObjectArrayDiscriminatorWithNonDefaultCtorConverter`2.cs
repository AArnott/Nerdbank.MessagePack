// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Nerdbank.MessagePack.Converters;

#pragma warning disable SA1202 // Keep the public entry point adjacent to its optimized implementation.

// Read methods use the binding that is also stored by the base converter.
#pragma warning disable CS9107

/// <summary>
/// An <see cref="ObjectArrayDiscriminatorConverter{T}"/> for types whose constructor takes arguments.
/// NativeAOT references this type only from factories of types that declare a union discriminator.
/// </summary>
/// <typeparam name="TDeclaringType">The type of objects that can be serialized or deserialized with this converter.</typeparam>
/// <typeparam name="TArgumentState">The state object that stores individual member values until the constructor delegate can be invoked.</typeparam>
/// <param name="properties">Property accessors, in array positions matching serialization indexes.</param>
/// <param name="unusedDataProperty">The special <see cref="UnusedDataPacket"/> property, if declared.</param>
/// <param name="argStateCtor">The constructor for the <typeparamref name="TArgumentState"/>.</param>
/// <param name="ctor">The data type's constructor helper.</param>
/// <param name="parameters">Constructor parameter initializers.</param>
/// <param name="parameterShapes">The parameter shapes.</param>
/// <param name="serializeDefaultValuesPolicy">The policy for whether to serialize properties.</param>
/// <param name="deserializeDefaultValuesPolicy">The policy to apply when deserializing properties.</param>
/// <param name="keyedDiscriminator">The keyed union discriminator declared by this object.</param>
internal sealed class ObjectArrayDiscriminatorWithNonDefaultCtorConverter<TDeclaringType, TArgumentState>(
	PropertyAccessors<TDeclaringType>?[] properties,
	DirectPropertyAccess<TDeclaringType, UnusedDataPacket>? unusedDataProperty,
	Func<TArgumentState> argStateCtor,
	Constructor<TArgumentState, TDeclaringType> ctor,
	DeserializableProperty<TArgumentState>?[] parameters,
	IReadOnlyList<IParameterShape> parameterShapes,
	SerializeDefaultValuesPolicy serializeDefaultValuesPolicy,
	DeserializeDefaultValuesPolicy deserializeDefaultValuesPolicy,
	UnionDiscriminatorBinding keyedDiscriminator) : ObjectArrayDiscriminatorConverter<TDeclaringType>(properties, unusedDataProperty, null, [], serializeDefaultValuesPolicy, keyedDiscriminator)
	where TArgumentState : IArgumentState
{
	/// <inheritdoc/>
#pragma warning disable NBMsgPack031 // The core implementation consumes exactly one structure.
	public override TDeclaringType? Read(ref MessagePackReader reader, SerializationContext context) => this.ReadCore(ref reader, ref context);
#pragma warning restore NBMsgPack031

	/// <inheritdoc/>
	internal override TDeclaringType? ReadCore(ref MessagePackReader reader, ref SerializationContext context)
	{
		if (reader.TryReadNil())
		{
			return default;
		}

		context.DepthStep();
		TArgumentState argState = argStateCtor();
		UnusedDataPacket.Array? unused = null;
		TDeclaringType value;
		bool discriminatorSeen = false;

		try
		{
			if (reader.NextMessagePackType == MessagePackType.Map)
			{
				// The indexes we have are the keys in the map rather than indexes into the array.
				int count = reader.ReadMapHeader();
				for (int i = 0; i < count; i++)
				{
					int index = reader.ReadInt32();
					if (index >= 0 && index < properties.Length && parameters[index] is { } deserialize)
					{
						deserialize.Read(ref argState, ref reader, context);
					}
					else if (this.TryReadKeyedDiscriminator(index, ref reader, context, ref discriminatorSeen))
					{
					}
					else
					{
						if (this.UnusedDataProperty?.Setter is not null)
						{
							unused ??= new();
							unused.Add(index, reader.ReadRaw(context));
						}
						else
						{
							reader.Skip(context);
						}
					}
				}
			}
			else
			{
				int count = reader.ReadArrayHeader();
				for (int i = 0; i < count; i++)
				{
					if (parameters.Length > i && parameters[i] is { } deserialize)
					{
						deserialize.Read(ref argState, ref reader, context);
					}
					else if (this.TryReadKeyedDiscriminator(i, ref reader, context, ref discriminatorSeen))
					{
					}
					else if (this.UnusedDataProperty?.Setter is not null)
					{
						unused ??= new();
						unused.Add(i, reader.ReadRaw(context));
					}
					else
					{
						reader.Skip(context);
					}
				}
			}

			ThrowIfMissingRequiredProperties(argState, parameterShapes, deserializeDefaultValuesPolicy);
			value = ctor(ref argState);
		}
		finally
		{
			argState.Return();
		}

		if (unused is not null && value is not null && this.UnusedDataProperty?.Setter is not null)
		{
			this.UnusedDataProperty.Setter(ref value, unused);
		}

		if (value is IMessagePackSerializationCallbacks callbacks)
		{
			callbacks.OnAfterDeserialize();
		}

		return value;
	}

	/// <inheritdoc/>
	public override async ValueTask<TDeclaringType?> ReadAsync(MessagePackAsyncReader reader, SerializationContext context)
	{
		MessagePackStreamingReader streamingReader = reader.CreateStreamingReader();
		bool success;
		while (streamingReader.TryReadNil(out success).NeedsMoreBytes())
		{
			streamingReader = new(await streamingReader.FetchMoreBytesAsync().ConfigureAwait(false));
		}

		if (success)
		{
			reader.ReturnReader(ref streamingReader);
			return default;
		}

		context.DepthStep();
		TArgumentState argState = argStateCtor();
		UnusedDataPacket.Array? unused = null;
		TDeclaringType value;
		bool discriminatorSeen = false;

		try
		{
			MessagePackType peekType;
			while (streamingReader.TryPeekNextMessagePackType(out peekType).NeedsMoreBytes())
			{
				streamingReader = new(await streamingReader.FetchMoreBytesAsync().ConfigureAwait(false));
			}

			if (peekType == MessagePackType.Map)
			{
				int mapEntries;
				while (streamingReader.TryReadMapHeader(out mapEntries).NeedsMoreBytes())
				{
					streamingReader = new(await streamingReader.FetchMoreBytesAsync().ConfigureAwait(false));
				}

				// We're going to read in bursts. Anything we happen to get in one buffer, we'll read synchronously regardless of whether the property is async.
				// But when we run out of buffer, if the next thing to read is async, we'll read it async.
				reader.ReturnReader(ref streamingReader);
				int remainingEntries = mapEntries;
				while (remainingEntries > 0)
				{
					int bufferedStructures = await reader.BufferNextStructuresAsync(1, remainingEntries * 2, context).ConfigureAwait(false);
					MessagePackReader syncReader = reader.CreateBufferedReader();
					int bufferedEntries = bufferedStructures / 2;
					for (int i = 0; i < bufferedEntries; i++)
					{
						int propertyIndex = syncReader.ReadInt32();
						if (propertyIndex >= 0 && propertyIndex < parameters.Length && parameters[propertyIndex] is { Read: { } deserialize })
						{
							deserialize(ref argState, ref syncReader, context);
						}
						else if (this.TryReadKeyedDiscriminator(propertyIndex, ref syncReader, context, ref discriminatorSeen))
						{
						}
						else if (this.UnusedDataProperty?.Setter is not null)
						{
							unused ??= new();
							unused.Add(propertyIndex, syncReader.ReadRaw(context));
						}
						else
						{
							syncReader.Skip(context);
						}

						remainingEntries--;
					}

					if (remainingEntries > 0)
					{
						// To know whether the next property is async, we need to know its assignmentTrackingIndex.
						// If its assignmentTrackingIndex isn't in the buffer, we'll just loop around and get it in the next buffer.
						if (bufferedStructures % 2 == 1)
						{
							// The property name has already been buffered.
							int propertyIndex = syncReader.ReadInt32();
							if (keyedDiscriminator is { KeyIndex: int key } discriminator && key == propertyIndex)
							{
								if (discriminatorSeen)
								{
									throw new MessagePackSerializationException($"The property '{discriminator.Name}' has already been assigned a value.")
									{
										Code = MessagePackSerializationException.ErrorCode.DoublePropertyAssignment,
									};
								}

								reader.ReturnReader(ref syncReader);
								await reader.BufferNextStructuresAsync(1, 1, context).ConfigureAwait(false);
								syncReader = reader.CreateBufferedReader();
								discriminator.Read(ref syncReader, context);
								discriminatorSeen = true;
								reader.ReturnReader(ref syncReader);
								remainingEntries--;
								continue;
							}

							if (propertyIndex >= 0 && propertyIndex < parameters.Length && parameters[propertyIndex] is { PreferAsyncSerialization: true, ReadAsync: { } deserializeAsync })
							{
								// The next property value is async, so turn in our sync reader and read it asynchronously.
								reader.ReturnReader(ref syncReader);
								argState = await deserializeAsync(argState, reader, context).ConfigureAwait(false);
								remainingEntries--;

								// Now loop around to see what else we can do with the next buffer.
								continue;
							}

							// The value is synchronous or unknown. Consume it before the reader position is committed.
							reader.ReturnReader(ref syncReader);
							await reader.BufferNextStructuresAsync(1, 1, context).ConfigureAwait(false);
							syncReader = reader.CreateBufferedReader();
							if (propertyIndex >= 0 && propertyIndex < parameters.Length && parameters[propertyIndex] is { Read: { } deserialize })
							{
								deserialize(ref argState, ref syncReader, context);
							}
							else if (this.UnusedDataProperty?.Setter is not null)
							{
								unused ??= new();
								unused.Add(propertyIndex, syncReader.ReadRaw(context));
							}
							else
							{
								syncReader.Skip(context);
							}

							reader.ReturnReader(ref syncReader);
							remainingEntries--;
							continue;
						}
						else
						{
							// The property name isn't in the buffer, and thus whether it'll have an async reader.
							// Advance the reader so it knows we need more buffer than we got last time.
							reader.ReturnReader(ref syncReader);
							continue;
						}
					}

					reader.ReturnReader(ref syncReader);
				}
			}
			else
			{
				int arrayLength;
				while (streamingReader.TryReadArrayHeader(out arrayLength).NeedsMoreBytes())
				{
					streamingReader = new(await streamingReader.FetchMoreBytesAsync().ConfigureAwait(false));
				}

				reader.ReturnReader(ref streamingReader);
				int i = 0;
				while (i < arrayLength)
				{
					// Do a batch of all the consecutive properties that should be read synchronously.
					int syncBatchSize = NextSyncReadBatchSize();
					if (syncBatchSize > 0)
					{
						await reader.BufferNextStructuresAsync(syncBatchSize, syncBatchSize, context).ConfigureAwait(false);
						MessagePackReader syncReader = reader.CreateBufferedReader();
						for (int syncReadEndExclusive = i + syncBatchSize; i < syncReadEndExclusive; i++)
						{
							if (parameters.Length > i && parameters[i] is { Read: { } deserialize })
							{
								deserialize(ref argState, ref syncReader, context);
							}
							else if (this.TryReadKeyedDiscriminator(i, ref syncReader, context, ref discriminatorSeen))
							{
							}
							else if (this.UnusedDataProperty?.Setter is not null)
							{
								unused ??= new();
								unused.Add(i, syncReader.ReadRaw(context));
							}
							else
							{
								syncReader.Skip(context);
							}
						}

						reader.ReturnReader(ref syncReader);
					}

					// Read any consecutive async parameters.
					for (; i < arrayLength && parameters.Length > i; i++)
					{
						if (parameters[i] is not DeserializableProperty<TArgumentState> { PreferAsyncSerialization: true, ReadAsync: { } deserializeAsync })
						{
							break;
						}

						argState = await deserializeAsync(argState, reader, context).ConfigureAwait(false);
					}

					int NextSyncReadBatchSize()
					{
						// We want to count the number of array elements need to be read up to the next async property.
						for (int j = i; j < arrayLength; j++)
						{
							if (parameters.Length > j)
							{
								DeserializableProperty<TArgumentState>? property = parameters[j];
								if (property is { PreferAsyncSerialization: true })
								{
									return j - i;
								}
							}
						}

						// We didn't encounter any more async property readers.
						return arrayLength - i;
					}
				}
			}

			ThrowIfMissingRequiredProperties(argState, parameterShapes, deserializeDefaultValuesPolicy);
			value = ctor(ref argState);
		}
		finally
		{
			argState.Return();
		}

		if (unused is not null && value is not null && this.UnusedDataProperty?.Setter is not null)
		{
			this.UnusedDataProperty.Setter(ref value, unused);
		}

		if (value is IMessagePackSerializationCallbacks callbacks)
		{
			callbacks.OnAfterDeserialize();
		}

		return value;
	}

	/// <summary>Reads a keyed union discriminator at <paramref name="index"/>.</summary>
	/// <param name="index">The array or int-map index.</param>
	/// <param name="reader">The reader positioned at the value.</param>
	/// <param name="context">The serialization context.</param>
	/// <param name="seen">Whether this discriminator has already been read.</param>
	/// <returns><see langword="true"/> when <paramref name="index"/> is the discriminator.</returns>
	private bool TryReadKeyedDiscriminator(int index, ref MessagePackReader reader, SerializationContext context, ref bool seen)
	{
		if (keyedDiscriminator is not UnionDiscriminatorBinding discriminator || discriminator.KeyIndex != index)
		{
			return false;
		}

		if (seen)
		{
			throw new MessagePackSerializationException($"The property '{discriminator.Name}' has already been assigned a value.")
			{
				Code = MessagePackSerializationException.ErrorCode.DoublePropertyAssignment,
			};
		}

		seen = true;
		discriminator.Read(ref reader, context);
		return true;
	}
}
