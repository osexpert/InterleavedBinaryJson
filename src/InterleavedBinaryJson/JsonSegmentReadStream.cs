namespace InterleavedBinaryJson;

/// <summary>
/// Reads only JSON bytes from the framed stream. Binary frames are consumed and registered
/// before the following JSON bytes are exposed to System.Text.Json.
/// </summary>
internal sealed class JsonSegmentReadStream : Stream
{
	private readonly Stream _source;
	private readonly BinarySerializationContext _context;
	private long _jsonBytesRemaining;
	private bool _ended;
	private bool _disposed;

	public JsonSegmentReadStream(Stream source, BinarySerializationContext context)
	{
		_source = source;
		_context = context;
	}

	public override bool CanRead => !_disposed;
	public override bool CanSeek => false;
	public override bool CanWrite => false;
	public override long Length => throw new NotSupportedException();
	public override long Position
	{
		get => throw new NotSupportedException();
		set => throw new NotSupportedException();
	}

	public override int Read(byte[] buffer, int offset, int count)
	{
#if NET8_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(buffer);
#else
		if (buffer == null)
			throw new ArgumentNullException(nameof(buffer));
#endif

#if NETSTANDARD2_0
		return ReadCore(buffer, offset, count);
#else
        return Read(buffer.AsSpan(offset, count));
#endif
	}

#if NETSTANDARD2_0
	private int ReadCore(byte[] buffer, int offset, int count)
	{
		if (_disposed)
			throw new ObjectDisposedException(nameof(JsonSegmentReadStream));

		if (count == 0 || _ended)
			return 0;

		while (true)
		{
			if (_jsonBytesRemaining > 0)
			{
				var read = _source.Read(buffer, offset, (int)Math.Min(count, _jsonBytesRemaining));
				if (read == 0)
					throw new EndOfStreamException("Unexpected end of JSON segment.");

				_jsonBytesRemaining -= read;
				return read;
			}

			var segmentType = ReadRequiredByte();
			switch (segmentType)
			{
				case SegmentProtocol.JsonSegment:
					_jsonBytesRemaining = ReadInt32Length();
					if (_jsonBytesRemaining == 0)
						continue;
					break;

				case SegmentProtocol.BinarySegment:
					ReadBinarySegment();
					continue;

				case SegmentProtocol.EndSegment:
					_ended = true;
					return 0;

				default:
					throw new InvalidDataException(
						$"Unknown interleaved segment type: 0x{segmentType:X2}.");
			}
		}
	}
#else
    public override int Read(Span<byte> buffer)
    {
#if NET8_0_OR_GREATER
        ObjectDisposedException.ThrowIf(_disposed, this);
#else
        if (_disposed)
            throw new ObjectDisposedException(nameof(JsonSegmentReadStream));
#endif

        if (buffer.IsEmpty || _ended)
            return 0;

        while (true)
        {
            if (_jsonBytesRemaining > 0)
            {
                var count = (int)Math.Min(buffer.Length, _jsonBytesRemaining);
                var read = _source.Read(buffer[..count]);
                if (read == 0)
                    throw new EndOfStreamException("Unexpected end of JSON segment.");

                _jsonBytesRemaining -= read;
                return read;
            }

            var segmentType = ReadRequiredByte();
            switch (segmentType)
            {
                case SegmentProtocol.JsonSegment:
                    _jsonBytesRemaining = ReadInt32Length();
                    if (_jsonBytesRemaining == 0)
                        continue;
                    break;

                case SegmentProtocol.BinarySegment:
                    ReadBinarySegment();
                    continue;

                case SegmentProtocol.EndSegment:
                    _ended = true;
                    return 0;

                default:
                    throw new InvalidDataException(
                        $"Unknown interleaved segment type: 0x{segmentType:X2}.");
            }
        }
    }
#endif


#if NETSTANDARD2_0
	public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
	{
		if (_disposed)
			throw new ObjectDisposedException(nameof(JsonSegmentReadStream));

		if (count == 0 || _ended)
			return Task.FromResult(0);

		return ReadAsyncCore(buffer, offset, count, cancellationToken);
	}

