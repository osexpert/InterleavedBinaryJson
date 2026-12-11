using System;
using System.IO;
using System.Text;

namespace InterleavedBinaryJson.Tests;

#if NET8_0_OR_GREATER
#else

public static class StreamExtensions
{
	public static void ReadExactly(this Stream stream, byte[] buffer, int offset, int count)
	{
		//ArgumentNullException.ThrowIfNull(stream);
		//ArgumentNullException.ThrowIfNull(buffer);
		//ArgumentOutOfRangeException.ThrowIfNegative(offset);
		//ArgumentOutOfRangeException.ThrowIfNegative(count);
		if (buffer.Length - offset < count)
		{
			throw new ArgumentException("Offset and length were out of bounds for the array.");
		}

		int totalRead = 0;
		while (totalRead < count)
		{
			int read = stream.Read(buffer, offset + totalRead, count - totalRead);
			if (read == 0)
			{
				throw new EndOfStreamException("Unable to read beyond the end of the stream.");
			}
			totalRead += read;
		}
	}

	// Span<byte> overload (requires .NET Core 2.1+ / .NET Standard 2.1+)
	public static void ReadExactly(this Stream stream, Span<byte> buffer)
	{
		//ArgumentNullException.ThrowIfNull(stream);

		int totalRead = 0;
		while (totalRead < buffer.Length)
		{
			int read = stream.Read(buffer.Slice(totalRead));
			if (read == 0)
			{
				throw new EndOfStreamException("Unable to read beyond the end of the stream.");
			}
			totalRead += read;
		}
	}
}
#endif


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
#if NET8_0_OR_GREATER
        stream.ReadExactly(bytes);
#else
		stream.Read(bytes);
#endif
		return System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes);
    }

    public static long ReadInt64(Stream stream)
    {
        Span<byte> bytes = stackalloc byte[8];
        stream.ReadExactly(bytes);
        return System.Buffers.Binary.BinaryPrimitives.ReadInt64BigEndian(bytes);
    }
}