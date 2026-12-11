using System.Text.Json;

namespace InterleavedBinaryJson;

internal sealed class ArraySegmentByteConverter : BinaryConverter<ArraySegment<byte>>
{
    protected override ReadOnlySpan<byte> GetBytes(ArraySegment<byte> value) => value.AsSpan();
    protected override ArraySegment<byte> FromBytes(byte[] bytes) => new(bytes);
}