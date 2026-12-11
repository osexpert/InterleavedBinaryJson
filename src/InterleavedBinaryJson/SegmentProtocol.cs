using System.Buffers.Binary;
using System.IO;

namespace InterleavedBinaryJson;

/// <summary>
/// Wire format:
/// J + Int32BE(json byte count) + JSON bytes
/// B + Int32BE(id) + Int64BE(binary byte count) + binary bytes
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
        WriteInt32(stream, json.Length);
        stream.Write(json);
    }

    public static void WriteBinarySegment(Stream stream, int id, ReadOnlySpan<byte> payload)
    {
        stream.WriteByte(BinarySegment);
        WriteInt32(stream, id);
        WriteInt64(stream, payload.Length);
        stream.Write(payload);
    }

    public static void WriteEndSegment(Stream stream) => stream.WriteByte(EndSegment);

    private static void WriteInt32(Stream stream, int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        stream.Write(bytes);
    }

    private static void WriteInt64(Stream stream, long value)
    {
        Span<byte> bytes = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(bytes, value);
        stream.Write(bytes);
    }
}