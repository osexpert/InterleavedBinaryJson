using System.Text.Json;

namespace InterleavedBinaryJson;

internal sealed class ReadOnlyMemoryByteConverter : BinaryConverter<ReadOnlyMemory<byte>>
{
    protected override ReadOnlySpan<byte> GetBytes(ReadOnlyMemory<byte> value) => value.Span;
    protected override ReadOnlyMemory<byte> FromBytes(byte[] bytes) => bytes;
}