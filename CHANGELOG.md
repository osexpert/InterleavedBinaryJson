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
