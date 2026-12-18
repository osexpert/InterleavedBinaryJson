using InterleavedBinaryJson;
using System.Text.Json;
using System.Text.Json.Serialization;

internal abstract class BinaryConverter<T> : JsonConverter<T>
{
	protected abstract int GetLength(T value);

	protected abstract ReadOnlyMemory<byte> GetBytes(T value);
	protected abstract T FromBytes(byte[] bytes);

	protected virtual void WriteDefault(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
	{
		writer.WriteBase64StringValue(GetBytes(value).Span);
	}
	protected virtual T ReadDefault(
		ref Utf8JsonReader reader,
		Type typeToConvert,
		JsonSerializerOptions options)
	{
		if (reader.TokenType == JsonTokenType.String)
			return FromBytes(reader.GetBytesFromBase64());

		throw new JsonException("Expected a binary reference object or default."); // base&4, array etc.
	}

	/// <summary>
	/// The value read from a JSON <c>null</c>. Only reached for non-nullable value types, because
	/// System.Text.Json never passes <c>null</c> to a converter of a reference type. Matches
	/// System.Text.Json: <c>Memory&lt;byte&gt;</c> and <c>ReadOnlyMemory&lt;byte&gt;</c> override this to
	/// return an empty value, while the other types reject <c>null</c>.
	/// </summary>
	protected virtual T ReadNull() =>
		throw new JsonException($"The JSON value 'null' cannot be converted to {typeof(T)}.");


	public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
	{
		var length = GetLength(value);
		var ctx = BinarySerializationContext.Current;
		if (length < ctx.BinOptions.MinBinarySegmentSize)
		{
			//writer.WriteBase64StringValue(GetBytes(value).Span);
			WriteDefault(writer, value, options);
			return;
		}

		var bytes = GetBytes(value);
		// No writer.Flush() here. Binaries are queued and InterleavingWriteStream
		// write it before next JSON-chunk.
		var id = ctx.WriteBinary(bytes);

		writer.WriteStartObject();
		writer.WriteNumber("$binary", id);
		writer.WriteEndObject();
	}

	public override T Read(
		ref Utf8JsonReader reader,
		Type typeToConvert,
		JsonSerializerOptions options)
	{
		//if (reader.TokenType == JsonTokenType.Null)
		//	return ReadNull();

		// Inline Base64 JSON string (used for small payloads).
		//if (reader.TokenType == JsonTokenType.String)
		//{
			
		//	//return FromBytes(reader.GetBytesFromBase64());
		//}

		// Interleaved binary segment reference (used for larger payloads).
		if (reader.TokenType == JsonTokenType.StartObject)
		{
			//throw new JsonException("Expected a binary reference object or a Base64 string.");

			if (!reader.Read() || reader.TokenType != JsonTokenType.PropertyName ||
				!reader.ValueTextEquals("$binary"u8))
				throw new JsonException("Expected the '$binary' property.");

			if (!reader.Read() || reader.TokenType != JsonTokenType.Number ||
				!reader.TryGetInt32(out var id) || id <= 0)
				throw new JsonException("Expected a positive integer binary segment ID.");

			if (!reader.Read() || reader.TokenType != JsonTokenType.EndObject)
				throw new JsonException("Unexpected content in binary reference object.");

			return FromBytes(BinarySerializationContext.Current.TakeReadPayload(id));
		}

		return ReadDefault(ref reader, typeToConvert, options);
		//
	}
}
