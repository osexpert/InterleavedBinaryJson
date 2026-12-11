using System;
using System.IO;
using System.Text;

namespace InterleavedBinaryJson;

#if NET8_0_OR_GREATER
#else

public static class StreamExtensions
{
    public static void ReadExactly(this Stream stream, byte[] buffer, int offset, int count)
    {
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

    public static void ReadExactly(this Stream stream, Span<byte> buffer)
    {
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

    //private static void ReadExactly(Stream stream, byte[] buffer)
    //{
    //    var offset = 0;
    //    while (offset < buffer.Length)
    //    {
    //        var read = stream.Read(buffer, offset, buffer.Length - offset);
    //        if (read == 0)
    //            throw new EndOfStreamException();
    //        offset += read;
    //    }
    //}

    internal static async Task ReadExactlyAsync(
        this Stream stream,
        byte[] buffer,
        CancellationToken cancellationToken)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer, offset, buffer.Length - offset, cancellationToken).ConfigureAwait(false);
            if (read == 0)
                throw new EndOfStreamException();
            offset += read;
        }
    }
}
#endif
