using System.Text.Json;

namespace InterleavedBinaryJson;

internal sealed class MemoryByteConverter : BinaryConverter<Memory<byte>>
{
    protected override ReadOnlySpan<byte> GetBytes(Memory<byte> value) => value.Span;
    protected override Memory<byte> FromBytes(byte[] bytes) => bytes;
}