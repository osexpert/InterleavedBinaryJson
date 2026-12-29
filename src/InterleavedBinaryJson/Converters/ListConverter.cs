using System.Text.Json;

namespace InterleavedBinaryJson.Converters;

internal sealed class ListConverter : BinaryConverter<List<byte>>
{
	protected override ReadOnlyMemory<byte> GetBytes(List<byte> value) => value.ToArray();

	protected override List<byte> FromBytes(byte[] bytes) => new List<byte>(bytes);

	protected override int GetLength(List<byte> value) => value.Count;

	protected override List<byte> ReadDefault(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		if (reader.TokenType == JsonTokenType.StartArray)
		{
			var builder = new List<byte>();
			while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
				builder.Add(reader.GetByte());
			return builder;
		}

		throw new JsonException($"Unexpected token {reader.TokenType} when parsing List<byte>.");
	}

	protected override void WriteDefault(Utf8JsonWriter writer, List<byte> value, JsonSerializerOptions options)
	{
		writer.WriteStartArray();
		foreach (byte b in value)
			writer.WriteNumberValue(b);
		writer.WriteEndArray();
	}
}

