# InterleavedBinaryJson

A serializer that writes JSON and binary payloads as interleaved, framed stream segments. Large `byte[]`-like values are sent as raw bytes instead of Base64 inside the JSON, and the JSON only contains a small `{"$bin":id}` reference.

## API

```csharp
// Write
BinaryJsonSerializer.Serialize(stream, value);
await BinaryJsonSerializer.SerializeAsync(stream, value, cancellationToken: ct);

// Read
var value = BinaryJsonSerializer.Deserialize<MyType>(stream);
var value = await BinaryJsonSerializer.DeserializeAsync<MyType>(stream, cancellationToken: ct);
```

All methods take optional `JsonSerializerOptions` and `BinaryJsonSerializerOptions`. Non-generic `Deserialize`/`DeserializeAsync` overloads taking a `Type` exist as well.

- The stream is left open.
- One call reads or writes exactly one message, up to and including the `E` segment. Several messages can be written to, and read from, the same stream one after another.
- `SerializeAsync` uses asynchronous I/O on the destination stream and supports cancellation. The JSON conversion itself is synchronous, since `System.Text.Json` converters are synchronous.

## Options

```csharp
var binOptions = new BinaryJsonSerializerOptions
{
    BinarySerializationThreshold = 50,                        // default, 50 bytes
    BinaryDeserializationLimit = 1024 * 1024 * 256,           // default, 256 MB
    BinaryStringSerialization = null,                         // default: all strings inline
};
```

| Option | Meaning |
|---|---|
| `BinarySerializationThreshold` | Byte arrays smaller than this (in bytes) are written as an ordinary inline Base64 JSON string. Framing overhead makes a binary segment larger than Base64 for small payloads; the crossover is around 50 bytes. |
| `BinaryDeserializationLimit` | Largest single binary payload (in bytes). The reader rejects larger frames before allocating anything, so a corrupt or hostile stream cannot make it allocate gigabytes. |
| `BinaryStringSerialization` | Optional `Func<string, bool>` that decides whether a string should be written as an interleaved binary segment (`{"$bin":id}`) instead of inline JSON. Default: `null` (all strings inline). Return `true` for strings that should use binary segments. |

## Wire format

All integers are 32-bit unsigned, written as 7-bit VarInts (1–5 bytes).

| Segment | Layout |
|---|---|
| JSON (`J`) | `J` + `VarUInt32 JSON length` + JSON UTF-8 bytes |
| Binary (`B`) | `B` + `VarUInt32 ID` + `VarUInt32 payload length` + payload bytes |
| End (`E`) | `E` |

Rules:

- Binary segments are always written **before** the `J` segment that contains their `{"$bin":id}` reference. JSON that precedes the reference in the same `J` segment is written after the binary segment.
- IDs start at 1 for each message. Every occurrence gets a new ID; there is no deduplication.
- The reader accepts any interleaving as long as each binary segment arrives before the JSON that refers to it.

Example: serializing a root `byte[] { 1, 2, 3 }` with `BinarySerializationThreshold = 0`:

```text
42 01 03 01 02 03                              B, id=1, length=3, payload 01 02 03
4A 0D 7B 22 24 62 69 6E 22 3A 31 7D   J, length=12, {"$bin":1}
45                                             E
```

A typical object with two large properties is written as:

```text
B | id=1 | length | <image bytes>
B | id=2 | length | <document bytes>
J | length | {"Name":"demo","Image":{"$bin":1},"Document":{"$bin":2}}
E
```

The number and size of `J` segments depends on when `System.Text.Json` flushes its buffer (`JsonSerializerOptions.DefaultBufferSize`), not on the object structure.

## Supported CLR types

- `byte[]`
- `Memory<byte>`
- `ReadOnlyMemory<byte>`
- `ArraySegment<byte>`
- `System.BinaryData`
- `ReadOnlySequence<byte>` (multi-segment sequences are copied on write)
- `ImmutableArray<byte>` (net8.0 and later only)
- `List<byte>`
- `string` / `string?` - inline JSON by default. Set `BinaryStringSerialization` to a `Func<string, bool>` that returns `true` for strings that should use an interleaved binary segment. `null` serializes as JSON `null`.

`null` remains JSON `null`.

This is an explicit list of CLR types, not a hook into every custom converter that happens to emit Base64. Add another converter if an application-specific type has Base64 semantics.

## How it works

- **Writing:** the serializer wraps the destination in an `InterleavingWriteStream` and hands it to `System.Text.Json`. When a converter meets a large payload, it queues a reference to the bytes on that stream and writes `{"$bin":id}`. Whenever `System.Text.Json` flushes a buffer to the stream, all queued binaries are written first as `B` segments, then the JSON buffer as one `J` segment.
- **Reading:** `JsonSegmentReadStream` hides segment headers from `System.Text.Json`. When it meets a `B` segment it reads the payload into a `byte[]` and registers it by ID, then continues until it has JSON bytes to return. A converter resolves `{"$bin":id}` from that registry.
- After deserialization the reader drains the stream to the `E` segment and rejects binary segments that no JSON referred to.

## Errors

| Exception | When |
|---|---|
| `InvalidDataException` | Unknown segment type, negative length, payload larger than `MaxBinaryPayloadLength`, invalid or duplicate ID, reference to a missing binary segment, binary segment never referenced. |
| `EndOfStreamException` | The stream ends inside a header, a payload or before `E`. |
| `FormatException` | A VarInt is incomplete, longer than 5 bytes or outside the `int` range. |
| `InvalidOperationException` | A binary converter is used outside `BinaryJsonSerializer`. |

## Limitations

- The format is a custom binary protocol, not JSON by itself. Both ends must use this serializer.
- **Do not modify the data while a serialization is running.** Payloads are queued by reference, not copied, so the bytes must stay unchanged until `Serialize`/`SerializeAsync` has completed.
- Each binary payload is read into memory as a `byte[]`, on the read side one whole payload at a time. Payloads are not streamed.
- A failed serialization can leave a partial message without an `E` terminator.
- Headers are read one byte at a time. For unbuffered sources (`NetworkStream`, an unbuffered `FileStream`), wrap the stream in a `BufferedStream`. When several messages share a stream, use the same `BufferedStream` instance for all of them, since it can read ahead past `E`.
- Supported targets are `netstandard2.0`, `netstandard2.1` and `net8.0` or later.

## Differences from STJ

- STJ supports serialization of `ImmutableArray<byte>`, but not deserialization. We support both.
- We support both serialization and deserialization of `ReadOnlySequence<byte>`. STJ does not.
- We can deserialize multiple sequential messages from the same stream, since the end marker (`E`) delimit each message. STJ read past the end of the message and fail.
