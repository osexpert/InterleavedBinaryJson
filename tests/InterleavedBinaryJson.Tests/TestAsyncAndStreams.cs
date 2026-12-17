using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InterleavedBinaryJson;

#if NET8_0_OR_GREATER
using System.Collections.Immutable;
#endif

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class TestAsyncAndStreams
{
#if !NET48
	[TestMethod]
    public async Task SupportsAsyncDeserialization()
    {
        var original = new TestPayload { Name = "async", Bytes = [3, 1, 4, 1, 5], Segment = ArraySegment<byte>.Empty, ImmArr = ImmutableArray.Create<byte>(3, 1, 4, 1, 5) };
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;

        var actual = await BinaryJsonSerializer.DeserializeAsync<TestPayload>(stream);

        Assert.AreEqual(original.Name, actual!.Name);
        CollectionAssert.AreEqual(original.Bytes, actual.Bytes);
    }
#endif

	[TestMethod]
    public void CanSerializeRootBinaryValue()
    {
        byte[] original = [9, 8, 7];
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;

        var actual = BinaryJsonSerializer.Deserialize<byte[]>(stream);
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
        BinaryJsonSerializer.Serialize(stream, original);

        var wire = stream.ToArray();
        var json = TestHelpers.ExtractJson(wire);

        StringAssert.Contains(json, "\"NullBytes\":null");
        // Empty array (0 bytes < 100) is serialized as inline Base64, not $binary
        StringAssert.Contains(json, "\"EmptyBytes\":\"\"");

        stream.Position = 0;
        var actual = BinaryJsonSerializer.Deserialize<NullablePayload>(stream)!;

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
        BinaryJsonSerializer.Serialize(stream, original);

        var wire = stream.ToArray();
        var json = TestHelpers.ExtractJson(wire);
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
        BinaryJsonSerializer.Serialize(stream, original);

        var wire = stream.ToArray();
        var json = TestHelpers.ExtractJson(wire);
        StringAssert.Contains(json, "$binary",
            "Large array should produce a $binary segment");

        stream.Position = 0;
        var actual = BinaryJsonSerializer.Deserialize<NullablePayload>(stream)!;
        Assert.IsNotNull(actual.EmptyBytes);
        Assert.AreEqual(100, actual.EmptyBytes.Length);
    }

    [TestMethod]
    public void SmallRepeatedArray_GetsInlineBase64_NotBinarySegment()
    {
        var shared = new byte[] { 1, 2, 3 }; // 3 bytes < 100
        var original = new RepeatedPayload { First = shared, Second = shared };

        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, original);

        var json = TestHelpers.ExtractJson(stream.ToArray());
        Assert.IsFalse(json.Contains("$binary"),
            "Small arrays should not produce $binary segments");

        stream.Position = 0;
        var actual = BinaryJsonSerializer.Deserialize<RepeatedPayload>(stream)!;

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
        BinaryJsonSerializer.Serialize(stream, original);

        var json = TestHelpers.ExtractJson(stream.ToArray());
        StringAssert.Contains(json, "$binary",
            "Large arrays should produce $binary segments");

        stream.Position = 0;
        var actual = BinaryJsonSerializer.Deserialize<RepeatedPayload>(stream)!;

        CollectionAssert.AreEqual(shared, actual.First);
        CollectionAssert.AreEqual(shared, actual.Second);
        Assert.AreNotSame(actual.First, actual.Second);
    }
}