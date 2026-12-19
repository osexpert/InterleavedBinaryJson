using InterleavedBinaryJson;
using System.Runtime.InteropServices;

internal sealed class InterleavingWriteStream : Stream
{
	private readonly Stream _inner;
	private readonly Queue<(int Id, ReadOnlyMemory<byte> Data)> _pendingBinaries = new();
	private readonly byte[] _header = new byte[1 + 2 * VarInt.MaxBytes]; // writes are sequential

	public InterleavingWriteStream(Stream inner) => _inner = inner;

	public void EnqueueBinary(int id, ReadOnlyMemory<byte> data) =>
		_pendingBinaries.Enqueue((id, data));

	// ---------- async ----------
	public override async Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken ct)
	{
		await DrainBinariesAsync(ct).ConfigureAwait(false);
		if (count == 0) return;

		var headerLength = BuildJsonHeader(count);
		await _inner.WriteAsync(_header, 0, headerLength, ct).ConfigureAwait(false);
		await _inner.WriteAsync(buffer, offset, count, ct).ConfigureAwait(false);
	}

#if !NETSTANDARD2_0
	public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken ct = default)
	{
		await DrainBinariesAsync(ct).ConfigureAwait(false);
		if (buffer.IsEmpty) return;

		var headerLength = BuildJsonHeader(buffer.Length);
		await _inner.WriteAsync(_header.AsMemory(0, headerLength), ct).ConfigureAwait(false);
		await _inner.WriteAsync(buffer, ct).ConfigureAwait(false);
	}
#endif

	public async Task WriteEndAsync(CancellationToken ct)
	{
		await DrainBinariesAsync(ct).ConfigureAwait(false);
		_header[0] = SegmentProtocol.EndSegment;
		await _inner.WriteAsync(_header, 0, 1, ct).ConfigureAwait(false);
	}

	private async Task DrainBinariesAsync(CancellationToken ct)
	{
		while (_pendingBinaries.Count > 0)
		{
			var (id, data) = _pendingBinaries.Dequeue();
			var headerLength = BuildBinaryHeader(id, data.Length);
			await _inner.WriteAsync(_header, 0, headerLength, ct).ConfigureAwait(false);
			await WriteMemoryAsync(_inner, data, ct).ConfigureAwait(false);
		}
	}

	private int BuildJsonHeader(int length)
	{
		_header[0] = SegmentProtocol.JsonSegment;
		return 1 + VarInt.WriteInt32(_header.AsSpan(1), length);
	}

	private int BuildBinaryHeader(int id, int length)
	{
		_header[0] = SegmentProtocol.BinarySegment;
		var n = 1;
		n += VarInt.WriteInt32(_header.AsSpan(n), id);
		n += VarInt.WriteInt32(_header.AsSpan(n), length);
		return n;
	}

	// ---------- sync (uses existing SegmentProtocol) ----------
	public override void Write(byte[] buffer, int offset, int count)
	{
		while (_pendingBinaries.Count > 0)
		{
			var (id, data) = _pendingBinaries.Dequeue();
			SegmentProtocol.WriteBinarySegment(_inner, id, data);
		}
		if (count > 0)
		{
#if NETSTANDARD2_0
			SegmentProtocol.WriteJsonSegment(_inner, buffer.AsMemory(offset, count));
#else
			SegmentProtocol.WriteJsonSegment(_inner, buffer.AsSpan(offset, count));
#endif
		}
	}

#if !NETSTANDARD2_0
	public override void Write(ReadOnlySpan<byte> buffer)
	{
		while (_pendingBinaries.Count > 0)
		{
			var (id, data) = _pendingBinaries.Dequeue();
			SegmentProtocol.WriteBinarySegment(_inner, id, data);
		}
		if (buffer.Length > 0)
			SegmentProtocol.WriteJsonSegment(_inner, buffer);
	}
#endif

	public void WriteEnd()
	{
		Write(Array.Empty<byte>(), 0, 0);
		SegmentProtocol.WriteEndSegment(_inner);
	}

	private static ValueTask WriteMemoryAsync(Stream stream, ReadOnlyMemory<byte> data, CancellationToken ct)
	{
#if NETSTANDARD2_0
        if (MemoryMarshal.TryGetArray(data, out var seg))
            return new ValueTask(stream.WriteAsync(seg.Array!, seg.Offset, seg.Count, ct));
        return new ValueTask(stream.WriteAsync(data.ToArray(), 0, data.Length, ct));
#else
		return stream.WriteAsync(data, ct);
#endif
	}

	public override void Flush() => _inner.Flush();
	public override Task FlushAsync(CancellationToken ct) => _inner.FlushAsync(ct);
	public override bool CanRead => false;
	public override bool CanSeek => false;
	public override bool CanWrite => true;
	public override long Length => throw new NotSupportedException();
	public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
	public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
	public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
	public override void SetLength(long value) => throw new NotSupportedException();
}
