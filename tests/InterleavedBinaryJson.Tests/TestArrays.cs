using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InterleavedBinaryJson;

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class TestArrays
{
    [TestMethod]
    public void Serialize_Deserialize_IntArray_RoundTrip()
    {
        var original = new IntArrayWrapper { Value = new[] { 1, 2, 3, 4, 5 } };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<IntArrayWrapper>(stream)!;
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_EmptyIntArray_RoundTrip()
    {
        var original = new IntArrayWrapper { Value = Array.Empty<int>() };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<IntArrayWrapper>(stream)!;
        Assert.IsNotNull(actual.Value);
        Assert.AreEqual(0, actual.Value.Length);
    }

    [TestMethod]
    public void Serialize_Deserialize_NullIntArray_RoundTrip()
    {
        var original = new IntArrayWrapper { Value = null! };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<IntArrayWrapper>(stream)!;
        Assert.IsNull(actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_StringArray_RoundTrip()
    {
        var original = new StringArrayWrapper { Value = new[] { "a", "b", "c" } };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<StringArrayWrapper>(stream)!;
        CollectionAssert.AreEqual(new[] { "a", "b", "c" }, actual.Value);
    }

    public class IntArrayWrapper { public int[]? Value { get; set; } }
    public class StringArrayWrapper { public string[]? Value { get; set; } }
}