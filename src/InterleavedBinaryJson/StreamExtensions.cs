using System;
using System.IO;
using System.Text;

namespace InterleavedBinaryJson;

internal static class StreamExtensions
{
#if NETSTANDARD2_0
	public static void ReadExactly(this Stream stream, byte[] buffer)
	{
		int totalRead = 0;
		while (totalRead < buffer.Length)
		{
			int read = stream.Read(buffer, totalRead, buffer.Length - totalRead);
			if (read == 0)
				throw new EndOfStreamException("Unable to read beyond the end of the stream.");
			totalRead += read;
		}
	}

	internal static async ValueTask ReadExactlyAsync(
		this Stream stream,
		byte[] buffer,
		CancellationToken cancellationToken)
	{
		var totalRead = 0;
		while (totalRead < buffer.Length)
		{
			var read = await stream.ReadAsync(buffer, totalRead, buffer.Length - totalRead, cancellationToken).ConfigureAwait(false);
			if (read == 0)
				throw new EndOfStreamException("Unable to read beyond the end of the stream.");
			totalRead += read;
		}
	}

#elif NETSTANDARD2_1
	public static void ReadExactly(this Stream stream, Span<byte> buffer)
    {
        int totalRead = 0;
        while (totalRead < buffer.Length)
        {
			int read = stream.Read(buffer[totalRead..]);
			if (read == 0)
                throw new EndOfStreamException("Unable to read beyond the end of the stream.");
            totalRead += read;
        }
    }

	internal static async ValueTask ReadExactlyAsync(
		this Stream stream,
		Memory<byte> buffer,
		CancellationToken cancellationToken)
	{
		var totalRead = 0;
		while (totalRead < buffer.Length)
		{
			var read = await stream.ReadAsync(buffer[totalRead..], cancellationToken).ConfigureAwait(false);
			if (read == 0)
                throw new EndOfStreamException("Unable to read beyond the end of the stream.");
			totalRead += read;
		}
	}

#endif

}
