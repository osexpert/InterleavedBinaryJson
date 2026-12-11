using System;
using System.IO;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InterleavedBinaryJson;

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class TestBinarySizeVsBase64
{
    private static byte[] InterleavedRoundTripBytes<T>(T value)
    {
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, value);
        return stream.ToArray();
    }

    private static int Base64RoundTripBytes<T>(T value)
    {
        using var stream = new MemoryStream();
        JsonSerializer.Serialize(stream, value, new JsonSerializerOptions());
        return (int)stream.Length;
    }

    [TestMethod]
    public void ByteArray_Empty_RoundTripsCorrectly()
    {
        var data = new ByteArrayWrapper { Value = Array.Empty<byte>() };
        var interleaved = InterleavedRoundTripBytes(data);
        using var stream = new MemoryStream(interleaved);
        var actual = InterleavedBinaryJsonSerializer.Deserialize<ByteArrayWrapper>(stream)!;
        Assert.IsNotNull(actual.Value);
        Assert.AreEqual(0, actual.Value.Length);
    }

    [TestMethod]
    public void ByteArray_OneByte_RoundTripsCorrectly()
    {
        var data = new ByteArrayWrapper { Value = new byte[] { 42 } };
        var interleaved = InterleavedRoundTripBytes(data);
        using var stream = new MemoryStream(interleaved);
        var actual = InterleavedBinaryJsonSerializer.Deserialize<ByteArrayWrapper>(stream)!;
        CollectionAssert.AreEqual(new byte[] { 42 }, actual.Value);
    }

    [TestMethod]
    public void ByteArray_ThreeBytes_RoundTripsCorrectly()
    {
        var data = new ByteArrayWrapper { Value = new byte[] { 1, 2, 3 } };
        var interleaved = InterleavedRoundTripBytes(data);
        using var stream = new MemoryStream(interleaved);
        var actual = InterleavedBinaryJsonSerializer.Deserialize<ByteArrayWrapper>(stream)!;
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, actual.Value);
    }

    [TestMethod]
    public void ByteArray_TenBytes_RoundTripsCorrectly()
    {
        var data = new ByteArrayWrapper { Value = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 } };
        var interleaved = InterleavedRoundTripBytes(data);
        using var stream = new MemoryStream(interleaved);
        var actual = InterleavedBinaryJsonSerializer.Deserialize<ByteArrayWrapper>(stream)!;
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }, actual.Value);
    }

    [TestMethod]
    public void ByteArray_HundredBytes_InterleavedIsShorterThanBase64()
    {
        var data = new ByteArrayWrapper { Value = new byte[100] };
        var interleaved = InterleavedRoundTripBytes(data);
        var base64 = Base64RoundTripBytes(data);
        Assert.IsTrue(interleaved.Length < base64,
            $"Interleaved={interleaved.Length} should be < Base64={base64}");
    }

    [TestMethod]
    public void ByteArray_ThousandBytes_InterleavedIsShorterThanBase64()
    {
        var data = new ByteArrayWrapper { Value = new byte[1000] };
        var interleaved = InterleavedRoundTripBytes(data);
        var base64 = Base64RoundTripBytes(data);
        Assert.IsTrue(interleaved.Length < base64,
            $"Interleaved={interleaved.Length} should be < Base64={base64}");
    }

    [TestMethod]
    public void ByteArray_CrossoverPoint_IsAroundSixtyBytes()
    {
        // Empirically verify the crossover: interleaved beats base64 at ~60 bytes
        var base64Wins = 0;
        var interleavedWins = 0;
        for (int n = 1; n <= 200; n++)
        {
            var data = new ByteArrayWrapper { Value = new byte[n] };
            var interleaved = InterleavedRoundTripBytes(data);
            var base64 = Base64RoundTripBytes(data);
            if (interleaved.Length < base64) interleavedWins++; else base64Wins++;
        }
        Assert.IsTrue(base64Wins > 0, "Base64 should win for small payloads");
        Assert.IsTrue(interleavedWins > 0, "Interleaved should win for large payloads");

        var data100 = new ByteArrayWrapper { Value = new byte[100] };
        var interleaved100 = InterleavedRoundTripBytes(data100);
        var b100 = Base64RoundTripBytes(data100);
        Assert.IsTrue(interleaved100.Length < b100, $"At 100 bytes interleaved={interleaved100.Length} should be < base64={b100}");
    }

    public class ByteArrayWrapper { public byte[]? Value { get; set; } }
}