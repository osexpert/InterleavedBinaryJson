using System.Text.Json;

namespace InterleavedBinaryJson;

/// <summary>
/// Serializes JSON and binary payloads as interleaved, framed segments.
/// The supplied streams remain open.
/// </summary>
public static class BinaryJsonSerializer
{
	/// <summary>
	/// Serializes a value to the interleaved wire format.
	/// This method is synchronous because System.Text.Json converters are synchronous.
	/// </summary>
	public static void Serialize<T>(
		Stream destination,
		T value,
		JsonSerializerOptions? options = null)
	{
#if NET8_0_OR_GREATER
		ArgumentNullException.ThrowIfNull(destination);
#else
		if (destination == null)
			throw new ArgumentNullException(nameof(destination));
#endif
		if (!destination.CanWrite)
			throw new ArgumentException("The destination stream must be writable.", nameof(destination));

		var effectiveOptions = CreateOptions(options);

		using var context = BinarySerializationContext.BeginWrite(destination);
		var output = new JsonSegmentBufferWriter(destination);

		using (var writer = new Utf8JsonWriter(output, CreateWriterOptions(effectiveOptions)))
		{
			JsonSerializer.Serialize(writer, value, effectiveOptions);
			writer.Flush();
		}

		output.Complete();
	}

	/// <summary>
	/// Serializes a value to the interleaved wire format on a thread pool thread.
	/// This is not truly asynchronous: System.Text.Json converters are synchronous and
	/// write to <paramref name="destination"/> interleaved with the JSON output, so the
	/// stream is written synchronously. A pool thread is occupied for the whole operation.
	/// There is no cancellation support, since it cannot be observed mid-serialization.
	/// </summary>
	public static Task SerializeAsync<T>(
		Stream destination,
		T value,
		JsonSerializerOptions? options = null)
	{
		return Task.Run(() => Serialize(destination, value, options));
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

	private static JsonWriterOptions CreateWriterOptions(JsonSerializerOptions options) => new()
	{
		Indented = options.WriteIndented,
		Encoder = options.Encoder,
		MaxDepth = options.MaxDepth,
		// These 3 came in System.Text.Json 9.0?
		IndentCharacter = options.IndentCharacter,
		IndentSize = options.IndentSize,
		NewLine = options.NewLine,
	};
}
