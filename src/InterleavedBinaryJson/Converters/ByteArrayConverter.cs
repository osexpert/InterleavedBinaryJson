namespace InterleavedBinaryJson.Converters;

internal sealed class ByteArrayConverter : BinaryConverter<byte[]>
{
	protected override ReadOnlyMemory<byte> GetBytes(byte[] value) => value;
	protected override byte[] FromBytes(byte[] bytes) => bytes;
	protected override int GetLength(byte[] value) => value.Length;
}