using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InterleavedBinaryJson;

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class TestBoolDecimalString
{
    [TestMethod]
    public void Serialize_Deserialize_BoolTrue_RoundTrip()
    {
        var original = new BoolWrapper { Value = true };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<BoolWrapper>(stream)!;
        Assert.IsTrue(actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_BoolFalse_RoundTrip()
    {
        var original = new BoolWrapper { Value = false };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<BoolWrapper>(stream)!;
        Assert.IsFalse(actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_Decimal_RoundTrip()
    {
        var original = new DecimalWrapper { Value = 123.45m };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<DecimalWrapper>(stream)!;
        Assert.AreEqual(123.45m, actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_DecimalMax_RoundTrip()
    {
        var original = new DecimalWrapper { Value = decimal.MaxValue };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<DecimalWrapper>(stream)!;
        Assert.AreEqual(decimal.MaxValue, actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_String_RoundTrip()
    {
        var original = new StringWrapper { Value = "hello world" };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<StringWrapper>(stream)!;
        Assert.AreEqual("hello world", actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_EmptyString_RoundTrip()
    {
        var original = new StringWrapper { Value = "" };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<StringWrapper>(stream)!;
        Assert.AreEqual("", actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_NullString_RoundTrip()
    {
        var original = new StringWrapper { Value = null! };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<StringWrapper>(stream)!;
        Assert.IsNull(actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_UnicodeString_RoundTrip()
    {
        var original = new StringWrapper { Value = "こんにちは 🎉 日本語" };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<StringWrapper>(stream)!;
        Assert.AreEqual("こんにちは 🎉 日本語", actual.Value);
    }

    public class BoolWrapper { public bool Value { get; set; } }
    public class DecimalWrapper { public decimal Value { get; set; } }
    public class StringWrapper { public string? Value { get; set; } }
}