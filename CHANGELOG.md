## 0.0.8
- Support `List<byte>`
- Support `string` / `string?` with `BinaryStringSerialization` func (default: all strings inline)
- Rename `MinBinarySegmentSize` to `BinarySerializationThreshold`
- Rename `MaxBinaryPayloadLength` to `BinaryDeserializationLimit`

## 0.0.7
- Change keyword from '$binary' to '$bin' (shorter, just like '$ref')
- Avoid ToArray() on json and payload in NETSTANDARD2.0 (use MemoryMarshal.TryGetArray)

## 0.0.6
- Change to VarUInt32
- Performance tuning
- Match behaviour (limitations) with STJ for ArraySegment and ImmutableArray (fail the same ways if ArraySegment<byte>.Array is null or ImmutableArray<byte>.IsDefault = true)
- Fix default serialization of ArraySegment<byte> and ImmutableArray<byte>: serialize as array, not base64.

## 0.0.5
- Change serialization to use a stream, to support Async serialization.
- Add BinaryJsonSerializerOptions
- Roundtrip ImmutableArray.Default as null

## 0.0.4
Add support:
- `ReadOnlySequence<byte>`
- `ImmutableArray<byte>`

## 0.0.3
* Support netstandard2.0
* Rename serializer to BinaryJsonSerializer

## 0.0.2
* Add Deserialize with Type instead of <T>
* Use 7bit VarInt

## 0.0.1
* First release.
