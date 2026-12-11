using System;
using System.Collections.Generic;
using System.Text;

namespace InterleavedBinaryJson.Tests
{
	internal class TestHelpers
	{
		private static int ReadVarintInt32(Stream stream)
		{
			var buffer = new byte[10];
			var bytesRead = 0;
			while (bytesRead < buffer.Length)
			{
				var value = stream.ReadByte();
				if (value < 0)
					throw new EndOfStreamException();
				buffer[bytesRead++] = (byte)value;
				if ((value & 0x80) == 0)
					break;
			}

			ulong zigzag = 0;
			int shift = 0;
			for (var i = 0; i < bytesRead; i++)
			{
				zigzag |= (ulong)(buffer[i] & 0x7F) << shift;
				if ((buffer[i] & 0x80) == 0)
					break;
				shift += 7;
			}
			return (int)(zigzag >> 1) ^ -(int)(zigzag & 1UL);
		}

		private static long ReadVarintInt64(Stream stream)
		{
			var buffer = new byte[10];
			var bytesRead = 0;
			while (bytesRead < buffer.Length)
			{
				var value = stream.ReadByte();
				if (value < 0)
					throw new EndOfStreamException();
				buffer[bytesRead++] = (byte)value;
				if ((value & 0x80) == 0)
					break;
			}

			ulong zigzag = 0;
			int shift = 0;
			for (var i = 0; i < bytesRead; i++)
			{
				zigzag |= (ulong)(buffer[i] & 0x7F) << shift;
				if ((buffer[i] & 0x80) == 0)
					break;
				shift += 7;
			}
			return (long)(zigzag >> 1) ^ -(long)(zigzag & 1UL);
		}

		public static string ExtractJson(byte[] wire)
		{
			using var input = new MemoryStream(wire);
			using var output = new MemoryStream();

			while (true)
			{
				var type = input.ReadByte();
				if (type < 0)
					throw new EndOfStreamException();

				if (type == (byte)'E')
					break;

				if (type == (byte)'J')
				{
					var length = ReadVarintInt32(input);
					var bytes = new byte[length];
#if NET8_0_OR_GREATER
					input.ReadExactly(bytes);
#else
                int totalRead = 0;
                while (totalRead < bytes.Length)
                {
                    var read = input.Read(bytes, totalRead, bytes.Length - totalRead);
                    if (read == 0)
                        throw new EndOfStreamException();
                    totalRead += read;
                }
#endif
					output.Write(bytes);
				}
				else if (type == (byte)'B')
				{
					_ = ReadVarintInt32(input); // ID
					var length = ReadVarintInt64(input);
					input.Position += length;
				}
				else
				{
					throw new InvalidDataException($"Unexpected segment type {type}.");
				}
			}

			return Encoding.UTF8.GetString(output.ToArray());
		}
	}
}
