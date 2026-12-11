using System;
using System.Text.Json;

namespace InterleavedBinaryJson.Tests;

public sealed class TestPayload
{
    public string? Name { get; set; }
    public byte[] Bytes { get; set; } = [];
    public Memory<byte> Mutable { get; set; }
    public ReadOnlyMemory<byte> ReadOnly { get; set; }
    public ArraySegment<byte> Segment { get; set; }
    public BinaryData Data { get; set; } = BinaryData.FromBytes([]);
}

public sealed class NullablePayload
{
    public byte[]? NullBytes { get; set; }
    public byte[]? EmptyBytes { get; set; }
}

public sealed class RepeatedPayload
{
    public byte[] First { get; set; } = [];
    public byte[] Second { get; set; } = [];
}