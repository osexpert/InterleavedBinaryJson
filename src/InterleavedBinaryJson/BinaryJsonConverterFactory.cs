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
            // Commit all JSON emitted before this value. The binary frame is then
            // physically placed before the JSON reference for this value.
            writer.Flush();

            var id = BinarySerializationContext.Current.WriteBinary(GetBytes(value));

            writer.WriteStartObject();
            writer.WriteNumber("$binary", id);
            writer.WriteEndObject();
        }

        public override T Read(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.StartObject)
                throw new JsonException("Expected a binary reference object.");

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
