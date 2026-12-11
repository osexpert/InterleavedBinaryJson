using System.IO;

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

        Span<byte> lengthBuffer = stackalloc byte[Varint.MaxBytes];
        var lengthWritten = Varint.WriteInt32(lengthBuffer, json.Length);
        stream.Write(lengthBuffer[..lengthWritten]);
        stream.Write(json);
    }

    public static void WriteBinarySegment(Stream stream, int id, ReadOnlySpan<byte> payload)
    {
        stream.WriteByte(BinarySegment);

        Span<byte> idBuffer = stackalloc byte[Varint.MaxBytes];
        var idWritten = Varint.WriteInt32(idBuffer, id);
        stream.Write(idBuffer[..idWritten]);

        Span<byte> lengthBuffer = stackalloc byte[Varint.MaxBytes];
        var lengthWritten = Varint.WriteInt64(lengthBuffer, payload.Length);
        stream.Write(lengthBuffer[..lengthWritten]);

        stream.Write(payload);
    }

    public static void WriteEndSegment(Stream stream) => stream.WriteByte(EndSegment);
}
