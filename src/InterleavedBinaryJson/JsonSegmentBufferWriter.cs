using System.Buffers;
using System.IO;
using System.Text.Json;

namespace InterleavedBinaryJson;

/// <summary>
/// Emits each committed Utf8JsonWriter buffer as a JSON segment.
/// Utf8JsonWriter.Flush() therefore creates a segment boundary before a binary segment.
/// </summary>
internal sealed class JsonSegmentBufferWriter : IBufferWriter<byte>
{
    private readonly Stream _destination;
    private byte[] _buffer = new byte[16 * 1024];
    private bool _completed;

    public JsonSegmentBufferWriter(Stream destination) => _destination = destination;

    public void Advance(int count)
    {
#if NET8_0_OR_GREATER
        ObjectDisposedException.ThrowIf(_completed, this);
#else
		if (_completed)
			throw new ObjectDisposedException(nameof(JsonSegmentBufferWriter));
#endif

		if (count < 0 || count > _buffer.Length)
            throw new ArgumentOutOfRangeException(nameof(count));

        if (count == 0)
            return;

        SegmentProtocol.WriteJsonSegment(_destination, _buffer.AsSpan(0, count));
    }

    public Memory<byte> GetMemory(int sizeHint = 0)
    {
        EnsureCapacity(sizeHint);
        return _buffer;
    }

    public Span<byte> GetSpan(int sizeHint = 0)
    {
        EnsureCapacity(sizeHint);
        return _buffer;
    }

    public void Complete()
    {
#if NET8_0_OR_GREATER
		ObjectDisposedException.ThrowIf(_completed, this);
#else
		if (_completed)
			throw new ObjectDisposedException(nameof(JsonSegmentBufferWriter));
#endif

		SegmentProtocol.WriteEndSegment(_destination);
        _completed = true;
    }

    private void EnsureCapacity(int sizeHint)
    {
#if NET8_0_OR_GREATER
		ObjectDisposedException.ThrowIf(_completed, this);
#else
		if (_completed)
			throw new ObjectDisposedException(nameof(JsonSegmentBufferWriter));
#endif

		if (sizeHint < 0)
            throw new ArgumentOutOfRangeException(nameof(sizeHint));

        var required = Math.Max(sizeHint, 1);
        if (_buffer.Length < required)
            Array.Resize(ref _buffer, required);
    }
}