using System.Text.Json;
using System.Text.Json.Serialization;

namespace InterleavedBinaryJson;

/// <summary>
/// Abstract base converter for byte-oriented types.
/// Payloads smaller than <see cref="BinaryJsonConverterFactory.MinBinarySegmentSize"/>
/// are written as inline Base64 JSON; larger payloads use interleaved <c>$binary</c> segments.
/// </summary>
internal abstract class BinaryConverter<T> : JsonConverter<T>
{
    protected abstract ReadOnlySpan<byte> GetBytes(T value);
    protected abstract T FromBytes(byte[] bytes);

    public override void Write(
        Utf8JsonWriter writer,
        T value,
        JsonSerializerOptions options)
    {
        var bytes = GetBytes(value);

        // Small payloads: write inline Base64 JSON string.
        if (bytes.Length < BinaryJsonConverterFactory.MinBinarySegmentSize)
        {
            writer.WriteStringValue(Convert.ToBase64String(bytes));
            return;
        }

        // Larger payloads: use interleaved binary segment.
        writer.Flush();

        var id = BinarySerializationContext.Current.WriteBinary(bytes);

        writer.WriteStartObject();
        writer.WriteNumber("$binary", id);
        writer.WriteEndObject();
    }

    public override T Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        // Inline Base64 JSON string (used for small payloads).
        if (reader.TokenType == JsonTokenType.String)
        {
            var base64 = reader.GetString();
            if (base64 is null)
                throw new JsonException("Expected a Base64 string value.");
            return FromBytes(Convert.FromBase64String(base64));
        }

        // Interleaved binary segment reference (used for larger payloads).
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("Expected a binary reference object or a Base64 string.");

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
}