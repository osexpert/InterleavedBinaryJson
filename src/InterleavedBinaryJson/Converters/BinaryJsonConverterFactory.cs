using System.Buffers;
#if NET8_0_OR_GREATER
using System.Collections.Immutable;
#endif
using System.Text.Json;
using System.Text.Json.Serialization;

namespace InterleavedBinaryJson.Converters;

/// <summary>
/// Replaces the normal Base64 JSON representation for the standard byte-oriented types
/// and System.BinaryData with an interleaved binary segment reference.
/// </summary>
internal sealed class BinaryJsonConverterFactory : JsonConverterFactory
{
	public override bool CanConvert(Type typeToConvert) =>
		typeToConvert == typeof(byte[]) ||
		typeToConvert == typeof(Memory<byte>) ||
		typeToConvert == typeof(ReadOnlyMemory<byte>) ||
		typeToConvert == typeof(ArraySegment<byte>) ||
		typeToConvert == typeof(BinaryData) ||
		typeToConvert == typeof(ReadOnlySequence<byte>) ||
#if NET8_0_OR_GREATER
		typeToConvert == typeof(ImmutableArray<byte>) ||
#endif
		typeToConvert == typeof(string) ||
		typeToConvert == typeof(List<byte>)
		;

	public override JsonConverter CreateConverter(
		Type typeToConvert,
		JsonSerializerOptions options)
	{
		if (typeToConvert == typeof(byte[]))
			return new ByteArrayConverter();
		if (typeToConvert == typeof(Memory<byte>))
			return new MemoryConverter();
		if (typeToConvert == typeof(ReadOnlyMemory<byte>))
			return new ReadOnlyMemoryConverter();
		if (typeToConvert == typeof(ArraySegment<byte>))
			return new ArraySegmentConverter();
		if (typeToConvert == typeof(BinaryData))
			return new BinaryDataConverter();
		if (typeToConvert == typeof(ReadOnlySequence<byte>))
			return new ReadOnlySequenceConverter();
#if NET8_0_OR_GREATER
		if (typeToConvert == typeof(ImmutableArray<byte>))
			return new ImmutableArrayConverter();
#endif
		if (typeToConvert == typeof(string))
			return new StringConverter();

		if (typeToConvert == typeof(List<byte>))
			return new ListConverter();

		throw new NotSupportedException($"Unsupported binary type: {typeToConvert}.");
	}
}
