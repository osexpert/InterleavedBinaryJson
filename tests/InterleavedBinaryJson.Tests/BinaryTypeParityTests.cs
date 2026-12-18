using System;
using System.Buffers;
using System.IO;
using System.Text;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InterleavedBinaryJson;

#if NET8_0_OR_GREATER
using System.Collections.Immutable;
#endif

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class BinaryTypeParityTests
{
    public sealed class ByteArrayHolder { public byte[]? Data { get; set; } }
    public sealed class MemoryHolder { public Memory<byte> Data { get; set; } }
    public sealed class ReadOnlyMemoryHolder { public ReadOnlyMemory<byte> Data { get; set; } }
    public sealed class BinaryDataHolder { public BinaryData? Data { get; set; } }
    public sealed class ArraySegmentHolder { public ArraySegment<byte> Data { get; set; } }
    public sealed class ReadOnlySequenceHolder { public ReadOnlySequence<byte> Data { get; set; } }

#if NET8_0_OR_GREATER
    public sealed class ImmutableArrayHolder { public ImmutableArray<byte> Data { get; set; } }
#endif

    private static byte[] SerializeBstj<T>(T value)
    {
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, value);
        return stream.ToArray();
    }

    private static T DeserializeBstj<T>(byte[] wire)
    {
        using var stream = new MemoryStream(wire);
        return BinaryJsonSerializer.Deserialize<T>(stream)!;
    }

    private static byte[] SerializeStj<T>(T value, JsonSerializerOptions? options = null)
    {
        using var stream = new MemoryStream();
        JsonSerializer.Serialize(stream, value, options);
        return stream.ToArray();
    }

    private static T DeserializeStj<T>(byte[] wire, JsonSerializerOptions? options = null)
    {
        using var stream = new MemoryStream(wire);
        return JsonSerializer.Deserialize<T>(stream, options)!;
    }

    [TestMethod]
    public void ByteArray_Null_SerializesLikeStj()
    {
        var stjJson = SerializeStj(new ByteArrayHolder { Data = null });
        StringAssert.Contains(Encoding.UTF8.GetString(stjJson), "\"Data\":null");
        var bstjWire = SerializeBstj(new ByteArrayHolder { Data = null });
        StringAssert.Contains(Encoding.UTF8.GetString(bstjWire), "\"Data\":null");

		var stjResult = DeserializeStj<ByteArrayHolder>(stjJson);
		Assert.IsNull(stjResult.Data);
		var bstjResult = DeserializeBstj<ByteArrayHolder>(bstjWire);
		Assert.IsNull(bstjResult.Data);
	}

    [TestMethod]
    public void ByteArray_Null_DeserializesLikeStj()
    {
        var stjJson = SerializeStj(new ByteArrayHolder { Data = null });
		StringAssert.Contains(Encoding.UTF8.GetString(stjJson), "\"Data\":null");
		var bstjJson = SerializeBstj(new ByteArrayHolder { Data = null });
		StringAssert.Contains(Encoding.UTF8.GetString(bstjJson), "\"Data\":null");

		var stjResult = DeserializeStj<ByteArrayHolder>(stjJson);
		var bstjResult = DeserializeBstj<ByteArrayHolder>(bstjJson);

		Assert.IsNull(stjResult.Data);
        Assert.IsNull(bstjResult.Data);
    }

    [TestMethod]
    public void ByteArray_Empty_RoundtripsLikeStj()
    {
        var data = Array.Empty<byte>();

		var stjJson = SerializeStj(new ByteArrayHolder { Data = data });
		StringAssert.Contains(Encoding.UTF8.GetString(stjJson), "\"Data\":\"\"");
		var bstjWire = SerializeBstj(new ByteArrayHolder { Data = data });
		StringAssert.Contains(Encoding.UTF8.GetString(bstjWire), "\"Data\":\"\"");

		var stjResult = DeserializeStj<ByteArrayHolder>(stjJson);
		Assert.IsNotNull(stjResult.Data);
		Assert.AreEqual(0, stjResult.Data.Length);
		var bstjResult = DeserializeBstj<ByteArrayHolder>(bstjWire);
		Assert.IsNotNull(bstjResult.Data);
		Assert.AreEqual(0, bstjResult.Data.Length);
	}

    [TestMethod]
    public void ByteArray_WithData_RoundtripsLikeStj()
    {
        var data = new byte[] { 1, 2, 3, 255, 0, 128 };
        var stjJson = SerializeStj(new ByteArrayHolder { Data = data });
		var bstjJson = SerializeBstj(new ByteArrayHolder { Data = data });

		var stjResult = DeserializeStj<ByteArrayHolder>(stjJson);
        CollectionAssert.AreEqual(data, stjResult.Data!);
        var bstjResult = DeserializeBstj<ByteArrayHolder>(bstjJson);
        CollectionAssert.AreEqual(data, bstjResult.Data!);
    }

    [TestMethod]
    public void Memory_Default_SerializesLikeStj()
    {
        var stjJson = SerializeStj(new MemoryHolder { Data = default });
        StringAssert.Contains(Encoding.UTF8.GetString(stjJson), "\"Data\":\"\"");
        var bstjWire = SerializeBstj(new MemoryHolder { Data = default });
        StringAssert.Contains(Encoding.UTF8.GetString(bstjWire), "\"Data\":\"\"");

		var stjResult = DeserializeStj<MemoryHolder>(stjJson);
		Assert.IsTrue(stjResult.Data.IsEmpty);
		var bstjResult = DeserializeBstj<MemoryHolder>(bstjWire);
		Assert.IsTrue(bstjResult.Data.IsEmpty);
	}


    [TestMethod]
    public void Memory_WithData_RoundtripsLikeStj()
    {
        var data = new Memory<byte>(new byte[] { 10, 20, 30 });
        var stjJson = SerializeStj(new MemoryHolder { Data = data });
		var bstjJson = SerializeBstj(new MemoryHolder { Data = data });

		var stjResult = DeserializeStj<MemoryHolder>(stjJson);
		var bstjResult = DeserializeBstj<MemoryHolder>(bstjJson);
		
		CollectionAssert.AreEqual(data.ToArray(), stjResult.Data.ToArray());
        
        CollectionAssert.AreEqual(data.ToArray(), bstjResult.Data.ToArray());
    }

    [TestMethod]
    public void ReadOnlyMemory_Default_SerializesLikeStj()
    {
        var stjJson = SerializeStj(new ReadOnlyMemoryHolder { Data = default });
        StringAssert.Contains(Encoding.UTF8.GetString(stjJson), "\"Data\":\"\"");
        var bstjWire = SerializeBstj(new ReadOnlyMemoryHolder { Data = default });
        StringAssert.Contains(Encoding.UTF8.GetString(bstjWire), "\"Data\":\"\"");
    }

    [TestMethod]
    public void ReadOnlyMemory_Default_DeserializesLikeStj()
    {
        var stjWire = SerializeStj(new ReadOnlyMemoryHolder { Data = default });
		var bstjWire = SerializeBstj(new ReadOnlyMemoryHolder { Data = default });
		
		var stjResult = DeserializeStj<ReadOnlyMemoryHolder>(stjWire);
        Assert.IsTrue(stjResult.Data.IsEmpty);
        var bstjResult = DeserializeBstj<ReadOnlyMemoryHolder>(bstjWire);
        Assert.IsTrue(bstjResult.Data.IsEmpty);
    }

    [TestMethod]
    public void BinaryData_Null_SerializesLikeStj()
    {
        var stjJson = SerializeStj(new BinaryDataHolder { Data = null });
        StringAssert.Contains(Encoding.UTF8.GetString(stjJson), "\"Data\":null");
        var bstjWire = SerializeBstj(new BinaryDataHolder { Data = null });
        StringAssert.Contains(Encoding.UTF8.GetString(bstjWire), "\"Data\":null");
    }

    //[TestMethod]
    //public void BinaryData_Null_DeserializesLikeStj()
    //{
    //    var stjJson = SerializeStj(new BinaryDataHolder { Data = null });
    //    var stjResult = DeserializeStj<BinaryDataHolder>(stjJson);
    //    Assert.IsNull(stjResult.Data);
    //    var bstjResult = DeserializeBstj<BinaryDataHolder>(stjJson);
    //    Assert.IsNull(bstjResult.Data);
    //}

    [TestMethod]
    public void ArraySegment_Default_ThrowsLikeStj()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => SerializeStj(new ArraySegmentHolder { Data = default }));
        Assert.ThrowsExactly<InvalidOperationException>(() => SerializeBstj(new ArraySegmentHolder { Data = default }));
    }

