using System;
using System.IO;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InterleavedBinaryJson;

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class TestBinaryCrossover
{
    private static byte[] InterleavedBytes<T>(T value)
    {
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, value);
        return stream.ToArray();
    }

    private static int Base64Bytes<T>(T value)
    {
        using var stream = new MemoryStream();
        JsonSerializer.Serialize(stream, value, new JsonSerializerOptions());
        return (int)stream.Length;
    }

    [TestMethod]
    public void FindCrossoverPoint_ByteArrayWrapper()
    {
        // Find where interleaved becomes smaller than base64
        int? interleavedFirstWins = null;
        for (int n = 0; n <= 200; n++)
        {
            var data = new ByteArrayWrapper { Value = new byte[n] };
            var interleaved = InterleavedBytes(data);
            var base64 = Base64Bytes(data);
            if (interleaved.Length < base64)
            {
                interleavedFirstWins = n;
                break;
            }
        }

        // Sanity: interleaved should win somewhere before 200 bytes
        Assert.IsTrue(interleavedFirstWins.HasValue, "Interleaved should win for some payload size <= 200");
        // And base64 should win for small payloads (e.g. 0 bytes)
        var zero = new ByteArrayWrapper { Value = Array.Empty<byte>() };
        Assert.IsTrue(InterleavedBytes(zero).Length > Base64Bytes(zero),
            "Base64 should win for empty array");

        Console.WriteLine($"Crossover for ByteArrayWrapper: interleaved first wins at {interleavedFirstWins} bytes");
    }

    [TestMethod]
    public void FindCrossoverPoint_RootByteArray()
    {
        int? interleavedFirstWins = null;
        for (int n = 0; n <= 200; n++)
        {
            var interleaved = InterleavedBytes((byte[]?)new byte[n]);
            using var base64Stream = new MemoryStream();
            JsonSerializer.Serialize(base64Stream, (byte[]?)new byte[n], new JsonSerializerOptions());
            var base64Len = (int)base64Stream.Length;

            if (interleaved.Length < base64Len)
            {
                interleavedFirstWins = n;
                break;
            }
        }

        Assert.IsTrue(interleavedFirstWins.HasValue, "Interleaved should win for some root payload size <= 200");
        Console.WriteLine($"Crossover for root byte[]: interleaved first wins at {interleavedFirstWins} bytes");
    }

    public class ByteArrayWrapper { public byte[]? Value { get; set; } }
}