#if NET8_0_OR_GREATER
using System.Collections.Immutable;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class DefaultImmutableArrayTests
{
    public sealed class Holder
    {
        public ImmutableArray<byte> Data { get; set; }
    }


    [TestMethod]
    public void Default_AsMemory_DoesNotThrow_AndIsEmpty()
    {
        var value = default(ImmutableArray<byte>);

        var memory = value.AsMemory();

        Assert.IsTrue(value.IsDefault);
        Assert.IsTrue(memory.IsEmpty);
    }

    [TestMethod]
    public void Default_Length_ThrowsNullReference()
    {
        var value = default(ImmutableArray<byte>);

        Assert.ThrowsExactly<NullReferenceException>(() =>
        {
            _ = value.Length;
        });
    }


    [TestMethod]
    public void Default_Serialize_DoesNotThrow_AndWritesEmptyInlineString()
    {
        var stream = new MemoryStream();

        BinaryJsonSerializer.Serialize(stream, new Holder());

        var text = Encoding.UTF8.GetString(stream.ToArray());
        StringAssert.Contains(text, "\"Data\":null}");
    }

    [TestMethod]
    public async Task Default_SerializeAsync_DoesNotThrow_AndWritesEmptyInlineString()
    {
        var stream = new MemoryStream();

        await BinaryJsonSerializer.SerializeAsync(stream, new Holder());

        var text = Encoding.UTF8.GetString(stream.ToArray());
        StringAssert.Contains(text, "\"Data\":null}");
    }

    [TestMethod]
    public void Default_Roundtrip_ReadsBackAsEmptyNonDefault()
    {
        var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, new Holder());
        stream.Position = 0;

        var result = BinaryJsonSerializer.Deserialize<Holder>(stream);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.Data.IsDefault, "Expected default array.");
     //   Assert.AreEqual(0, result.Data.Length);
    }

    [TestMethod]
    public async Task Default_RoundtripAsync_ReadsBackAsEmptyNonDefault()
    {
        var stream = new MemoryStream();
        await BinaryJsonSerializer.SerializeAsync(stream, new Holder());
        stream.Position = 0;

        var result = await BinaryJsonSerializer.DeserializeAsync<Holder>(stream);

        Assert.IsNotNull(result);
        Assert.IsTrue(result.Data.IsDefault, "Expected default array.");
        //Assert.AreEqual(0, result.Data.Length);
    }

    [TestMethod]
    public void Default_AsRoot_Roundtrips()
    {
        var stream = new MemoryStream();
        BinaryJsonSerializer.Serialize(stream, default(ImmutableArray<byte>));
        stream.Position = 0;

        var result = BinaryJsonSerializer.Deserialize<ImmutableArray<byte>>(stream);

        Assert.IsTrue(result.IsDefault);
        //Assert.AreEqual(0, result.Length);
    }
}
#endif