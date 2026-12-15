namespace InterleavedBinaryJson;

public class BinaryJsonSerializerOptions
{
	/// <summary>
	/// Byte arrays smaller than this are serialized as inline Base64 JSON strings
	/// instead of an interleaved <c>$binary</c> segment, because the framing overhead
	/// (~30+ bytes) would make the wire format larger than Base64 for small payloads.
	/// </summary>

	public int MinBinarySegmentSize { get; set; } = 50;

	/// <summary>
	/// 256MB
	/// </summary>
	public int MaxBinaryPayloadLength { get; set; } = 256 * 1024 * 1024;
}
