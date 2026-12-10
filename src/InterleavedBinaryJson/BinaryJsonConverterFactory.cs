using System.Buffers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace InterleavedBinaryJson;

/// <summary>
/// Replaces the normal Base64 JSON representation for the standard byte-oriented types
/// and System.BinaryData with an interleaved binary segment reference.
/// </summary>
internal sealed class BinaryJsonConverterFactory : JsonConverterFactory
{
    /// <summary>
    /// Byte arrays smaller than this are serialized as inline Base64 JSON strings
    /// instead of an interleaved <c>$binary</c> segment, because the framing overhead
    /// (~30+ bytes) would make the wire format larger than Base64 for small payloads.
    /// Measured crossover: root byte[] at ~85 bytes, wrapped property at ~100 bytes.
    /// Using 100 guarantees interleaved is never larger than Base64 above the threshold.
    /// </summary>
    private const int MinBinarySegmentSize = 100;

    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert == typeof(byte[]) ||
        typeToConvert == typeof(Memory<byte>) ||
        typeToConvert == typeof(ReadOnlyMemory<byte>) ||
        typeToConvert == typeof(ArraySegment<byte>) ||
        typeToConvert == typeof(BinaryData);

    public override JsonConverter CreateConverter(
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        if (typeToConvert == typeof(byte[]))
            return new ByteArrayConverter();
        if (typeToConvert == typeof(Memory<byte>))
            return new MemoryByteConverter();
        if (typeToConvert == typeof(ReadOnlyMemory<byte>))
            return new ReadOnlyMemoryByteConverter();
        if (typeToConvert == typeof(ArraySegment<byte>))
            return new ArraySegmentByteConverter();
        if (typeToConvert == typeof(BinaryData))
            return new BinaryDataConverter();

        throw new NotSupportedException($"Unsupported binary type: {typeToConvert}.");
    }

    private abstract class BinaryConverter<T> : JsonConverter<T>
    {
        protected abstract ReadOnlySpan<byte> GetBytes(T value);
        protected abstract T FromBytes(byte[] bytes);

        public override void Write(
            Utf8JsonWriter writer,
            T value,
            JsonSerializerOptions options)
        {
            var bytes = GetBytes(value);

            // Small payloads: write inline Base64 JSON string. The interleaved
            // binary segment framing (~30+ bytes) would be larger than Base64.
            if (bytes.Length < MinBinarySegmentSize)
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

    private sealed class ByteArrayConverter : BinaryConverter<byte[]>
    {
        protected override ReadOnlySpan<byte> GetBytes(byte[] value) => value;
        protected override byte[] FromBytes(byte[] bytes) => bytes;
    }

    private sealed class MemoryByteConverter : BinaryConverter<Memory<byte>>
    {
        protected override ReadOnlySpan<byte> GetBytes(Memory<byte> value) => value.Span;
        protected override Memory<byte> FromBytes(byte[] bytes) => bytes;
    }

    private sealed class ReadOnlyMemoryByteConverter : BinaryConverter<ReadOnlyMemory<byte>>
    {
        protected override ReadOnlySpan<byte> GetBytes(ReadOnlyMemory<byte> value) => value.Span;
        protected override ReadOnlyMemory<byte> FromBytes(byte[] bytes) => bytes;
    }

    private sealed class ArraySegmentByteConverter : BinaryConverter<ArraySegment<byte>>
    {
        protected override ReadOnlySpan<byte> GetBytes(ArraySegment<byte> value) => value.AsSpan();
        protected override ArraySegment<byte> FromBytes(byte[] bytes) => new(bytes);
    }

    private sealed class BinaryDataConverter : BinaryConverter<BinaryData>
    {
        protected override ReadOnlySpan<byte> GetBytes(BinaryData value) => value.ToArray();
        protected override BinaryData FromBytes(byte[] bytes) => BinaryData.FromBytes(bytes);
    }
}
