﻿#if NET8_0_OR_GREATER
using System.Collections.Immutable;
using System.Text.Json;

namespace InterleavedBinaryJson.Converters;

internal sealed class ImmutableArrayConverter : BinaryConverter<ImmutableArray<byte>>
{
	// Same as System.Text.Json: a default ImmutableArray<byte> cannot be serialized.
	protected override ReadOnlyMemory<byte> GetBytes(ImmutableArray<byte> value) =>
		value.IsDefault
			? throw new InvalidOperationException(
				"This operation cannot be performed on a default instance of ImmutableArray<byte>. " +
				"Consider initializing the array, or checking the ImmutableArray<byte>.IsDefault property.")
			: value.AsMemory();

	protected override ImmutableArray<byte> FromBytes(byte[] bytes) => ImmutableArray.Create(bytes);

	protected override int GetLength(ImmutableArray<byte> value) =>
		value.IsDefault
			? throw new InvalidOperationException(
				"This operation cannot be performed on a default instance of ImmutableArray<byte>. " +
				"Consider initializing the array, or checking the ImmutableArray<byte>.IsDefault property.")
			: value.Length;

	protected override ImmutableArray<byte> ReadDefault(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		if (reader.TokenType == JsonTokenType.StartArray)
		{
			var builder = ImmutableArray.CreateBuilder<byte>();
			while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
				builder.Add(reader.GetByte());
			return builder.ToImmutable();
		}

		throw new JsonException($"Unexpected token {reader.TokenType} when parsing ImmutableArray<byte>.");
	}

	protected override void WriteDefault(Utf8JsonWriter writer, ImmutableArray<byte> value, JsonSerializerOptions options)
	{
		writer.WriteStartArray();
		foreach (byte b in value)
			writer.WriteNumberValue(b);
		writer.WriteEndArray();
	}
}
#endif
