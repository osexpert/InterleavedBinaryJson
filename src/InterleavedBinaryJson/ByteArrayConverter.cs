using System.Text.Json;

namespace InterleavedBinaryJson;

internal sealed class ByteArrayConverter : BinaryConverter<byte[]>
{
    protected override ReadOnlySpan<byte> GetBytes(byte[] value) => value;
    protected override byte[] FromBytes(byte[] bytes) => bytes;
}