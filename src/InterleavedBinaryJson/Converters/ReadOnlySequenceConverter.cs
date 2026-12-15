using System.Buffers;
using System.Text.Json;

namespace InterleavedBinaryJson.Converters;

internal sealed class ReadOnlySequenceConverter : BinaryConverter<ReadOnlySequence<byte>>
{
	protected override ReadOnlyMemory<byte> GetBytes(ReadOnlySequence<byte> value) => value.IsSingleSegment ? value.First : value.ToArray();
	protected override ReadOnlySequence<byte> FromBytes(byte[] bytes) => new(bytes);
}