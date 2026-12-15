using System.Text.Json;

namespace InterleavedBinaryJson;

/// <summary>
/// Serializes JSON and binary payloads as interleaved, framed segments.
/// The supplied streams remain open.
/// </summary>
public static class BinaryJsonSerializer
{
	public static async Task SerializeAsync<T>(
	Stream destination, T value, JsonSerializerOptions? options = null,
	CancellationToken cancellationToken = default)
	{
		// null/CanWrite-sjekk som før
		var effectiveOptions = CreateOptions(options);
		var sink = new InterleavingWriteStream(destination);
		using var context = BinarySerializationContext.BeginWrite(sink);

		await JsonSerializer.SerializeAsync(sink, value, effectiveOptions, cancellationToken)
			.ConfigureAwait(false);
		await sink.WriteEndAsync(cancellationToken).ConfigureAwait(false);
	}

	public static void Serialize<T>(Stream destination, T value, JsonSerializerOptions? options = null)
	{
		var effectiveOptions = CreateOptions(options);
		var sink = new InterleavingWriteStream(destination);
		using var context = BinarySerializationContext.BeginWrite(sink);

		JsonSerializer.Serialize(sink, value, effectiveOptions);
		sink.WriteEnd();
	}


	/// <summary>
	/// Deserializes one interleaved message from the source stream.
	/// The supplied stream remains open.
	/// </summary>
	public static T? Deserialize<T>(
		Stream source,
		JsonSerializerOptions? options = null)
	{
#if NET8_0_OR_GREATER
		ArgumentNullException.ThrowIfNull(source);
#else
		if (source == null)
			throw new ArgumentNullException(nameof(source));
#endif
		if (!source.CanRead)
			throw new ArgumentException("The source stream must be readable.", nameof(source));

		var effectiveOptions = CreateOptions(options);

		using var context = BinarySerializationContext.BeginRead();
		using var jsonStream = new JsonSegmentReadStream(source, context);

		var result = JsonSerializer.Deserialize<T>(jsonStream, effectiveOptions);

		jsonStream.DrainToEnd();
		context.EnsureAllBinaryReferencesConsumed();
		return result;
	}

	/// <summary>
	/// Asynchronously deserializes one interleaved message.
	/// </summary>
	public static async ValueTask<T?> DeserializeAsync<T>(
		Stream source,
		JsonSerializerOptions? options = null,
		CancellationToken cancellationToken = default)
	{
#if NET8_0_OR_GREATER
		ArgumentNullException.ThrowIfNull(source);
#else
		if (source == null)
			throw new ArgumentNullException(nameof(source));
#endif
		if (!source.CanRead)
			throw new ArgumentException("The source stream must be readable.", nameof(source));

		var effectiveOptions = CreateOptions(options);

		using var context = BinarySerializationContext.BeginRead();
		using var jsonStream = new JsonSegmentReadStream(source, context);

		var result = await JsonSerializer.DeserializeAsync<T>(
			jsonStream, effectiveOptions, cancellationToken).ConfigureAwait(false);

		await jsonStream.DrainToEndAsync(cancellationToken).ConfigureAwait(false);
		context.EnsureAllBinaryReferencesConsumed();
		return result;
	}

	/// <summary>
	/// Deserializes one interleaved message from the source stream.
	/// The supplied stream remains open.
	/// </summary>
	public static object? Deserialize(
		Stream source,
		Type returnType,
		JsonSerializerOptions? options = null)
	{
#if NET8_0_OR_GREATER
		ArgumentNullException.ThrowIfNull(source);
#else
		if (source == null)
			throw new ArgumentNullException(nameof(source));
#endif
		if (!source.CanRead)
			throw new ArgumentException("The source stream must be readable.", nameof(source));

		var effectiveOptions = CreateOptions(options);

		using var context = BinarySerializationContext.BeginRead();
		using var jsonStream = new JsonSegmentReadStream(source, context);

		var result = JsonSerializer.Deserialize(jsonStream, returnType, effectiveOptions);

		jsonStream.DrainToEnd();
		context.EnsureAllBinaryReferencesConsumed();
		return result;
	}

	/// <summary>
	/// Asynchronously deserializes one interleaved message.
	/// </summary>
	public static async ValueTask<object?> DeserializeAsync(
		Stream source,
		Type returnType,
		JsonSerializerOptions? options = null,
		CancellationToken cancellationToken = default)
	{
#if NET8_0_OR_GREATER
		ArgumentNullException.ThrowIfNull(source);
#else
		if (source == null)
			throw new ArgumentNullException(nameof(source));
#endif
		if (!source.CanRead)
			throw new ArgumentException("The source stream must be readable.", nameof(source));

		var effectiveOptions = CreateOptions(options);

		using var context = BinarySerializationContext.BeginRead();
		using var jsonStream = new JsonSegmentReadStream(source, context);

		var result = await JsonSerializer.DeserializeAsync(
			jsonStream, returnType, effectiveOptions, cancellationToken).ConfigureAwait(false);

		await jsonStream.DrainToEndAsync(cancellationToken).ConfigureAwait(false);
		context.EnsureAllBinaryReferencesConsumed();
		return result;
	}

	private static JsonSerializerOptions CreateOptions(JsonSerializerOptions? options)
	{
		var result = options is null
			? new JsonSerializerOptions()
			: new JsonSerializerOptions(options);

		// Put this first so these types cannot be handled by an earlier converter.
		result.Converters.Insert(0, new BinaryJsonConverterFactory());
		return result;
	}
}
