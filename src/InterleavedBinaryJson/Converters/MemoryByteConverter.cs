namespace InterleavedBinaryJson.Converters;

internal sealed class MemoryByteConverter : BinaryConverter<Memory<byte>>
{
	protected override ReadOnlyMemory<byte> GetBytes(Memory<byte> value) => value;
	protected override Memory<byte> FromBytes(byte[] bytes) => bytes;
    //protected override Memory<byte> ReadNull() => default;
	protected override int GetLength(Memory<byte> value) => value.Length;
}