# InterleavedBinaryJson

A prototype serializer for .NET 10 that writes JSON and binary payloads as interleaved stream segments.

## API

```csharp
InterleavedJsonSerializer.Serialize(stream, value, options);
var value = InterleavedJsonSerializer.Deserialize<MyType>(stream, options);

// Async input is supported too:
var value = await InterleavedJsonSerializer.DeserializeAsync<MyType>(stream, options);
```

The stream is left open. Serialization is currently synchronous; see limitations below.

## Wire format

All integers are big-endian.

| Segment | Layout |
|---|---|
| JSON (`J`) | `J` + `Int32 JSON length` + JSON UTF-8 bytes |
| Binary (`B`) | `B` + `Int32 ID` + `Int64 payload length` + payload bytes |
| End (`E`) | `E` |

A typical message can look like:

```text
J | ... {"Name":"demo","Image":
B | id=1 | length | <image bytes>
J | ... {"$binary":1},"Document":
B | id=2 | length | <document bytes>
J | ... {"$binary":2}}
E
```

JSON segments are concatenated by the read stream. Binary segments are consumed by that stream and registered by ID before the following JSON bytes are made available to `System.Text.Json`.

The IDs start at 1 for each message. Every occurrence gets a new ID; there is no deduplication.

## Supported binary CLR types

The converter factory currently handles:

- `byte[]`
- `Memory<byte>`
- `ReadOnlyMemory<byte>`
- `ArraySegment<byte>`
- `System.BinaryData`

Null reference values remain JSON `null`. Empty binary values still get a binary segment.

This is an explicit list of CLR types, not a universal hook into every custom converter that might happen to emit Base64. Add another converter if an application-specific type has Base64 semantics.

## Important implementation notes

- A binary converter calls `Utf8JsonWriter.Flush()` before writing the binary frame. This commits all preceding JSON bytes before the binary segment is written.
- The writer's `IBufferWriter<byte>` emits each committed JSON buffer as a `J` segment.
- The read-side stream hides segment headers and binary bytes from `System.Text.Json`. When it encounters a `B` segment, it reads and stores the payload by ID, then continues until it can return JSON bytes.
- This means `Utf8JsonReader` read-ahead is safe: binary frames encountered during read-ahead are already registered by ID before the corresponding converter resolves its JSON reference.
- The reader drains to the `E` segment after deserialization and rejects unreferenced binary segments.

## Limitations / production hardening

- Serialization is synchronous. `JsonConverter.Write` is synchronous, so it cannot `await` writes to the destination stream. Async deserialization is supported.
- The current reader allocates each binary payload as a `byte[]`, which is required for `byte[]` results and convenient for the other supported types.
- Add configurable maximum JSON/binary segment sizes before accepting untrusted streams.
- The format is a custom binary protocol, not JSON by itself. Both ends must use this serializer.
- A failed serialization can leave a partial message without an `E` terminator.
- This is a starter implementation; run the included MSTest suite and review it against your exact runtime/options before production use.

## Tests

```bash
dotnet test
```
