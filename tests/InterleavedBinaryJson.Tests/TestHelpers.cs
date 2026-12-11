using System;
using System.IO;
using System.Text;

namespace InterleavedBinaryJson.Tests;

internal static class TestHelpers
{
    public static string ExtractJson(byte[] wire)
    {
        using var input = new MemoryStream(wire);
        using var output = new MemoryStream();

        while (true)
        {
            var type = input.ReadByte();
            if (type < 0)
                throw new EndOfStreamException();

            if (type == 'E')
                break;

            if (type == 'J')
            {
                var length = ReadInt32(input);
                var bytes = new byte[length];
                input.ReadExactly(bytes);
                output.Write(bytes);
            }
            else if (type == 'B')
            {
                _ = ReadInt32(input); // ID
                var length = ReadInt64(input);
                input.Position += length;
            }
            else
            {
                throw new InvalidDataException($"Unexpected segment type {type}.");
            }
        }

        return Encoding.UTF8.GetString(output.ToArray());
    }

    public static int ReadInt32(Stream stream)
    {
        Span<byte> bytes = stackalloc byte[4];
        stream.ReadExactly(bytes);
        return System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes);
    }

    public static long ReadInt64(Stream stream)
    {
        Span<byte> bytes = stackalloc byte[8];
        stream.ReadExactly(bytes);
        return System.Buffers.Binary.BinaryPrimitives.ReadInt64BigEndian(bytes);
    }
}