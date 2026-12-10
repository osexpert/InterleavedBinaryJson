using System.Buffers;
using System.Buffers.Binary;
using System.IO;
using System.Text.Json;
using System.Threading;

namespace InterleavedBinaryJson;

/// <summary>
/// Serializes JSON and binary payloads as interleaved, framed segments.
/// The supplied streams remain open.
/// </summary>
public static class InterleavedJsonSerializer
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
        ArgumentNullException.ThrowIfNull(destination);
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
    /// Deserializes one interleaved message from the source stream.
    /// The supplied stream remains open.
    /// </summary>
    public static T? Deserialize<T>(
        Stream source,
        JsonSerializerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(source);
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
        ArgumentNullException.ThrowIfNull(source);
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
        MaxDepth = options.MaxDepth
    };
}

/// <summary>
/// Internal ambient context used by the converters. The scope is restored after each operation.
/// </summary>
internal sealed class BinarySerializationContext : IDisposable
{
    private static readonly AsyncLocal<BinarySerializationContext?> CurrentSlot = new();

    private readonly BinarySerializationContext? _previous;
    private readonly Stream? _destination;
    private readonly Dictionary<int, byte[]>? _readPayloads;
    private int _nextId;
    private bool _disposed;

    private BinarySerializationContext(Stream? destination, bool reading)
    {
        _destination = destination;
        if (reading)
            _readPayloads = new Dictionary<int, byte[]>();

        _previous = CurrentSlot.Value;
        CurrentSlot.Value = this;
    }

    public static BinarySerializationContext Current =>
        CurrentSlot.Value ?? throw new InvalidOperationException(
            "The binary converter can only be used through InterleavedJsonSerializer.");

    public static BinarySerializationContext BeginWrite(Stream destination) =>
        new(destination, reading: false);

    public static BinarySerializationContext BeginRead() =>
        new(destination: null, reading: true);

    public int WriteBinary(ReadOnlySpan<byte> payload)
    {
        if (_destination is null)
            throw new InvalidOperationException("This is not a serialization context.");

        var id = checked(++_nextId);
        SegmentProtocol.WriteBinarySegment(_destination, id, payload);
        return id;
    }

    public void AddReadPayload(int id, byte[] payload)
    {
        if (_readPayloads is null)
            throw new InvalidOperationException("This is not a deserialization context.");

        if (id <= 0)
            throw new InvalidDataException($"Invalid binary segment ID: {id}.");

        if (!_readPayloads.TryAdd(id, payload))
            throw new InvalidDataException($"Duplicate binary segment ID: {id}.");
    }

    public byte[] TakeReadPayload(int id)
    {
        if (_readPayloads is null)
            throw new InvalidOperationException("This is not a deserialization context.");

        if (!_readPayloads.Remove(id, out var payload))
            throw new InvalidDataException(
                $"JSON refers to binary segment {id}, but that segment has not been read.");

        return payload;
    }

    public void EnsureAllBinaryReferencesConsumed()
    {
        if (_readPayloads is { Count: > 0 })
        {
            var ids = string.Join(", ", _readPayloads.Keys.Order());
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
        ObjectDisposedException.ThrowIf(_completed, this);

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
        ObjectDisposedException.ThrowIf(_completed, this);
        SegmentProtocol.WriteEndSegment(_destination);
        _completed = true;
    }

    private void EnsureCapacity(int sizeHint)
    {
        ObjectDisposedException.ThrowIf(_completed, this);

        if (sizeHint < 0)
            throw new ArgumentOutOfRangeException(nameof(sizeHint));

        var required = Math.Max(sizeHint, 1);
        if (_buffer.Length < required)
            Array.Resize(ref _buffer, required);
    }
}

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
        ArgumentNullException.ThrowIfNull(buffer);
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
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

