using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using InterleavedBinaryJson;

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class DefaultBinaryValueTests
{
    public sealed class ArraySegmentHolder
    {
        public ArraySegment<byte> Segment { get; set; }
    }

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
#endif
}
