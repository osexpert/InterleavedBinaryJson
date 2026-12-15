#if NET8_0_OR_GREATER
using System.Collections.Immutable;
using System.Text.Json;

internal sealed class ImmutableArrayConverter : BinaryConverter<ImmutableArray<byte>>
{
	public override bool HandleNull => true;

	public override void Write(Utf8JsonWriter writer, ImmutableArray<byte> value, JsonSerializerOptions options)
	{
		if (value.IsDefault)
		{
			writer.WriteNullValue();
			return;
		}
		base.Write(writer, value, options);
	}

	public override ImmutableArray<byte> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
		reader.TokenType == JsonTokenType.Null ? default : base.Read(ref reader, typeToConvert, options);

	protected override ReadOnlyMemory<byte> GetBytes(ImmutableArray<byte> value) => value.AsMemory();
	protected override ImmutableArray<byte> FromBytes(byte[] bytes) => ImmutableArray.Create(bytes);
}
#endif