using System;
using System.Collections.Generic;
using System.Text;

namespace InterleavedBinaryJson.Tests
{
	internal class TestHelpers
	{
		private static int ReadVarInt32(Stream stream)
		{
			var buffer = new byte[VarInt.MaxBytes];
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

			return VarInt.ReadInt32(buffer, out var read);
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
					var length = ReadVarInt32(input);
					var bytes = new byte[length];
#if NET8_0_OR_GREATER
					input.ReadExactly(bytes);
#else
					input.ReadExactly(bytes);
#endif

#if NET48
					output.Write(bytes, 0, length);
#else
					output.Write(bytes);
#endif
				}
				else if (type == (byte)'B')
				{
					_ = ReadVarInt32(input); // ID
					var length = ReadVarInt32(input);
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
