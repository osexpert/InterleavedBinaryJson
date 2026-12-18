using System;
using System.IO;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InterleavedBinaryJson;

#if !NET48
using System.Buffers;
#endif

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class DefaultBinaryValueTests
{
    public sealed class ArraySegmentHolder
    {
        public ArraySegment<byte> Segment { get; set; }
    }

#if !NET48
    public sealed class ReadOnlySequenceHolder
    {
        public ReadOnlySequence<byte> Data { get; set; }
    }
#endif

    // ---------- BinaryJsonSerializer parity with System.Text.Json ----------

    [TestMethod]
    public void Bjs_DefaultArraySegment_ThrowsWithClearMessage()
    {
        var ex = Assert.ThrowsExactly<InvalidOperationException>(() =>
        {
            using var stream = new MemoryStream();
            BinaryJsonSerializer.Serialize(stream, new ArraySegmentHolder { Segment = default });
        });
        StringAssert.Contains(ex.Message, "underlying array is null");
    }

#if !NET48
	[TestMethod]
    public void Bjs_EmptyArraySegment_RoundtripsAsEmpty()
    {
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, new ArraySegmentHolder { Segment = ArraySegment<byte>.Empty });
        stream.Position = 0;
        var result = BinaryJsonSerializer.Deserialize<ArraySegmentHolder>(stream)!;
        Assert.AreEqual(0, result.Segment.Count);
    }

	[TestMethod]
    public void Bjs_DefaultReadOnlySequence_SerializesAsEmptyBase64()
    {
        // default(ReadOnlySequence<byte>) should serialize as an empty inline Base64 string,
        // matching Memory<byte> / ReadOnlyMemory<byte> behavior.
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, new ReadOnlySequenceHolder { Data = default });

        var text = Encoding.UTF8.GetString(stream.ToArray());
        StringAssert.Contains(text, "\"Data\":\"\"");
    }

	[TestMethod]
    public void Bjs_DefaultReadOnlySequence_RoundtripsAsEmpty()
    {
        // Roundtrip of default(ReadOnlySequence<byte>) should yield an empty sequence.
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, new ReadOnlySequenceHolder { Data = default });
        stream.Position = 0;

        var result = BinaryJsonSerializer.Deserialize<ReadOnlySequenceHolder>(stream);
        Assert.IsNotNull(result);
        Assert.IsTrue(result.Data.IsEmpty);
    }

	[TestMethod]
    public void Bjs_ReadOnlySequence_WithData_Roundtrips()
    {
        // Non-empty ReadOnlySequence<byte> roundtrips correctly.
        var data = new ReadOnlySequence<byte>(new byte[] { 1, 2, 3 });
        using var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, new ReadOnlySequenceHolder { Data = data });
        stream.Position = 0;

        var result = BinaryJsonSerializer.Deserialize<ReadOnlySequenceHolder>(stream);
        Assert.IsNotNull(result);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, result.Data.ToArray());
    }
#endif
}
