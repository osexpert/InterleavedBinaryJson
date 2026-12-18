namespace InterleavedBinaryJson.Converters;

internal sealed class BinaryDataConverter : BinaryConverter<BinaryData>
{
	protected override ReadOnlyMemory<byte> GetBytes(BinaryData value) => value;
	protected override BinaryData FromBytes(byte[] bytes) => BinaryData.FromBytes(bytes);
	protected override int GetLength(BinaryData value) => value.Length;

}