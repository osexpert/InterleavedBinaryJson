using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace InterleavedBinaryJson;

/// <summary>
/// 7-bit unsigned variable-length integer encoding (varint).
/// Each byte uses the high bit as a continuation flag; the lower 7 bits hold data.
/// </summary>
internal static class VarInt
{
	/// <summary>Maximum number of bytes needed to encode a uint32 varint (5 bytes).</summary>
	public const int MaxBytes = 5;

	/// <summary>Writes an unsigned 32-bit value as a varint and returns the number of bytes written.</summary>
	private static int WriteUInt32(Span<byte> buffer, uint value)
	{
		if (buffer.Length < MaxBytes)
			throw new ArgumentException("Buffer is too small for a VarInt.", nameof(buffer));

		int index = 0;
		while (value >= 0x80U)
		{
			buffer[index++] = (byte)(value | 0x80U);
			value >>= 7;
		}
		buffer[index++] = (byte)value;

		return index;
	}

	/// <summary>Reads an unsigned 32-bit varint and returns the value plus bytes consumed.</summary>
	private static uint ReadUInt32(ReadOnlySpan<byte> buffer, out int bytesRead)
	{
		uint result = 0;
		var shift = 0;
		bytesRead = 0;

		while (bytesRead < buffer.Length)
		{
			var b = buffer[bytesRead++];

			if (shift == 28 && b > 0x0F)
				throw new FormatException("VarInt is too long or out of range.");

			result |= (uint)(b & 0x7F) << shift;
			if ((b & 0x80) == 0)
				return result;

			shift += 7;
		}

		throw new FormatException("Incomplete VarInt.");
	}

	/// <summary>Writes a signed 32-bit value as a zigzag-encoded varint.</summary>
	public static int WriteInt32(Span<byte> buffer, int value)
	{
		if (value < 0)
			throw new ArgumentException("Value less than 0");
		return WriteUInt32(buffer, (uint)value);
	}

	/// <summary>Reads a zigzag-encoded varint as a signed 32-bit value.</summary>
	public static int ReadInt32(ReadOnlySpan<byte> buffer, out int bytesRead)
	{
		uint zigzag = ReadUInt32(buffer, out bytesRead);
		if (zigzag > int.MaxValue)
			throw new ArgumentException("Value more than int.MaxValue");
		return (int)zigzag;
	}


}
