using System;
using System.IO;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InterleavedBinaryJson;

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class TestBinarySizeVsBase64Memory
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
    public void MemoryByte_Empty_RoundTripsCorrectly()
    {
        var data = new MemoryByteWrapper { Value = new Memory<byte>(Array.Empty<byte>()) };
        var interleaved = InterleavedRoundTripBytes(data);
        using var stream = new MemoryStream(interleaved);
        var actual = InterleavedBinaryJsonSerializer.Deserialize<MemoryByteWrapper>(stream)!;
        Assert.AreEqual(0, actual.Value.Length);
    }

    [TestMethod]
    public void MemoryByte_OneByte_RoundTripsCorrectly()
    {
        var data = new MemoryByteWrapper { Value = new Memory<byte>(new byte[] { 42 }) };
        var interleaved = InterleavedRoundTripBytes(data);
        using var stream = new MemoryStream(interleaved);
        var actual = InterleavedBinaryJsonSerializer.Deserialize<MemoryByteWrapper>(stream)!;
        CollectionAssert.AreEqual(new byte[] { 42 }, actual.Value.ToArray());
    }

    [TestMethod]
    public void MemoryByte_HundredBytes_InterleavedIsShorterThanBase64()
    {
        var data = new MemoryByteWrapper { Value = new Memory<byte>(new byte[100]) };
        var interleaved = InterleavedRoundTripBytes(data);
        var base64 = Base64RoundTripBytes(data);
        Assert.IsTrue(interleaved.Length < base64,
            $"Interleaved={interleaved.Length} should be < Base64={base64}");
    }

    [TestMethod]
    public void MemoryByte_ThousandBytes_InterleavedIsShorterThanBase64()
    {
        var data = new MemoryByteWrapper { Value = new Memory<byte>(new byte[1000]) };
        var interleaved = InterleavedRoundTripBytes(data);
        var base64 = Base64RoundTripBytes(data);
        Assert.IsTrue(interleaved.Length < base64,
            $"Interleaved={interleaved.Length} should be < Base64={base64}");
    }

    public class MemoryByteWrapper { public Memory<byte> Value { get; set; } = new(); }
}