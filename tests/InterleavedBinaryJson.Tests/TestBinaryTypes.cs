using System.Buffers;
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
        BinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = BinaryJsonSerializer.Deserialize<byte[]>(stream)!;
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 255, 0, 128 }, actual);
    }

    [TestMethod]
    public void Serialize_Deserialize_Dyn2_RoundTrip()
    {
        dynamic original = new byte[] { 1, 2, 3, 255, 0, 128 };
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = BinaryJsonSerializer.Deserialize<dynamic>(stream)!;
        Assert.Throws<Exception>(() => CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 255, 0, 128 }, actual));
    }

	static byte[] GetRandomBytes(int count)
	{
#if NET8_0_OR_GREATER
        return RandomNumberGenerator.GetBytes(count);
#elif NET48
		var bytes = new byte[count];
		var gen = RandomNumberGenerator.Create();
		gen.GetBytes(bytes, 0, count);
		return bytes;
#else
		var bytes = new byte[count];
		RandomNumberGenerator.Fill(bytes);
		return bytes;
#endif
	}

	[TestMethod]
    public void Serialize_Deserialize_Dyn_RoundTrip_moreThan100()
    {
		var org = GetRandomBytes(10000);
		dynamic original = org;
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        Assert.Throws<Exception>(() => BinaryJsonSerializer.Deserialize<dynamic>(stream)!);
    }

    [TestMethod]
    public void Serialize_Deserialize_Dyn3_RoundTrip_moreThan100()
    {
		var org = GetRandomBytes(50);
		dynamic original = org;// new byte[] { 42 };// org;
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
		//File.WriteAllBytes(@"d:\test.json", stream.ToArray());

        
        using var stream2 = new MemoryStream();
        JsonSerializer.Serialize(stream2, original);
        stream2.Position = 0;

        var res = BinaryJsonSerializer.Deserialize<byte[]>(stream)!;
        CollectionAssert.AreEqual(org, res);
    }

    [TestMethod]
    public void Serialize_Deserialize_ByteArray_RoundTrip()
    {
        var original = new ByteArrayWrapper { Value = new byte[] { 1, 2, 3, 255, 0, 128 } };
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = BinaryJsonSerializer.Deserialize<ByteArrayWrapper>(stream)!;
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 255, 0, 128 }, actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_EmptyByteArray_RoundTrip()
    {
        var original = new ByteArrayWrapper { Value = Array.Empty<byte>() };
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = BinaryJsonSerializer.Deserialize<ByteArrayWrapper>(stream)!;
        Assert.IsNotNull(actual.Value);
        Assert.AreEqual(0, actual.Value.Length);
    }

    [TestMethod]
    public void Serialize_Deserialize_NullByteArray_RoundTrip()
    {
        var original = new ByteArrayWrapper { Value = null! };
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = BinaryJsonSerializer.Deserialize<ByteArrayWrapper>(stream)!;
        Assert.IsNull(actual.Value);
    }

    [TestMethod]
    public void Serialize_Deserialize_MemoryByte_RoundTrip()
    {
        var original = new MemoryByteWrapper { Value = new Memory<byte>(new byte[] { 10, 20, 30 }) };
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = BinaryJsonSerializer.Deserialize<MemoryByteWrapper>(stream)!;
        CollectionAssert.AreEqual(new byte[] { 10, 20, 30 }, actual.Value.ToArray());
    }

    [TestMethod]
    public void Serialize_Deserialize_ReadOnlyMemoryByte_RoundTrip()
    {
        var original = new ReadOnlyMemoryByteWrapper { Value = new ReadOnlyMemory<byte>(new byte[] { 40, 50, 60 }) };
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = BinaryJsonSerializer.Deserialize<ReadOnlyMemoryByteWrapper>(stream)!;
        CollectionAssert.AreEqual(new byte[] { 40, 50, 60 }, actual.Value.ToArray());
    }

	[TestMethod]
	public void Serialize_Deserialize_ReadOnlyMemoryEmpty_RoundTrip()
	{
		var original = new ReadOnlyMemoryByteWrapper { Value = new ReadOnlyMemory<byte>(new byte[] { 40, 50, 60 }) };
		using var stream = new MemoryStream();
		BinaryJsonSerializer.Serialize(stream, original);
		stream.Position = 0;
		var actual = BinaryJsonSerializer.Deserialize<ReadOnlyMemoryByteWrapper>(stream)!;
		CollectionAssert.AreEqual(new byte[] { 40, 50, 60 }, actual.Value.ToArray());
	}