	private async Task<int> ReadAsyncCore(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
	{
		while (true)
		{
			if (_jsonBytesRemaining > 0)
			{
				var read = await _source.ReadAsync(buffer, offset, Math.Min(count, (int)_jsonBytesRemaining), cancellationToken)
					.ConfigureAwait(false);

				if (read == 0)
					throw new EndOfStreamException("Unexpected end of JSON segment.");

				_jsonBytesRemaining -= read;
				return read;
			}

			var segmentType = await ReadRequiredByteAsync(cancellationToken).ConfigureAwait(false);
			switch (segmentType)
			{
				case SegmentProtocol.JsonSegment:
					_jsonBytesRemaining = await ReadInt32LengthAsync(cancellationToken).ConfigureAwait(false);
					if (_jsonBytesRemaining == 0)
						continue;
					break;

				case SegmentProtocol.BinarySegment:
					await ReadBinarySegmentAsync(cancellationToken).ConfigureAwait(false);
					continue;

				case SegmentProtocol.EndSegment:
					_ended = true;
					return 0;

				default:
					throw new InvalidDataException(
						"Unknown interleaved segment type: 0x{segmentType:X2}.");
			}
		}
	}

	public void DrainToEnd()
	{
		byte[] scratch = new byte[4096];
		while (Read(scratch, 0, scratch.Length) != 0)
		{
			// Drain trailing JSON whitespace and any binary frames after the root value.
		}
	}

	public async ValueTask DrainToEndAsync(CancellationToken cancellationToken)
	{
		var scratch = new byte[4096];
		while (await ReadAsync(scratch, 0, scratch.Length, cancellationToken).ConfigureAwait(false) != 0)
		{
			// Drain trailing JSON whitespace and any binary frames after the root value.
		}
	}

#else
	public override async ValueTask<int> ReadAsync(
	Memory<byte> buffer,
	CancellationToken cancellationToken = default)
	{
#if NET8_0_OR_GREATER
        ObjectDisposedException.ThrowIf(_disposed, this);
#else
		if (_disposed)
			throw new ObjectDisposedException(nameof(JsonSegmentReadStream));
#endif

		if (buffer.IsEmpty || _ended)
			return 0;

		while (true)
		{
			if (_jsonBytesRemaining > 0)
			{
				var count = (int)Math.Min(buffer.Length, _jsonBytesRemaining);
				var read = await _source.ReadAsync(buffer[..count], cancellationToken)
					.ConfigureAwait(false);

				if (read == 0)
					throw new EndOfStreamException("Unexpected end of JSON segment.");

				_jsonBytesRemaining -= read;
				return read;
			}

			var segmentType = await ReadRequiredByteAsync(cancellationToken).ConfigureAwait(false);
			switch (segmentType)
			{
				case SegmentProtocol.JsonSegment:
					_jsonBytesRemaining = await ReadInt32LengthAsync(cancellationToken).ConfigureAwait(false);
					if (_jsonBytesRemaining == 0)
						continue;
					break;

				case SegmentProtocol.BinarySegment:
					await ReadBinarySegmentAsync(cancellationToken).ConfigureAwait(false);
					continue;

				case SegmentProtocol.EndSegment:
					_ended = true;
					return 0;

				default:
					throw new InvalidDataException(
						$"Unknown interleaved segment type: 0x{segmentType:X2}.");
			}
		}
	}

	public void DrainToEnd()
	{
		Span<byte> scratch = stackalloc byte[4096];
		while (Read(scratch) != 0)
		{
			// Drain trailing JSON whitespace and any binary frames after the root value.
		}
	}

	public async ValueTask DrainToEndAsync(CancellationToken cancellationToken)
	{
		var scratch = new byte[4096];
		while (await ReadAsync(scratch, cancellationToken).ConfigureAwait(false) != 0)
		{
			// Drain trailing JSON whitespace and any binary frames after the root value.
		}
	}
#endif



	public override void Flush() { }
	public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
	public override void SetLength(long value) => throw new NotSupportedException();
	public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException(); 

	protected override void Dispose(bool disposing)
	{
		_disposed = true;
		base.Dispose(disposing);
	}

	private void ReadBinarySegment()
	{
		var id = ReadInt32();
		var length = ReadInt64();

		if (length < 0 || length > int.MaxValue)
			throw new InvalidDataException($"Unsupported binary payload length: {length}.");

#if NET8_0_OR_GREATER
        var payload = GC.AllocateUninitializedArray<byte>((int)length);
#else
		var payload = new byte[(int)length];
#endif
		_source.ReadExactly(payload);
		_context.AddReadPayload(id, payload);
	}

	private async ValueTask ReadBinarySegmentAsync(CancellationToken cancellationToken)
	{
		var id = await ReadInt32Async(cancellationToken).ConfigureAwait(false);
		var length = await ReadInt64Async(cancellationToken).ConfigureAwait(false);

		if (length < 0 || length > int.MaxValue)
			throw new InvalidDataException($"Unsupported binary payload length: {length}.");

#if NET8_0_OR_GREATER
        var payload = GC.AllocateUninitializedArray<byte>((int)length);
#else
		var payload = new byte[(int)length];
#endif
		await _source.ReadExactlyAsync(payload, cancellationToken).ConfigureAwait(false);
		_context.AddReadPayload(id, payload);
	}

	private byte ReadRequiredByte()
	{
		var value = _source.ReadByte();
		return value < 0
			? throw new EndOfStreamException("Unexpected end of interleaved message.")
			: (byte)value;
	}

#if NET8_0_OR_GREATER
    private async ValueTask<byte> ReadRequiredByteAsync(CancellationToken cancellationToken)
    {
        var one = new byte[1];
        var read = await _source.ReadAsync(one, cancellationToken).ConfigureAwait(false);
        if (read == 0)
            throw new EndOfStreamException("Unexpected end of interleaved message.");
        return one[0];
    }
#else
	private async ValueTask<byte> ReadRequiredByteAsync(CancellationToken cancellationToken)
	{
		var one = new byte[1];
		var read = await _source.ReadAsync(one, 0, 1, cancellationToken).ConfigureAwait(false);
		if (read == 0)
			throw new EndOfStreamException("Unexpected end of interleaved message.");
		return one[0];
	}
#endif

	private int ReadInt32()
	{
		Span<byte> bytes = stackalloc byte[4];
		ReadExactlyVarint(_source, bytes, out var bytesRead);
		return VarInt.ReadInt32(bytes, out _);
	}

	private long ReadInt64()
	{
		Span<byte> bytes = stackalloc byte[8];
		ReadExactlyVarint(_source, bytes, out var bytesRead);
		return VarInt.ReadInt64(bytes, out _);
	}

	private async Task<int> ReadInt32Async(CancellationToken cancellationToken)
	{
		var (buffer, bytesRead) = await ReadExactlyVarintAsync(_source, cancellationToken).ConfigureAwait(false);
		return VarInt.ReadInt32(buffer, out _);
	}

	private async Task<long> ReadInt64Async(CancellationToken cancellationToken)
	{
		var (buffer, bytesRead) = await ReadExactlyVarintAsync(_source, cancellationToken).ConfigureAwait(false);
		return VarInt.ReadInt64(buffer, out _);
	}

	private int ReadInt32Length()
	{
		var length = ReadInt32();
		if (length < 0)
			throw new InvalidDataException($"Invalid JSON segment length: {length}.");
		return length;
	}

	private async Task<int> ReadInt32LengthAsync(CancellationToken cancellationToken)
	{
		var length = await ReadInt32Async(cancellationToken).ConfigureAwait(false);
		if (length < 0)
			throw new InvalidDataException($"Invalid JSON segment length: {length}.");
		return length;
	}

	private static void ReadExactlyVarint(Stream stream, Span<byte> buffer, out int bytesRead)
	{
		bytesRead = 0;
		while (bytesRead < buffer.Length)
		{
			var value = stream.ReadByte();
			if (value < 0)
				throw new EndOfStreamException("Incomplete varint.");

			buffer[bytesRead++] = (byte)value;
			if ((value & 0x80) == 0)
				return;
		}

		throw new FormatException("Varint is too long.");
	}

	private static async Task<(byte[] Buffer, int BytesRead)> ReadExactlyVarintAsync(
		Stream stream,
		CancellationToken cancellationToken)
	{
		var buffer = new byte[VarInt.MaxBytes];
		var bytesRead = 0;
		while (bytesRead < buffer.Length)
		{
			var one = new byte[1];
			var read = await stream.ReadAsync(one, 0, 1, cancellationToken).ConfigureAwait(false);
			if (read == 0)
				throw new EndOfStreamException("Incomplete varint.");

			buffer[bytesRead++] = one[0];
			if ((one[0] & 0x80) == 0)
				break;
		}

		if (bytesRead == buffer.Length && (buffer[bytesRead - 1] & 0x80) != 0)
			throw new FormatException("Varint is too long.");

		return (buffer, bytesRead);
	}
}
