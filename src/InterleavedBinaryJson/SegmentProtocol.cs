using System.Runtime.InteropServices;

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

#if NETSTANDARD2_0
	public static void WriteJsonSegment(Stream stream, ReadOnlyMemory<byte> json)
	{
		stream.WriteByte(JsonSegment);

		byte[] buffer = new byte[VarInt.MaxBytes];

		var lengthWritten = VarInt.WriteInt32(buffer, json.Length);
		stream.Write(buffer, 0, lengthWritten);

		if (MemoryMarshal.TryGetArray(json, out var seg))
			stream.Write(seg.Array, seg.Offset, seg.Count);
		else
		{
			byte[] jsonArray = json.ToArray();
			stream.Write(jsonArray, 0, jsonArray.Length);
		}
	}
#endif

#if !NETSTANDARD2_0
	public static void WriteJsonSegment(Stream stream, ReadOnlySpan<byte> json)
	{
		stream.WriteByte(JsonSegment);

		Span<byte> buffer = stackalloc byte[VarInt.MaxBytes];

		var lengthWritten = VarInt.WriteInt32(buffer, json.Length);
		stream.Write(buffer[..lengthWritten]);
		stream.Write(json);
	}
#endif

	public static void WriteBinarySegment(Stream stream, int id, ReadOnlyMemory<byte> payload)
	{
		stream.WriteByte(BinarySegment);

#if NETSTANDARD2_0
		byte[] buffer = new byte[VarInt.MaxBytes];

		var idWritten = VarInt.WriteInt32(buffer, id);
		stream.Write(buffer, 0, idWritten);

		var lengthWritten = VarInt.WriteInt32(buffer, payload.Length);
		stream.Write(buffer, 0, lengthWritten);

		if (MemoryMarshal.TryGetArray(payload, out var seg))
			stream.Write(seg.Array, seg.Offset, seg.Count);
		else
		{
			byte[] payloadArray = payload.ToArray();
			stream.Write(payloadArray, 0, payloadArray.Length);
		}
#else
        Span<byte> buffer = stackalloc byte[VarInt.MaxBytes];

        var idWritten = VarInt.WriteInt32(buffer, id);
        stream.Write(buffer[..idWritten]);

        var lengthWritten = VarInt.WriteInt32(buffer, payload.Length);
        stream.Write(buffer[..lengthWritten]);

        stream.Write(payload.Span);
#endif
	}

	public static void WriteEndSegment(Stream stream) => stream.WriteByte(EndSegment);
}
