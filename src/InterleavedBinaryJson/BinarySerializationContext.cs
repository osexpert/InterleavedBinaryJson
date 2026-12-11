using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;

namespace InterleavedBinaryJson;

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
            "The binary converter can only be used through InterleavedBinaryJsonSerializer.");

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