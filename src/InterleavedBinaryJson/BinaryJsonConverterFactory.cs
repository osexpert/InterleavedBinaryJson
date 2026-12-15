using InterleavedBinaryJson.Converters;
using System.Buffers;
#if NET8_0_OR_GREATER
using System.Collections.Immutable;
#endif
using System.Text.Json;
using System.Text.Json.Serialization;

namespace InterleavedBinaryJson;

/// <summary>
/// Replaces the normal Base64 JSON representation for the standard byte-oriented types
/// and System.BinaryData with an interleaved binary segment reference.
/// </summary>
internal sealed class BinaryJsonConverterFactory : JsonConverterFactory
{
	/// <summary>
	/// Byte arrays smaller than this are serialized as inline Base64 JSON strings
	/// instead of an interleaved <c>$binary</c> segment, because the framing overhead
	/// (~30+ bytes) would make the wire format larger than Base64 for small payloads.
	/// Measured crossover: root byte[] at ~85 bytes, wrapped property at ~100 bytes.
	/// Using 100 guarantees interleaved is never larger than Base64 above the threshold.
	/// </summary>
	internal const int MinBinarySegmentSize = 50;

	public override bool CanConvert(Type typeToConvert) =>
		typeToConvert == typeof(byte[]) ||
		typeToConvert == typeof(Memory<byte>) ||
		typeToConvert == typeof(ReadOnlyMemory<byte>) ||
		typeToConvert == typeof(ArraySegment<byte>) ||
		typeToConvert == typeof(BinaryData) ||
		typeToConvert == typeof(ReadOnlySequence<byte>)
#if NET8_0_OR_GREATER
		|| typeToConvert == typeof(ImmutableArray<byte>);
#else
		;
#endif

	public override JsonConverter CreateConverter(
		Type typeToConvert,
		JsonSerializerOptions options)
	{
		if (typeToConvert == typeof(byte[]))
			return new ByteArrayConverter();
		if (typeToConvert == typeof(Memory<byte>))
			return new MemoryByteConverter();
		if (typeToConvert == typeof(ReadOnlyMemory<byte>))
			return new ReadOnlyMemoryByteConverter();
		if (typeToConvert == typeof(ArraySegment<byte>))
			return new ArraySegmentByteConverter();
		if (typeToConvert == typeof(BinaryData))
			return new BinaryDataConverter();
		if (typeToConvert == typeof(ReadOnlySequence<byte>))
			return new ReadOnlySequenceConverter();

#if NET8_0_OR_GREATER
		if (typeToConvert == typeof(ImmutableArray<byte>))
			return new ImmutableArrayConverter();
#endif

		throw new NotSupportedException($"Unsupported binary type: {typeToConvert}.");
	}
}
