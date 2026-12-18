namespace InterleavedBinaryJson.Converters;

internal sealed class ReadOnlyMemoryByteConverter : BinaryConverter<ReadOnlyMemory<byte>>
{
	protected override ReadOnlyMemory<byte> GetBytes(ReadOnlyMemory<byte> value) => value;
	protected override ReadOnlyMemory<byte> FromBytes(byte[] bytes) => bytes;
    //protected override ReadOnlyMemory<byte> ReadNull() => default;
	protected override int GetLength(ReadOnlyMemory<byte> value) => value.Length;

}