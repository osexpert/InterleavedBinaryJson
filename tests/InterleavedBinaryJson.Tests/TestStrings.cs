using System;
using System.IO;
using System.Text;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InterleavedBinaryJson;

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class TestStrings
{
    private static byte[] SerializeToBytes<T>(T value, BinaryJsonSerializerOptions? binOptions = null)
    {
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, value, binOptions: binOptions);
        return stream.ToArray();
    }

    private static T? DeserializeFromBytes<T>(byte[] data, BinaryJsonSerializerOptions? binOptions = null)
    {
        using var stream = new MemoryStream(data);
        return BinaryJsonSerializer.Deserialize<T>(stream, binOptions: binOptions);
    }

    private static string GetWireText(byte[] data) => Encoding.UTF8.GetString(data);

    [TestMethod]
    public void SmallString_SerializesInline()
    {
        var original = "hello";
        var data = SerializeToBytes(original);
        var wire = GetWireText(data);

        Assert.Contains("\"hello\"", wire, wire);
        Assert.DoesNotContain("$bin", wire, wire);

        var result = DeserializeFromBytes<string>(data);
        Assert.AreEqual(original, result);
    }

    [TestMethod]
    public void LargeString_UsesBinarySegment()
    {
        var binOptions = new BinaryJsonSerializerOptions
        {
            BinaryStringSerialization = (s) => s.Length >= 10
        };
        var original = new string('x', 100);
        var data = SerializeToBytes(original, binOptions);
        var wire = GetWireText(data);

        Assert.Contains("{\"$bin\":1}", wire, wire);

        var result = DeserializeFromBytes<string>(data, binOptions);
        Assert.AreEqual(original, result);
    }

    [TestMethod]
    public void StringBelowThreshold_SerializesInline()
    {
        var binOptions = new BinaryJsonSerializerOptions
        {
			BinaryStringSerialization = (s) => s.Length >= 6
		};
        var original = "hello";
        var data = SerializeToBytes(original, binOptions);
        var wire = GetWireText(data);

        Assert.Contains("\"hello\"", wire, wire);
        Assert.DoesNotContain("$bin", wire, wire);

        var result = DeserializeFromBytes<string>(data, binOptions);
        Assert.AreEqual(original, result);
    }

    [TestMethod]
    public void StringAtThreshold_UsesBinarySegment()
    {
        var binOptions = new BinaryJsonSerializerOptions
        {
			BinaryStringSerialization = (s) => s.Length >= 5
		};
        var original = "hello";
        var data = SerializeToBytes(original, binOptions);
        var wire = GetWireText(data);

        Assert.Contains("{\"$bin\":1}", wire, wire);

        var result = DeserializeFromBytes<string>(data, binOptions);
        Assert.AreEqual(original, result);
    }

    [TestMethod]
    public void NullString_SerializesAsNull()
    {
        string? original = null;
        var data = SerializeToBytes(original);
        var wire = GetWireText(data);

        Assert.Contains("null", wire, wire);

        var result = DeserializeFromBytes<string?>(data);
        Assert.IsNull(result);
    }

    [TestMethod]
    public void EmptyString_SerializesInline()
    {
        var original = "";
        var data = SerializeToBytes(original);
        var wire = GetWireText(data);

        Assert.Contains("\"\"", wire, wire);
        Assert.DoesNotContain("$bin", wire, wire);

        var result = DeserializeFromBytes<string>(data);
        Assert.AreEqual(original, result);
    }

    [TestMethod]
    public void UnicodeString_RoundTrips()
    {
        var original = "åøæ 🎉 🚀";
        var data = SerializeToBytes(original);
        var result = DeserializeFromBytes<string>(data);
        Assert.AreEqual(original, result);
    }

    [TestMethod]
    public void StringInWrapperClass_RoundTrip()
    {
        var original = new StringWrapper { Name = "test value" };
        var data = SerializeToBytes(original);
        var result = DeserializeFromBytes<StringWrapper>(data);
        Assert.IsNotNull(result);
		Assert.AreEqual(original.Name, result.Name);
    }

    [TestMethod]
    public void NullStringInWrapperClass_RoundTrip()
    {
        var original = new StringWrapper { Name = null };
        var data = SerializeToBytes(original);
        var result = DeserializeFromBytes<StringWrapper>(data);
		Assert.IsNotNull(result);
		Assert.IsNull(result.Name);
    }

    [TestMethod]
    public async System.Threading.Tasks.Task SmallString_Async_RoundTrip()
    {
        var original = "async string";
        using var stream = new MemoryStream();
        await BinaryJsonSerializer.SerializeAsync(stream, original);
        stream.Position = 0;
        var result = await BinaryJsonSerializer.DeserializeAsync<string>(stream);
        Assert.AreEqual(original, result);
    }

    public class StringWrapper
    {
        public string? Name { get; set; }
    }
}
