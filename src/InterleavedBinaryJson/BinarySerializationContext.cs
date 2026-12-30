namespace InterleavedBinaryJson;

/// <summary>
/// Internal ambient context used by the converters. The scope is restored after each operation.
/// </summary>
internal sealed class BinarySerializationContext : IDisposable
{
	private static readonly AsyncLocal<BinarySerializationContext?> CurrentSlot = new();

	private readonly BinarySerializationContext? _previous;
	private readonly InterleavingWriteStream? _sink;
	private readonly Dictionary<int, byte[]>? _readPayloads;
	private int _nextId;
	private bool _disposed;

	private readonly BinaryJsonSerializerOptions _binOptions;

	private BinarySerializationContext(InterleavingWriteStream? sink, BinaryJsonSerializerOptions binOptions, bool reading)
	{
		_binOptions = binOptions;
		_sink = sink;
		if (reading)
			_readPayloads = new Dictionary<int, byte[]>();

		_previous = CurrentSlot.Value;
		CurrentSlot.Value = this;
	}

	public static BinarySerializationContext Current =>
		CurrentSlot.Value ?? throw new InvalidOperationException(
			"The binary converter can only be used through BinaryJsonSerializer.");

	internal BinaryJsonSerializerOptions BinOptions => _binOptions;

	public static BinarySerializationContext BeginWrite(InterleavingWriteStream sink, BinaryJsonSerializerOptions binOptions) =>
		new(sink, binOptions, reading: false);

	public static BinarySerializationContext BeginRead(BinaryJsonSerializerOptions binOptions) =>
		new(sink: null, binOptions, reading: true);

	public int WriteBinary(ReadOnlyMemory<byte> payload)
	{
		if (_sink is null)
			throw new InvalidOperationException("This is not a serialization context.");

		var id = checked(++_nextId);
		_sink.EnqueueBinary(id, payload);
		return id;
	}


	public void AddReadPayload(int id, byte[] payload)
	{
		if (_readPayloads is null)
			throw new InvalidOperationException("This is not a deserialization context.");

		if (id <= 0)
			throw new InvalidDataException($"Invalid binary segment id: {id}.");

#if NETSTANDARD2_0
		if (_readPayloads.ContainsKey(id))
			throw new InvalidDataException($"Duplicate binary segment id: {id}.");
		_readPayloads.Add(id, payload);
#else
		if (!_readPayloads.TryAdd(id, payload))
            throw new InvalidDataException($"Duplicate binary segment id: {id}.");
#endif
	}

	public byte[] TakeReadPayload(int id)
	{
		if (_readPayloads is null)
			throw new InvalidOperationException("This is not a deserialization context.");

#if NETSTANDARD2_0
		if (!_readPayloads.TryGetValue(id, out var payload))
			throw new InvalidDataException(
				$"JSON refers to binary segment {id}, but that segment has not been read.");
		_readPayloads.Remove(id);
#else
		if (!_readPayloads.Remove(id, out var payload))
            throw new InvalidDataException(
                $"JSON refers to binary segment {id}, but that segment has not been read.");
#endif

		return payload;
	}

	public void EnsureAllBinaryReferencesConsumed()
	{
		if (_readPayloads is { Count: > 0 })
		{
#if NET8_0_OR_GREATER
			var ids = string.Join(", ", _readPayloads.Keys.Order());
#else
			var ids = string.Join(", ", _readPayloads.Keys.OrderBy(k => k));
#endif
			throw new InvalidDataException(
				$"The message contains binary segments that were not referenced by JSON: {ids}.");
		}
	}

	public void Dispose()
	{
		if (_disposed)
			return;

		CurrentSlot.Value = _previous;
		_disposed = true;
	}
}
