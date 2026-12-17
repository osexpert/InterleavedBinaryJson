﻿#if NET8_0_OR_GREATER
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
    public void Default_Serialize_ThrowsLikeStj()
    {
        // System.Text.Json throws InvalidOperationException for default(ImmutableArray<byte>);
        // we match that exactly — no deviation.
        Assert.ThrowsExactly<InvalidOperationException>(() =>
        {
            using var stream = new MemoryStream();
            BinaryJsonSerializer.Serialize(stream, new Holder());
        });
    }

    [TestMethod]
    public async Task Default_SerializeAsync_ThrowsLikeStj()
    {
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
        {
            using var stream = new MemoryStream();
            await BinaryJsonSerializer.SerializeAsync(stream, new Holder());
        });
    }

    [TestMethod]
    public void Default_Roundtrip_ThrowsLikeStj()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() =>
        {
            using var stream = new MemoryStream();
            BinaryJsonSerializer.Serialize(stream, new Holder());
        });
    }

    [TestMethod]
    public async Task Default_RoundtripAsync_ThrowsLikeStj()
    {
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(async () =>
        {
            using var stream = new MemoryStream();
            await BinaryJsonSerializer.SerializeAsync(stream, new Holder());
        });
    }

    [TestMethod]
    public void Default_AsRoot_ThrowsLikeStj()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() =>
        {
            using var stream = new MemoryStream();
            BinaryJsonSerializer.Serialize(stream, default(ImmutableArray<byte>));
        });
    }
}
#endif
