using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InterleavedBinaryJson;

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class TestLongDouble
{
    [TestMethod]
    public void Serialize_Deserialize_Long_RoundTrip()
    {
        var original = new LongWrapper { Value = long.MaxValue };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<LongWrapper>(stream)!;
        Assert.AreEqual(long.MaxValue, actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_LongMin_RoundTrip()
    {
        var original = new LongWrapper { Value = long.MinValue };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<LongWrapper>(stream)!;
        Assert.AreEqual(long.MinValue, actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_ZeroLong_RoundTrip()
    {
        var original = new LongWrapper { Value = 0L };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<LongWrapper>(stream)!;
        Assert.AreEqual(0L, actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_Double_RoundTrip()
    {
        var original = new DoubleWrapper { Value = 3.14159265358979 };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<DoubleWrapper>(stream)!;
        Assert.AreEqual(3.14159265358979, actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_NegativeDouble_RoundTrip()
    {
        var original = new DoubleWrapper { Value = -2.718281828459045 };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<DoubleWrapper>(stream)!;
        Assert.AreEqual(-2.718281828459045, actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_ZeroDouble_RoundTrip()
    {
        var original = new DoubleWrapper { Value = 0.0 };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<DoubleWrapper>(stream)!;
        Assert.AreEqual(0.0, actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_DoubleMax_RoundTrip()
    {
        var original = new DoubleWrapper { Value = double.MaxValue };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<DoubleWrapper>(stream)!;
        Assert.AreEqual(double.MaxValue, actual.Value);
    }

    public class LongWrapper { public long Value { get; set; } }
    public class DoubleWrapper { public double Value { get; set; } }
}