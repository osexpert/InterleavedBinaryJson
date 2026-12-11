using System;

namespace InterleavedBinaryJson;

/// <summary>
/// 7-bit unsigned variable-length integer encoding (varint).
/// Each byte uses the high bit as a continuation flag; the lower 7 bits hold data.
/// </summary>
internal static class Varint
{
    /// <summary>Maximum number of bytes needed to encode a uint64 varint (10 bytes).</summary>
    public const int MaxBytes = 10;

    /// <summary>Writes an unsigned 64-bit value as a varint and returns the number of bytes written.</summary>
    public static int WriteUInt64(Span<byte> buffer, ulong value)
    {
        if (buffer.Length < MaxBytes)
            throw new ArgumentException("Buffer is too small for a varint.", nameof(buffer));

        int index = 0;
        while (value >= 0x80UL)
        {
            buffer[index++] = (byte)(value | 0x80UL);
            value >>= 7;
        }
        buffer[index++] = (byte)value;
        return index;
    }

    /// <summary>Reads an unsigned 64-bit varint and returns the value plus bytes consumed.</summary>
    public static ulong ReadUInt64(ReadOnlySpan<byte> buffer, out int bytesRead)
    {
        ulong result = 0;
        int shift = 0;
        bytesRead = 0;

        while (bytesRead < buffer.Length)
        {
            byte b = buffer[bytesRead++];
            result |= (ulong)(b & 0x7F) << shift;

            if ((b & 0x80) == 0)
                return result;

            shift += 7;
            if (shift >= 64)
                throw new FormatException("Varint is too long.");
        }

        throw new FormatException("Incomplete varint.");
    }

    /// <summary>Writes a signed 64-bit value as a zigzag-encoded varint.</summary>
    public static int WriteInt64(Span<byte> buffer, long value)
    {
        ulong zigzag = (ulong)((value << 1) ^ (value >> 63));
        return WriteUInt64(buffer, zigzag);
    }

    /// <summary>Reads a zigzag-encoded varint as a signed 64-bit value.</summary>
    public static long ReadInt64(ReadOnlySpan<byte> buffer, out int bytesRead)
    {
        ulong zigzag = ReadUInt64(buffer, out bytesRead);
        return (long)(zigzag >> 1) ^ -(long)(zigzag & 1UL);
    }

    /// <summary>Writes a signed 32-bit value as a zigzag-encoded varint.</summary>
    public static int WriteInt32(Span<byte> buffer, int value)
    {
        return WriteInt64(buffer, value);
    }

    /// <summary>Reads a zigzag-encoded varint as a signed 32-bit value.</summary>
    public static int ReadInt32(ReadOnlySpan<byte> buffer, out int bytesRead)
    {
        return (int)ReadInt64(buffer, out bytesRead);
    }

    /// <summary>Computes the number of bytes needed to encode a uint64 varint.</summary>
    //public static int GetUInt64Size(ulong value)
    //{
    //    int size = 1;
    //    while (value >= 0x80UL)
    //    {
    //        size++;
    //        value >>= 7;
    //    }
    //    return size;
    //}
}
