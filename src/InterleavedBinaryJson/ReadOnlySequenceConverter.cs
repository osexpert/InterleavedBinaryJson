using System.Buffers;
using System.Text.Json;

namespace InterleavedBinaryJson;

internal sealed class ReadOnlySequenceConverter : BinaryConverter<ReadOnlySequence<byte>>
{
#if NET8_0_OR_GREATER
	protected override ReadOnlySpan<byte> GetBytes(ReadOnlySequence<byte> value) => value.IsSingleSegment ? value.FirstSpan : value.ToArray();
#else
	protected override ReadOnlySpan<byte> GetBytes(ReadOnlySequence<byte> value) => value.IsSingleSegment ? value.First.Span : value.ToArray();
#endif
	protected override ReadOnlySequence<byte> FromBytes(byte[] bytes) => new(bytes);
}