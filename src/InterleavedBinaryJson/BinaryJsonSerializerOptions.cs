namespace InterleavedBinaryJson;

public class BinaryJsonSerializerOptions
{

    /// <summary>
    /// In bytes. Byte arrays smaller than this are serialized as inline Base64 JSON strings
    /// instead of an interleaved binary segment. Default: 50
    /// </summary>
	public int BinarySerializationThreshold { get; set; } = 50;

	/// <summary>
	/// In bytes. Maximum binary payload size allowed during deserialization. Default: 256 MB
	/// </summary>
	public int BinaryDeserializationLimit { get; set; } = 1024 * 1024 * 256;


	public Func<string, bool>? BinaryStringSerialization { get; set; }
}
