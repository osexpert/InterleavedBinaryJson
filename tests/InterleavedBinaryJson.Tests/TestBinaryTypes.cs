using InterleavedBinaryJson;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class TestBinaryTypes
{
    [TestMethod]
    public void Serialize_Deserialize_Dyn_RoundTrip()
    {
        dynamic original = new byte[] { 1, 2, 3, 255, 0, 128 };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<byte[]>(stream)!;
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 255, 0, 128 }, actual);
    }


    
    [TestMethod]
    public void Serialize_Deserialize_Dyn2_RoundTrip()
    {
        dynamic original = new byte[] { 1, 2, 3, 255, 0, 128 };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<dynamic>(stream)!;
        Assert.Throws<Exception>(() => CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 255, 0, 128 }, actual));
    }



    [TestMethod]
    public void Serialize_Deserialize_Dyn_RoundTrip_moreThan100()
    {
#if NET8_0_OR_GREATER
        var org = RandomNumberGenerator.GetBytes(123);
#else
		var org = new byte[123];
		RandomNumberGenerator.Fill(org);
#endif
		dynamic original = org;
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        Assert.Throws<Exception>(() => InterleavedBinaryJsonSerializer.Deserialize<dynamic>(stream)!);
    }

    [TestMethod]
    public void Serialize_Deserialize_Dyn3_RoundTrip_moreThan100()
    {
#if NET8_0_OR_GREATER
        var org = RandomNumberGenerator.GetBytes(50); // 49 = 74, 50 = 69
#else
		var org = new byte[60];
		RandomNumberGenerator.Fill(org);
#endif
		dynamic original = org;// new byte[] { 42 };// org;
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
		//File.WriteAllBytes(@"d:\test.json", stream.ToArray());

        
        using var stream2 = new MemoryStream();
        JsonSerializer.Serialize(stream2, original);
        stream2.Position = 0;

        var res = InterleavedBinaryJsonSerializer.Deserialize<byte[]>(stream)!;
        CollectionAssert.AreEqual(org, res);
    }

    [TestMethod]
    public void Serialize_Deserialize_ByteArray_RoundTrip()
    {
        var original = new ByteArrayWrapper { Value = new byte[] { 1, 2, 3, 255, 0, 128 } };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<ByteArrayWrapper>(stream)!;
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 255, 0, 128 }, actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_EmptyByteArray_RoundTrip()
    {
        var original = new ByteArrayWrapper { Value = Array.Empty<byte>() };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<ByteArrayWrapper>(stream)!;
        Assert.IsNotNull(actual.Value);
        Assert.AreEqual(0, actual.Value.Length);
    }

    [TestMethod]
    public void Serialize_Deserialize_NullByteArray_RoundTrip()
    {
        var original = new ByteArrayWrapper { Value = null! };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<ByteArrayWrapper>(stream)!;
        Assert.IsNull(actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_MemoryByte_RoundTrip()
    {
        var original = new MemoryByteWrapper { Value = new Memory<byte>(new byte[] { 10, 20, 30 }) };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<MemoryByteWrapper>(stream)!;
        CollectionAssert.AreEqual(new byte[] { 10, 20, 30 }, actual.Value.ToArray());
    }

    [TestMethod]
    public void Serialize_Deserialize_ReadOnlyMemoryByte_RoundTrip()
    {
        var original = new ReadOnlyMemoryByteWrapper { Value = new ReadOnlyMemory<byte>(new byte[] { 40, 50, 60 }) };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<ReadOnlyMemoryByteWrapper>(stream)!;
        CollectionAssert.AreEqual(new byte[] { 40, 50, 60 }, actual.Value.ToArray());
    }

    [TestMethod]
    public void Serialize_Deserialize_ArraySegmentByte_RoundTrip()
    {
        var original = new ArraySegmentByteWrapper { Value = new ArraySegment<byte>(new byte[] { 70, 80, 90 }) };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<ArraySegmentByteWrapper>(stream)!;
        CollectionAssert.AreEqual(new byte[] { 70, 80, 90 }, actual.Value.ToArray());
    }

    [TestMethod]
    public void Serialize_Deserialize_BinaryData_RoundTrip()
    {
        var original = new BinaryDataWrapper { Value = BinaryData.FromBytes(new byte[] { 100, 110, 120 }) };
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<BinaryDataWrapper>(stream)!;
        CollectionAssert.AreEqual(new byte[] { 100, 110, 120 }, actual.Value.ToArray());
    }

    [TestMethod]
    public void Serialize_Deserialize_TopLevelByteArray_RoundTrip()
    {
        byte[] original = [9, 8, 7];
        using var stream = new MemoryStream();
        InterleavedBinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = InterleavedBinaryJsonSerializer.Deserialize<byte[]>(stream);
        CollectionAssert.AreEqual(original, actual);
    }

    public class ByteArrayWrapper { public byte[]? Value { get; set; } }
    public class MemoryByteWrapper { public Memory<byte> Value { get; set; } = new(); }
    public class ReadOnlyMemoryByteWrapper { public ReadOnlyMemory<byte> Value { get; set; } = new(); }
    public class ArraySegmentByteWrapper { public ArraySegment<byte> Value { get; set; } = new(new byte[0]); }
    public class BinaryDataWrapper { public BinaryData Value { get; set; } = BinaryData.FromBytes(Array.Empty<byte>()); }
}