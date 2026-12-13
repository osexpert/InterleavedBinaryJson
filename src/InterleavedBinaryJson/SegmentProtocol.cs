namespace InterleavedBinaryJson;

/// <summary>
/// Wire format using 7-bit varint encoding:
/// J + Varint(json byte count) + JSON bytes
/// B + Varint(id) + Varint(binary byte count) + binary bytes
/// E
/// </summary>
internal static class SegmentProtocol
{
	public const byte JsonSegment = (byte)'J';
	public const byte BinarySegment = (byte)'B';
	public const byte EndSegment = (byte)'E';

	public static void WriteJsonSegment(Stream stream, ReadOnlySpan<byte> json)
	{
		if (json.Length > int.MaxValue)
			throw new InvalidDataException("JSON segment is too large.");

		stream.WriteByte(JsonSegment);

#if NETSTANDARD2_0
		byte[] lengthBuffer = new byte[VarInt.MaxBytes];
		var lengthWritten = VarInt.WriteInt32(lengthBuffer, json.Length);
		stream.Write(lengthBuffer, 0, lengthWritten);

		byte[] jsonArray = json.ToArray();
		stream.Write(jsonArray, 0, jsonArray.Length);
#else
        Span<byte> lengthBuffer = stackalloc byte[VarInt.MaxBytes];
        var lengthWritten = VarInt.WriteInt32(lengthBuffer, json.Length);
        stream.Write(lengthBuffer[..lengthWritten]);
        stream.Write(json);
#endif
	}

	public static void WriteBinarySegment(Stream stream, int id, ReadOnlySpan<byte> payload)
	{
		stream.WriteByte(BinarySegment);

#if NETSTANDARD2_0
		byte[] idBuffer = new byte[VarInt.MaxBytes];
		var idWritten = VarInt.WriteInt32(idBuffer, id);
		stream.Write(idBuffer, 0, idWritten);

		byte[] lengthBuffer = new byte[VarInt.MaxBytes];
		var lengthWritten = VarInt.WriteInt64(lengthBuffer, payload.Length);
		stream.Write(lengthBuffer, 0, lengthWritten);

		byte[] payloadArray = payload.ToArray();
		stream.Write(payloadArray, 0, payloadArray.Length);
#else
        Span<byte> idBuffer = stackalloc byte[VarInt.MaxBytes];
        var idWritten = VarInt.WriteInt32(idBuffer, id);
        stream.Write(idBuffer[..idWritten]);

        Span<byte> lengthBuffer = stackalloc byte[VarInt.MaxBytes];
        var lengthWritten = VarInt.WriteInt64(lengthBuffer, payload.Length);
        stream.Write(lengthBuffer[..lengthWritten]);

        stream.Write(payload);
#endif
	}

	public static void WriteEndSegment(Stream stream) => stream.WriteByte(EndSegment);
}