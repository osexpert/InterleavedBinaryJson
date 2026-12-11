using System;
using System.IO;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InterleavedBinaryJson;

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class TestPrimitives
{
    [TestMethod]
    public void Serialize_Deserialize_Int_RoundTrip()
    {
        var original = new IntWrapper { Value = 42 };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<IntWrapper>(stream)!;
        Assert.AreEqual(42, actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_NegativeInt_RoundTrip()
    {
        var original = new IntWrapper { Value = -12345 };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<IntWrapper>(stream)!;
        Assert.AreEqual(-12345, actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_ZeroInt_RoundTrip()
    {
        var original = new IntWrapper { Value = 0 };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<IntWrapper>(stream)!;
        Assert.AreEqual(0, actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_IntMax_RoundTrip()
    {
        var original = new IntWrapper { Value = int.MaxValue };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<IntWrapper>(stream)!;
        Assert.AreEqual(int.MaxValue, actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_IntMin_RoundTrip()
    {
        var original = new IntWrapper { Value = int.MinValue };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<IntWrapper>(stream)!;
        Assert.AreEqual(int.MinValue, actual.Value);
    }

    public class IntWrapper { public int Value { get; set; } }
}