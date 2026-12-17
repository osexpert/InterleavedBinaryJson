#if NET8_0_OR_GREATER
using System.Collections.Immutable;
using System.Text.Json;

internal sealed class ImmutableArrayConverter : BinaryConverter<ImmutableArray<byte>>
{
	public override bool HandleNull => true;

	public override void Write(Utf8JsonWriter writer, ImmutableArray<byte> value, JsonSerializerOptions options)
	{
		// System.Text.Json throws InvalidOperationException for default(ImmutableArray<byte>);
		// we must match that exactly — no deviation. Let base.Write → GetBytes throw.
		base.Write(writer, value, options);
	}

	public override ImmutableArray<byte> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
		reader.TokenType == JsonTokenType.Null ? default : base.Read(ref reader, typeToConvert, options);

	// Same as System.Text.Json: a default ImmutableArray<byte> cannot be serialized.
	protected override ReadOnlyMemory<byte> GetBytes(ImmutableArray<byte> value) =>
		value.IsDefault
			? throw new InvalidOperationException(
				"This operation cannot be performed on a default instance of ImmutableArray<T>. " +
				"Consider initializing the array, or checking the ImmutableArray<T>.IsDefault property.")
			: value.AsMemory();
	protected override ImmutableArray<byte> FromBytes(byte[] bytes) => ImmutableArray.Create(bytes);
}
#endif