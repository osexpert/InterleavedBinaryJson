using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InterleavedBinaryJson;

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class InterleavedJsonSerializerTests
{
    [TestMethod]
    public void RoundTripsAllSupportedBinaryTypes()
    {
        var original = new TestPayload
        {
            Name = "sample",
            Bytes = [0, 1, 2, 127, 128, 255],
            Mutable = new Memory<byte>([10, 20, 30]),
            ReadOnly = new ReadOnlyMemory<byte>([40, 50, 60]),
            Segment = new ArraySegment<byte>([70, 80, 90]),
            Data = BinaryData.FromBytes([100, 110, 120])
        };

        using var stream = new MemoryStream();
        InterleavedJsonSerializer.Serialize(stream, original);
        stream.Position = 0;

        var actual = InterleavedJsonSerializer.Deserialize<TestPayload>(stream)!;

        Assert.AreEqual(original.Name, actual.Name);
        CollectionAssert.AreEqual(original.Bytes, actual.Bytes);
        CollectionAssert.AreEqual(original.Mutable.ToArray(), actual.Mutable.ToArray());
        CollectionAssert.AreEqual(original.ReadOnly.ToArray(), actual.ReadOnly.ToArray());
        CollectionAssert.AreEqual(original.Segment.ToArray(), actual.Segment.ToArray());
        CollectionAssert.AreEqual(original.Data.ToArray(), actual.Data.ToArray());
    }

    [TestMethod]
    public void NullRemainsNullAndEmptyArrayGetsInlineBase64()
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

        Assert.IsTrue(json.Contains("\"NullBytes\":null", StringComparison.Ordinal));
        // Empty array (0 bytes < 100) is serialized as inline Base64, not $binary
        Assert.IsTrue(json.Contains("\"EmptyBytes\":\"\"", StringComparison.Ordinal));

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
        // Verify no $binary segment was written for the empty array
        var json = ExtractJson(wire);
        Assert.IsFalse(json.Contains("$binary", StringComparison.Ordinal),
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
        Assert.IsTrue(json.Contains("$binary", StringComparison.Ordinal),
            "Large array should produce a $binary segment");

        stream.Position = 0;
        var actual = InterleavedJsonSerializer.Deserialize<NullablePayload>(stream)!;
        Assert.IsNotNull(actual.EmptyBytes);
        Assert.AreEqual(100, actual.EmptyBytes.Length);
    }

    [TestMethod]
    public void SmallByteArray_GetsInlineBase64_NotBinarySegment()
    {
        var small = new byte[] { 1, 2, 3 }; // 3 bytes < 100
        var original = new RepeatedPayload { First = small, Second = small };

        using var stream = new MemoryStream();
        InterleavedJsonSerializer.Serialize(stream, original);

        var wire = stream.ToArray();
        var json = ExtractJson(wire);
        // Both small arrays use inline Base64, no $binary segments
        Assert.IsFalse(json.Contains("$binary", StringComparison.Ordinal),
            "Small arrays should not produce $binary segments");
        Assert.IsTrue(json.Contains("\"First\":\"AQID\"", StringComparison.Ordinal));
        Assert.IsTrue(json.Contains("\"Second\":\"AQID\"", StringComparison.Ordinal));

        stream.Position = 0;
        var actual = InterleavedJsonSerializer.Deserialize<RepeatedPayload>(stream)!;
        CollectionAssert.AreEqual(small, actual.First);
        CollectionAssert.AreEqual(small, actual.Second);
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
        Assert.IsTrue(json.Contains("$binary", StringComparison.Ordinal),
            "Large arrays should produce $binary segments");

        stream.Position = 0;
        var actual = InterleavedJsonSerializer.Deserialize<RepeatedPayload>(stream)!;
        CollectionAssert.AreEqual(shared, actual.First);
        CollectionAssert.AreEqual(shared, actual.Second);
        Assert.AreNotSame(actual.First, actual.Second);
    }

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

        return Encoding.UTF8.GetString(output.ToArray());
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
        public Memory<byte> Mutable { get; set; }
        public ReadOnlyMemory<byte> ReadOnly { get; set; }
        public ArraySegment<byte> Segment { get; set; }
        public BinaryData Data { get; set; } = BinaryData.FromBytes([]);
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