#if NET8_0_OR_GREATER
    [TestMethod]
    public void ImmutableArray_Default_ThrowsLikeStj()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => SerializeStj(new ImmutableArrayHolder { Data = default }));
        Assert.ThrowsExactly<InvalidOperationException>(() => SerializeBstj(new ImmutableArrayHolder { Data = default }));
    }

    [TestMethod]
    public void ImmutableArray_Empty_SerializesAsJsonNumberArrayInStj()
    {
        var stjWire = SerializeStj(new ImmutableArrayHolder { Data = ImmutableArray<byte>.Empty });
		var bstjWire = SerializeBstj(new ImmutableArrayHolder { Data = ImmutableArray<byte>.Empty });
		StringAssert.Contains(Encoding.UTF8.GetString(stjWire), "\"Data\":[]");
		StringAssert.Contains(Encoding.UTF8.GetString(bstjWire), "\"Data\":[]");
	}

    [TestMethod]
    public void ImmutableArray_WithData_RoundtripsInBstj()
    {
        var data = ImmutableArray.Create<byte>(1, 2, 3);
        var bstjWire = SerializeBstj(new ImmutableArrayHolder { Data = data });
		var stjWire = SerializeStj(new ImmutableArrayHolder { Data = data });

		StringAssert.Contains(Encoding.UTF8.GetString(stjWire), "[1,2,3]"); // not base64!!!
		StringAssert.Contains(Encoding.UTF8.GetString(bstjWire), "[1,2,3]");

		var bstjResult = DeserializeBstj<ImmutableArrayHolder>(bstjWire);
        CollectionAssert.AreEqual(data.ToArray(), bstjResult.Data.ToArray());

		var stjResult = DeserializeStj<ImmutableArrayHolder>(stjWire);
		CollectionAssert.AreEqual(data.ToArray(), stjResult.Data.ToArray());
	}


