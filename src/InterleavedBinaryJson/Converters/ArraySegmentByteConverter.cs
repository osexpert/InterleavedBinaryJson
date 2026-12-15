using System.Text.Json;

namespace InterleavedBinaryJson.Converters;

internal sealed class ArraySegmentByteConverter : BinaryConverter<ArraySegment<byte>>
{
    protected override ReadOnlyMemory<byte> GetBytes(ArraySegment<byte> value) => value.AsMemory();
    protected override ArraySegment<byte> FromBytes(byte[] bytes) => new(bytes);
}