#if !NET48      
	[TestMethod]
    public void Serialize_Deserialize_ArraySegmentByte_RoundTrip()
    {
        var original = new ArraySegmentByteWrapper { Value = ArraySegment<byte>.Empty };
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = BinaryJsonSerializer.Deserialize<ArraySegmentByteWrapper>(stream)!;
		CollectionAssert.AreEqual(new byte[] { }, actual.Value.ToArray());
	}
#endif

	[TestMethod]
	public void Serialize_Deserialize_ArraySegmentByteDef_RoundTrip()
	{
		var original = new ArraySegmentByteWrapper { Value = default(ArraySegment<byte>) };
		using var stream = new MemoryStream();
		BinaryJsonSerializer.Serialize(stream, original);
		stream.Position = 0;
		var actual = BinaryJsonSerializer.Deserialize<ArraySegmentByteWrapper>(stream)!;
		CollectionAssert.AreEqual(new byte[] { }, actual.Value.ToArray());
	}

	[TestMethod]
	public void Serialize_Deserialize_ReadOnlySeq_RoundTrip()
	{
		var original = new ReadOnlySeqWrapper { Value = default(ReadOnlySequence<byte>) };
		using var stream = new MemoryStream();
		BinaryJsonSerializer.Serialize(stream, original);
		stream.Position = 0;
		var actual = BinaryJsonSerializer.Deserialize<ReadOnlySeqWrapper>(stream)!;
		CollectionAssert.AreEqual(new byte[] { }, actual.Value.ToArray());
	}


	[TestMethod]
	public void Serialize_Deserialize_ReadOnlySeq2_RoundTrip()
	{
		var original = new ReadOnlySeqWrapper { Value = ReadOnlySequence<byte>.Empty };
		using var stream = new MemoryStream();
		BinaryJsonSerializer.Serialize(stream, original);
		stream.Position = 0;
		var actual = BinaryJsonSerializer.Deserialize<ReadOnlySeqWrapper>(stream)!;
		Assert.IsTrue(actual.Value.IsEmpty);
		Assert.IsTrue(actual.Value.IsSingleSegment);
		CollectionAssert.AreEqual(new byte[] { }, actual.Value.ToArray());
	}

	[TestMethod]
    public void Serialize_Deserialize_BinaryData_RoundTrip()
    {
        var original = new BinaryDataWrapper { Value = BinaryData.FromBytes(new byte[] { 100, 110, 120 }) };
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = BinaryJsonSerializer.Deserialize<BinaryDataWrapper>(stream)!;
        CollectionAssert.AreEqual(new byte[] { 100, 110, 120 }, actual.Value.ToArray());
    }

    [TestMethod]
    public void Serialize_Deserialize_TopLevelByteArray_RoundTrip()
    {
        byte[] original = [9, 8, 7];
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, original);
        stream.Position = 0;
        var actual = BinaryJsonSerializer.Deserialize<byte[]>(stream);
        CollectionAssert.AreEqual(original, actual);
    }

    public class ByteArrayWrapper { public byte[]? Value { get; set; } }
    public class MemoryByteWrapper { public Memory<byte> Value { get; set; } = new(); }
    public class ReadOnlyMemoryByteWrapper { public ReadOnlyMemory<byte> Value { get; set; } = new(); }
    public class ArraySegmentByteWrapper { public ArraySegment<byte> Value { get; set; } = new(new byte[0]); }
    public class BinaryDataWrapper { public BinaryData Value { get; set; } = BinaryData.FromBytes(Array.Empty<byte>()); }

	public class ReadOnlySeqWrapper { public ReadOnlySequence<byte> Value { get; set; } }

}