#endif

	[TestMethod]
	public void ImmutableArraySegment_WithData_RoundtripsInBstj()
	{
		var data = new byte[] { 1, 2, 3 };
		var bstjWire = SerializeBstj(new ArraySegmentHolder { Data = new ArraySegment<byte>(data) });
		var stjWire = SerializeStj(new ArraySegmentHolder { Data = new ArraySegment<byte>(data) });

		StringAssert.Contains(Encoding.UTF8.GetString(stjWire), "[1,2,3]"); // not base64!!!
		StringAssert.Contains(Encoding.UTF8.GetString(bstjWire), "[1,2,3]");

		var bstjResult = DeserializeBstj<ArraySegmentHolder>(bstjWire);
		CollectionAssert.AreEqual(data.ToArray(), bstjResult.Data.ToArray());

		// STJ only suppoer serialize, not deser
		Assert.Throws<NotSupportedException>(() =>
		{
			var stjResult = DeserializeStj<ArraySegmentHolder>(stjWire);
			CollectionAssert.AreEqual(data.ToArray(), stjResult.Data.ToArray());
		});
	}


	[TestMethod]
    public void ReadOnlySequence_Default_ThrowsLikeStj()
    {
#if NET48
		var res = SerializeStj(new ReadOnlySequenceHolder { Data = default });
		Assert.AreEqual(Encoding.UTF8.GetString(res), "{\"Data\":{\"Length\":0,\"IsEmpty\":true,\"IsSingleSegment\":true,\"First\":\"\",\"Start\":{},\"End\":{}}}");
#else
		Assert.ThrowsExactly<InvalidOperationException>(() => SerializeStj(new ReadOnlySequenceHolder { Data = default }));
#endif

		var bstjWire = SerializeBstj(new ReadOnlySequenceHolder { Data = default });
        StringAssert.Contains(Encoding.UTF8.GetString(bstjWire), "\"Data\":\"\"");
    }
}