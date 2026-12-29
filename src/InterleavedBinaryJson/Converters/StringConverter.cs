using InterleavedBinaryJson;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

internal sealed class StringConverter : JsonConverter<string?>
{
	public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
	{
		var ctx = BinarySerializationContext.Current;
		if (value is null)
		{
			writer.WriteNullValue();
			return;
		}

		if (ctx.BinOptions.BinaryStringSerialization?.Invoke(value) ?? false)
		{
			var bytes = Encoding.UTF8.GetBytes(value);
			// No writer.Flush() here. Binaries are queued and InterleavingWriteStream
			// write it before next JSON-chunk.
			var id = ctx.WriteBinary(bytes);

			writer.WriteStartObject();
			writer.WriteNumber("$bin", id);
			writer.WriteEndObject();
			return;
		}

		writer.WriteStringValue(value);
	}

	public override string? Read(
		ref Utf8JsonReader reader,
		Type typeToConvert,
		JsonSerializerOptions options)
	{
		// Interleaved binary segment reference (used for larger payloads).
		if (reader.TokenType == JsonTokenType.Null)
			return null;

		if (reader.TokenType == JsonTokenType.StartObject)
		{
			if (!reader.Read() || reader.TokenType != JsonTokenType.PropertyName ||
				!reader.ValueTextEquals("$bin"u8))
				throw new JsonException("Expected the '$bin' property.");

			if (!reader.Read() || reader.TokenType != JsonTokenType.Number ||
				!reader.TryGetInt32(out var id) || id <= 0)
				throw new JsonException("Expected a positive integer binary segment id.");

			if (!reader.Read() || reader.TokenType != JsonTokenType.EndObject)
				throw new JsonException("Unexpected content in binary reference object.");

			return Encoding.UTF8.GetString(BinarySerializationContext.Current.TakeReadPayload(id));
		}

		if (reader.TokenType == JsonTokenType.String)
			return reader.GetString();

		throw new JsonException("Expected a binary reference object or a string.");
	}
}
