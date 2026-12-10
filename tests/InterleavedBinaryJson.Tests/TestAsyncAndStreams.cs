using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InterleavedBinaryJson;

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class TestAsyncAndStreams
{
    [TestMethod]
    public async Task SupportsAsyncDeserialization()
    {
        var original = new TestPayload { Name = "async", Bytes = [3, 1, 4, 1, 5] };
        using var stream = new MemoryStream();
        InterleavedJsonSerializer.Serialize(stream, original);
        stream.Position = 0;

        var actual = await InterleavedJsonSerializer.DeserializeAsync<TestPayload>(stream);

        Assert.AreEqual(original.Name, actual!.Name);
        CollectionAssert.AreEqual(original.Bytes, actual.Bytes);
    }

    [TestMethod]
    public void CanSerializeRootBinaryValue()
    {
        byte[] original = [9, 8, 7];
        using var stream = new MemoryStream();
        InterleavedJsonSerializer.Serialize(stream, original);
        stream.Position = 0;

        var actual = InterleavedJsonSerializer.Deserialize<byte[]>(stream);
        CollectionAssert.AreEqual(original, actual);
    }

    [TestMethod]
    public void NullBytesRemainNullAndEmptyArrayGetsInlineBase64()
    {
        var original = new NullablePayload
        {
            NullBytes = null,
            EmptyBytes = []
        };

        using var stream = new MemoryStream();
        InterleavedJsonSerializer.Serialize(stream, original);

        var wire = stream.ToArray();
        var json = ExtractJson(wire);

        StringAssert.Contains(json, "\"NullBytes\":null");
        // Empty array (0 bytes < 100) is serialized as inline Base64, not $binary
        StringAssert.Contains(json, "\"EmptyBytes\":\"\"");

        stream.Position = 0;
        var actual = InterleavedJsonSerializer.Deserialize<NullablePayload>(stream)!;

        Assert.IsNull(actual.NullBytes);
        Assert.IsNotNull(actual.EmptyBytes);
        Assert.AreEqual(0, actual.EmptyBytes.Length);
    }

    [TestMethod]
    public void EmptyArray_GetsInlineBase64_NotBinarySegment()
    {
        var original = new NullablePayload
        {
            NullBytes = null,
            EmptyBytes = []
        };

        using var stream = new MemoryStream();
        InterleavedJsonSerializer.Serialize(stream, original);

        var wire = stream.ToArray();
        var json = ExtractJson(wire);
        Assert.IsFalse(json.Contains("$binary"),
            "Empty array should not produce a $binary segment");
    }

    [TestMethod]
    public void LargeByteArray_GetsBinarySegment()
    {
        var large = new byte[100]; // >= 100 bytes threshold
        var original = new NullablePayload
        {
            NullBytes = null,
            EmptyBytes = large
        };

        using var stream = new MemoryStream();
        InterleavedJsonSerializer.Serialize(stream, original);

        var wire = stream.ToArray();
        var json = ExtractJson(wire);
        StringAssert.Contains(json, "$binary",
            "Large array should produce a $binary segment");

        stream.Position = 0;
        var actual = InterleavedJsonSerializer.Deserialize<NullablePayload>(stream)!;
        Assert.IsNotNull(actual.EmptyBytes);
        Assert.AreEqual(100, actual.EmptyBytes.Length);
    }

    [TestMethod]
    public void SmallRepeatedArray_GetsInlineBase64_NotBinarySegment()
    {
        var shared = new byte[] { 1, 2, 3 }; // 3 bytes < 100
        var original = new RepeatedPayload { First = shared, Second = shared };

        using var stream = new MemoryStream();
        InterleavedJsonSerializer.Serialize(stream, original);

        var json = ExtractJson(stream.ToArray());
        Assert.IsFalse(json.Contains("$binary"),
            "Small arrays should not produce $binary segments");

        stream.Position = 0;
        var actual = InterleavedJsonSerializer.Deserialize<RepeatedPayload>(stream)!;

        CollectionAssert.AreEqual(shared, actual.First);
        CollectionAssert.AreEqual(shared, actual.Second);
        Assert.AreNotSame(actual.First, actual.Second);
    }

    [TestMethod]
    public void LargeRepeatedArray_GetsDistinctBinarySegmentIds()
    {
        var shared = new byte[100]; // >= 100 bytes threshold
        var original = new RepeatedPayload { First = shared, Second = shared };

        using var stream = new MemoryStream();
        InterleavedJsonSerializer.Serialize(stream, original);

        var json = ExtractJson(stream.ToArray());
        StringAssert.Contains(json, "$binary",
            "Large arrays should produce $binary segments");

        stream.Position = 0;
        var actual = InterleavedJsonSerializer.Deserialize<RepeatedPayload>(stream)!;

        CollectionAssert.AreEqual(shared, actual.First);
        CollectionAssert.AreEqual(shared, actual.Second);
        Assert.AreNotSame(actual.First, actual.Second);
    }

    private static string ExtractJson(byte[] wire)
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

        return System.Text.Encoding.UTF8.GetString(output.ToArray());
    }

    private static int ReadInt32(Stream stream)
    {
        Span<byte> bytes = stackalloc byte[4];
        stream.ReadExactly(bytes);
        return System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes);
    }

    private static long ReadInt64(Stream stream)
    {
        Span<byte> bytes = stackalloc byte[8];
        stream.ReadExactly(bytes);
        return System.Buffers.Binary.BinaryPrimitives.ReadInt64BigEndian(bytes);
    }

    private sealed class TestPayload
    {
        public string? Name { get; set; }
        public byte[] Bytes { get; set; } = [];
    }

    private sealed class NullablePayload
    {
        public byte[]? NullBytes { get; set; }
        public byte[]? EmptyBytes { get; set; }
    }

    private sealed class RepeatedPayload
    {
        public byte[] First { get; set; } = [];
        public byte[] Second { get; set; } = [];
    }
}