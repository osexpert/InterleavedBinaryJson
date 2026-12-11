using System.Text.Json;

namespace InterleavedBinaryJson;

internal sealed class BinaryDataConverter : BinaryConverter<BinaryData>
{
    protected override ReadOnlySpan<byte> GetBytes(BinaryData value) => value.ToArray();
    protected override BinaryData FromBytes(byte[] bytes) => BinaryData.FromBytes(bytes);
}