#if NET8_0_OR_GREATER
using System.Collections.Immutable;

namespace InterleavedBinaryJson;

internal sealed class ImmutableArrayConverter : BinaryConverter<ImmutableArray<byte>>
{
	protected override ReadOnlySpan<byte> GetBytes(ImmutableArray<byte> value) => value.AsSpan();
	protected override ImmutableArray<byte> FromBytes(byte[] bytes) => ImmutableArray.Create(bytes);
}
#endif