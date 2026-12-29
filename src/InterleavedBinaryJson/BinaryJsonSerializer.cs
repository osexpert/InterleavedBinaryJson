using InterleavedBinaryJson.Converters;
using System.Net.NetworkInformation;
using System.Runtime.CompilerServices;
using System.Text.Json;

[assembly: InternalsVisibleTo("InterleavedBinaryJson.Tests")]

namespace InterleavedBinaryJson;

/// <summary>
/// Serializes JSON and binary payloads as interleaved, framed segments.
/// The supplied streams remain open.
/// </summary>
public static class BinaryJsonSerializer
{
	private readonly static BinaryJsonSerializerOptions _defaultBinOptions = new();

	public static async ValueTask SerializeAsync<T>(
		Stream destination, 
		T value, 
		JsonSerializerOptions? options = null, 
		BinaryJsonSerializerOptions? binOptions = null,
		CancellationToken cancellationToken = default)
	{
#if NET8_0_OR_GREATER
		ArgumentNullException.ThrowIfNull(destination);
#else
		if (destination == null)
			throw new ArgumentNullException(nameof(destination));
#endif
		if (!destination.CanWrite)
			throw new ArgumentException("The destination stream must be writable.", nameof(destination));

		// null/CanWrite-check as before
		var effectiveOptions = CreateOptions(options);
		var sink = new InterleavingWriteStream(destination);
		using var context = BinarySerializationContext.BeginWrite(sink, binOptions ?? _defaultBinOptions);

		await JsonSerializer.SerializeAsync(sink, value, effectiveOptions, cancellationToken).ConfigureAwait(false);
		await sink.WriteEndAsync(cancellationToken).ConfigureAwait(false);
	}

	public static void Serialize<T>(Stream destination, T value, JsonSerializerOptions? options = null, BinaryJsonSerializerOptions? binOptions = null)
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
		var sink = new InterleavingWriteStream(destination);
		using var context = BinarySerializationContext.BeginWrite(sink, binOptions ?? _defaultBinOptions);

		JsonSerializer.Serialize(sink, value, effectiveOptions);
		sink.WriteEnd();
	}


	/// <summary>
	/// Deserializes one interleaved message from the source stream.
	/// The supplied stream remains open.
	/// </summary>
	public static T? Deserialize<T>(
		Stream source,
		JsonSerializerOptions? options = null, BinaryJsonSerializerOptions? binOptions = null)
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

		using var context = BinarySerializationContext.BeginRead(binOptions ?? _defaultBinOptions);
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
		JsonSerializerOptions? options = null, BinaryJsonSerializerOptions? binOptions = null,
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

		using var context = BinarySerializationContext.BeginRead(binOptions ?? _defaultBinOptions);
		using var jsonStream = new JsonSegmentReadStream(source, context);

		var result = await JsonSerializer.DeserializeAsync<T>(jsonStream, effectiveOptions, cancellationToken).ConfigureAwait(false);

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
		JsonSerializerOptions? options = null, BinaryJsonSerializerOptions? binOptions = null)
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

		using var context = BinarySerializationContext.BeginRead(binOptions ?? _defaultBinOptions);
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
		JsonSerializerOptions? options = null, BinaryJsonSerializerOptions? binOptions = null,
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

		using var context = BinarySerializationContext.BeginRead(binOptions ?? _defaultBinOptions);
		using var jsonStream = new JsonSegmentReadStream(source, context);

		var result = await JsonSerializer.DeserializeAsync(
			jsonStream, returnType, effectiveOptions, cancellationToken).ConfigureAwait(false);

		await jsonStream.DrainToEndAsync(cancellationToken).ConfigureAwait(false);
		context.EnsureAllBinaryReferencesConsumed();
		return result;
	}

	// Building a JsonSerializerOptions is expensive: System.Text.Json caches converters and type
	// metadata per instance, so a fresh instance per call rebuilds all of it. Cache the effective
	// options instead. NOTE: later changes to a caller's options instance are not picked up.
	private static readonly JsonSerializerOptions _defaultEffectiveOptions = BuildOptions(null);
	private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<JsonSerializerOptions, JsonSerializerOptions> _effectiveOptionsCache = new();

	private static JsonSerializerOptions CreateOptions(JsonSerializerOptions? options) => 
		options is null
           ? _defaultEffectiveOptions
           : _effectiveOptionsCache.GetValue(options, o => BuildOptions(o));

	private static JsonSerializerOptions BuildOptions(JsonSerializerOptions? options)
	{
		var result = options is null
			? new JsonSerializerOptions()
			: new JsonSerializerOptions(options);

		// Put this first so these types cannot be handled by an earlier converter.
		result.Converters.Insert(0, new BinaryJsonConverterFactory());
		return result;
	}

}
