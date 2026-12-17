using System.Text.Json;

namespace InterleavedBinaryJson.Converters;

internal sealed class ArraySegmentByteConverter : BinaryConverter<ArraySegment<byte>>
{
    // Same as System.Text.Json: a default ArraySegment<byte> (Array == null) cannot be serialized.
    protected override ReadOnlyMemory<byte> GetBytes(ArraySegment<byte> value) =>
        value.Array is null
            ? throw new InvalidOperationException("The underlying array is null.")
            : value.AsMemory();
    protected override ArraySegment<byte> FromBytes(byte[] bytes) => new(bytes);
}