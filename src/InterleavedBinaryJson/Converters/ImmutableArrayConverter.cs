#if NET8_0_OR_GREATER
using System.Collections.Immutable;

namespace InterleavedBinaryJson;

internal sealed class ImmutableArrayConverter : BinaryConverter<ImmutableArray<byte>>
{
	protected override ReadOnlyMemory<byte> GetBytes(ImmutableArray<byte> value) => value.AsMemory();
	protected override ImmutableArray<byte> FromBytes(byte[] bytes) => ImmutableArray.Create(bytes);
}
#endif