    public override async ValueTask<int> ReadAsync(
        Memory<byte> buffer,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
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
                    _jsonBytesRemaining = await ReadInt32LengthAsync(cancellationToken)
                        .ConfigureAwait(false);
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

    private void ReadBinarySegment()
    {
        var id = ReadInt32();
        var length = ReadInt64();

        if (length < 0 || length > int.MaxValue)
            throw new InvalidDataException($"Unsupported binary payload length: {length}.");

        var payload = GC.AllocateUninitializedArray<byte>((int)length);
        ReadExactly(_source, payload);
        _context.AddReadPayload(id, payload);
    }

    private async ValueTask ReadBinarySegmentAsync(CancellationToken cancellationToken)
    {
        var id = await ReadInt32Async(cancellationToken).ConfigureAwait(false);
        var length = await ReadInt64Async(cancellationToken).ConfigureAwait(false);

        if (length < 0 || length > int.MaxValue)
            throw new InvalidDataException($"Unsupported binary payload length: {length}.");

        var payload = GC.AllocateUninitializedArray<byte>((int)length);
        await ReadExactlyAsync(_source, payload, cancellationToken).ConfigureAwait(false);
        _context.AddReadPayload(id, payload);
    }

    private byte ReadRequiredByte()
    {
        var value = _source.ReadByte();
        return value < 0
            ? throw new EndOfStreamException("Unexpected end of interleaved message.")
            : (byte)value;
    }

    private async ValueTask<byte> ReadRequiredByteAsync(CancellationToken cancellationToken)
    {
        var one = new byte[1];
        var read = await _source.ReadAsync(one, cancellationToken).ConfigureAwait(false);
        if (read == 0)
            throw new EndOfStreamException("Unexpected end of interleaved message.");
        return one[0];
    }

    private int ReadInt32()
    {
        Span<byte> bytes = stackalloc byte[4];
        ReadExactly(_source, bytes);
        return BinaryPrimitives.ReadInt32BigEndian(bytes);
    }

    private long ReadInt64()
    {
        Span<byte> bytes = stackalloc byte[8];
        ReadExactly(_source, bytes);
        return BinaryPrimitives.ReadInt64BigEndian(bytes);
    }

    private async ValueTask<int> ReadInt32Async(CancellationToken cancellationToken)
    {
        var bytes = new byte[4];
        await ReadExactlyAsync(_source, bytes, cancellationToken).ConfigureAwait(false);
        return BinaryPrimitives.ReadInt32BigEndian(bytes);
    }

    private async ValueTask<long> ReadInt64Async(CancellationToken cancellationToken)
    {
        var bytes = new byte[8];
        await ReadExactlyAsync(_source, bytes, cancellationToken).ConfigureAwait(false);
        return BinaryPrimitives.ReadInt64BigEndian(bytes);
    }

    private int ReadInt32Length()
    {
        var length = ReadInt32();
        if (length < 0)
            throw new InvalidDataException($"Invalid JSON segment length: {length}.");
        return length;
    }

    private async ValueTask<int> ReadInt32LengthAsync(CancellationToken cancellationToken)
    {
        var length = await ReadInt32Async(cancellationToken).ConfigureAwait(false);
        if (length < 0)
            throw new InvalidDataException($"Invalid JSON segment length: {length}.");
        return length;
    }

    private static void ReadExactly(Stream stream, Span<byte> buffer)
    {
        while (!buffer.IsEmpty)
        {
            var read = stream.Read(buffer);
            if (read == 0)
                throw new EndOfStreamException();
            buffer = buffer[read..];
        }
    }

    private static async ValueTask ReadExactlyAsync(
        Stream stream,
        Memory<byte> buffer,
        CancellationToken cancellationToken)
    {
        while (!buffer.IsEmpty)
        {
            var read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0)
                throw new EndOfStreamException();
            buffer = buffer[read..];
        }
    }

    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        _disposed = true;
        base.Dispose(disposing);
    }
}

/// <summary>
/// Wire format:
/// J + Int32BE(json byte count) + JSON bytes
/// B + Int32BE(id) + Int64BE(binary byte count) + binary bytes
/// E
/// </summary>
internal static class SegmentProtocol
{
    public const byte JsonSegment = (byte)'J';
    public const byte BinarySegment = (byte)'B';
    public const byte EndSegment = (byte)'E';

    public static void WriteJsonSegment(Stream stream, ReadOnlySpan<byte> json)
    {
        if (json.Length > int.MaxValue)
            throw new InvalidDataException("JSON segment is too large.");

        stream.WriteByte(JsonSegment);
        WriteInt32(stream, json.Length);
        stream.Write(json);
    }

    public static void WriteBinarySegment(Stream stream, int id, ReadOnlySpan<byte> payload)
    {
        stream.WriteByte(BinarySegment);
        WriteInt32(stream, id);
        WriteInt64(stream, payload.Length);
        stream.Write(payload);
    }

    public static void WriteEndSegment(Stream stream) => stream.WriteByte(EndSegment);

    private static void WriteInt32(Stream stream, int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(bytes, value);
        stream.Write(bytes);
    }

    private static void WriteInt64(Stream stream, long value)
    {
        Span<byte> bytes = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(bytes, value);
        stream.Write(bytes);
    }
}
