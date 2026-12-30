// Copyright (c) Andrew Arnott. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;

namespace Nerdbank.MessagePack.Converters;

/// <summary>
/// Serializes and deserializes a 1-rank array.
/// </summary>
/// <typeparam name="TElement">The element type.</typeparam>
/// <param name="elementConverter">The converter for array elements.</param>
internal class ArrayConverter<TElement>(MessagePackConverter<TElement> elementConverter) : MessagePackConverter<TElement[]>
{
	/// <summary>
	/// A value indicating whether elements may be converted while sharing this converter's context by reference rather than copying it per element.
	/// </summary>
	private readonly bool shareContextWithElements = elementConverter.CoreMutatesOnlyDepth;

	/// <inheritdoc/>
	public override bool PreferAsyncSerialization => true;

	/// <inheritdoc/>
	public override TElement[]? Read(ref MessagePackReader reader, SerializationContext context)
	{
		if (reader.TryReadNil())
		{
			return null;
		}

		context.DepthStep();
		int count = reader.ReadArrayHeader();
		TElement[] array = [];
		int i = 0;
		try
		{
			if (this.shareContextWithElements)
			{
				int depth = context.MaxDepth;
				for (; i < count; i++)
				{
					Grow(ref array, i, count, allowSlack: false, context);
					array[i] = elementConverter.ReadCore(ref reader, ref context)!;
					context.MaxDepth = depth;
				}
			}
			else
			{
				for (; i < count; i++)
				{
					Grow(ref array, i, count, allowSlack: false, context);
					array[i] = elementConverter.Read(ref reader, context)!;
				}
			}
		}
		catch (Exception ex) when (ShouldWrapSerializationException(ex, context.CancellationToken))
		{
			throw new MessagePackSerializationException(CreateFailReadingValueAtIndex(typeof(TElement), i), ex);
		}

		return array;
	}

	/// <inheritdoc/>
	public override void Write(ref MessagePackWriter writer, in TElement[]? value, SerializationContext context)
	{
		if (value is null)
		{
			writer.WriteNil();
			return;
		}

		context.DepthStep();
		writer.WriteArrayHeader(value.Length);
		int i = 0;
		try
		{
			if (this.shareContextWithElements)
			{
				int depth = context.MaxDepth;
				for (; i < value.Length; i++)
				{
					elementConverter.WriteCore(ref writer, value[i], ref context);
					context.MaxDepth = depth;
				}
			}
			else
			{
				for (; i < value.Length; i++)
				{
					elementConverter.Write(ref writer, value[i], context);
				}
			}
		}
		catch (Exception ex) when (ShouldWrapSerializationException(ex, context.CancellationToken))
		{
			throw new MessagePackSerializationException(CreateFailWritingValueAtIndex(typeof(TElement), i), ex);
		}
	}

	/// <inheritdoc/>
	public override async ValueTask WriteAsync(MessagePackAsyncWriter writer, TElement[]? value, SerializationContext context)
	{
		if (value is null)
		{
			writer.WriteNil();
			return;
		}

		context.DepthStep();
		if (elementConverter.PreferAsyncSerialization)
		{
			writer.WriteArrayHeader(value.Length);
			int i = 0;
			try
			{
				for (; i < value.Length; i++)
				{
					await elementConverter.WriteAsync(writer, value[i], context).ConfigureAwait(false);
					await writer.FlushIfAppropriateAsync(context).ConfigureAwait(false);
				}
			}
			catch (Exception ex) when (ShouldWrapSerializationException(ex, context.CancellationToken))
			{
				throw new MessagePackSerializationException(CreateFailWritingValueAtIndex(typeof(TElement), i), ex);
			}
		}
		else
		{
			MessagePackWriter syncWriter = writer.CreateWriter();
			syncWriter.WriteArrayHeader(value.Length);
			int progress = 0;
			do
			{
				try
				{
					for (; progress < value.Length && !writer.IsTimeToFlush(context, syncWriter); progress++)
					{
						elementConverter.Write(ref syncWriter, value[progress], context);
						context.CancellationToken.ThrowIfCancellationRequested();
					}
				}
				catch (Exception ex) when (ShouldWrapSerializationException(ex, context.CancellationToken))
				{
					throw new MessagePackSerializationException(CreateFailWritingValueAtIndex(typeof(TElement), progress), ex);
				}

				if (writer.IsTimeToFlush(context, syncWriter))
				{
					writer.ReturnWriter(ref syncWriter);
					await writer.FlushIfAppropriateAsync(context).ConfigureAwait(false);
					syncWriter = writer.CreateWriter();
				}
			}
			while (progress < value.Length);

			writer.ReturnWriter(ref syncWriter);
		}
	}

	/// <inheritdoc/>
	public override async ValueTask<TElement[]?> ReadAsync(MessagePackAsyncReader reader, SerializationContext context)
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
			return null;
		}

		if (elementConverter.PreferAsyncSerialization)
		{
			context.DepthStep();

			int count;
			while (streamingReader.TryReadArrayHeader(out count).NeedsMoreBytes())
			{
				streamingReader = new(await streamingReader.FetchMoreBytesAsync().ConfigureAwait(false));
			}

			reader.ReturnReader(ref streamingReader);
			TElement[] elements = [];
			int i = 0;
			try
			{
				for (; i < count; i++)
				{
					Grow(ref elements, i, count, allowSlack: false, context, countIsCorroborated: false);
					elements[i] = (await elementConverter.ReadAsync(reader, context).ConfigureAwait(false))!;
				}

				return elements;
			}
			catch (Exception ex) when (ShouldWrapSerializationException(ex, context.CancellationToken))
			{
				throw new MessagePackSerializationException(CreateFailReadingValueAtIndex(typeof(TElement), i), ex);
			}
		}
		else
		{
			reader.ReturnReader(ref streamingReader);
			await reader.BufferNextStructureAsync(context).ConfigureAwait(false);
			MessagePackReader syncReader = reader.CreateBufferedReader();
			TElement[] array = this.Read(ref syncReader, context)!;
			reader.ReturnReader(ref syncReader);
			return array;
		}
	}

	/// <inheritdoc/>
	public override JsonObject? GetJsonSchema(JsonSchemaContext context, ITypeShape typeShape)
	{
		return new JsonObject
		{
			["type"] = "array",
			["items"] = context.GetJsonSchema(((IEnumerableTypeShape<TElement[], TElement>)typeShape).ElementType),
		};
	}
}
