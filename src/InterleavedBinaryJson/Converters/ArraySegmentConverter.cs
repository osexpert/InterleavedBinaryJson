
using System.Text.Json;

namespace InterleavedBinaryJson.Converters;

internal sealed class ArraySegmentConverter : BinaryConverter<ArraySegment<byte>>
{
    // Same as System.Text.Json: a default ArraySegment<byte> (Array == null) cannot be serialized.
    protected override ReadOnlyMemory<byte> GetBytes(ArraySegment<byte> value) =>
        value.Array is null
            ? throw new InvalidOperationException("The underlying array is null.")
            : value.AsMemory();

    protected override ArraySegment<byte> FromBytes(byte[] bytes) => new(bytes);

	protected override int GetLength(ArraySegment<byte> value) => value.Count;

	protected override ArraySegment<byte> ReadDefault(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		if (reader.TokenType == JsonTokenType.StartArray)
		{
			var list = new List<byte>();
			while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
				list.Add(reader.GetByte());
			return new ArraySegment<byte>(list.ToArray());
		}

		throw new JsonException($"Unexpected token {reader.TokenType} when parsing ArraySegment<byte>.");
	}

	protected override void WriteDefault(Utf8JsonWriter writer, ArraySegment<byte> value, JsonSerializerOptions options)
	{
		writer.WriteStartArray();
		foreach (byte b in value)
			writer.WriteNumberValue(b);
		writer.WriteEndArray();
	}
}
