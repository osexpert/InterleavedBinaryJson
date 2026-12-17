using System.Buffers;
using System.Collections.Immutable;
using System.Text.Json;

namespace InterleavedBinaryJson.Tests;

[TestClass]
public sealed class BinaryJsonSerializerTestsAsync
{
	// Must match BinaryJsonConverterFactory.MinBinarySegmentSize (50).
	private const int Threshold = 50;

	// ---------- Helpers ----------

	private static byte[] RandomBytes(int length, int seed = 1)
	{
		var bytes = new byte[length];
		new Random(seed).NextBytes(bytes);
		return bytes;
	}

	private static byte[] SerializeSync<T>(T value)
	{
		var stream = new MemoryStream();
		BinaryJsonSerializer.Serialize(stream, value);
		return stream.ToArray();
	}

	private static async Task<byte[]> SerializeAsyncToBytes<T>(T value)
	{
		var stream = new MemoryStream();
		await BinaryJsonSerializer.SerializeAsync(stream, value);
		return stream.ToArray();
	}

	private static T? DeserializeSync<T>(byte[] bytes)
	{
		var stream = new MemoryStream(bytes);
		return BinaryJsonSerializer.Deserialize<T>(stream);
	}

	private static async Task<T?> DeserializeAsyncFromBytes<T>(byte[] bytes)
	{
		var stream = new MemoryStream(bytes);
		return await BinaryJsonSerializer.DeserializeAsync<T>(stream);
	}

	private static byte[] Varint(int value)
	{
		var bytes = new byte[VarInt.MaxBytes];
		VarInt.WriteInt32(bytes, value);
		return bytes.ToArray();
	}

	private static byte[] JsonFrame(string json)
	{
		var jsonBytes = System.Text.Encoding.UTF8.GetBytes(json);
		return new[] { (byte)'J' }.Concat(Varint(jsonBytes.Length)).Concat(jsonBytes).ToArray();
	}

	private static byte[] BinaryFrame(int id, byte[] payload) =>
		new[] { (byte)'B' }.Concat(Varint(id)).Concat(Varint(payload.Length)).Concat(payload).ToArray();

	private static readonly byte[] End = { (byte)'E' };

	// ---------- Models ----------

	public sealed class AllTypes
	{
		public string? Name { get; set; }
		public byte[]? Bytes { get; set; }
		public Memory<byte> Memory { get; set; }
		public ReadOnlyMemory<byte> ReadOnlyMemory { get; set; }
		public ArraySegment<byte> Segment { get; set; }
		public BinaryData? Data { get; set; }
		public ReadOnlySequence<byte> Sequence { get; set; }
		public ImmutableArray<byte> Immutable { get; set; }
	}

	public sealed class Mixed
	{
		public byte[]? Small { get; set; }
		public byte[]? Large { get; set; }
		public byte[]? Nothing { get; set; }
		public List<byte[]>? Many { get; set; }
	}

	private static AllTypes CreateAllTypes(int size)
	{
		var segmentBuffer = RandomBytes(size + 20, seed: 7);
		return new AllTypes
		{
			Name = "all types",
			Bytes = RandomBytes(size, seed: 2),
			Memory = RandomBytes(size, seed: 3),
			ReadOnlyMemory = RandomBytes(size, seed: 4),
			Segment = new ArraySegment<byte>(segmentBuffer, 10, size),
			Data = BinaryData.FromBytes(RandomBytes(size, seed: 5)),
			Sequence = new ReadOnlySequence<byte>(RandomBytes(size, seed: 6)),
			Immutable = ImmutableArray.Create(RandomBytes(size, seed: 8)),
		};
	}

	private static void AssertAllTypesEqual(AllTypes expected, AllTypes? actual)
	{
		Assert.IsNotNull(actual);
		Assert.AreEqual(expected.Name, actual.Name);
		CollectionAssert.AreEqual(expected.Bytes, actual.Bytes);
		CollectionAssert.AreEqual(expected.Memory.ToArray(), actual.Memory.ToArray());
		CollectionAssert.AreEqual(expected.ReadOnlyMemory.ToArray(), actual.ReadOnlyMemory.ToArray());
		CollectionAssert.AreEqual(expected.Segment.ToArray(), actual.Segment.ToArray());
		CollectionAssert.AreEqual(expected.Data!.ToArray(), actual.Data!.ToArray());
		CollectionAssert.AreEqual(expected.Sequence.ToArray(), actual.Sequence.ToArray());
		CollectionAssert.AreEqual(expected.Immutable.ToArray(), actual.Immutable.ToArray());
	}

	// ---------- Roundtrip: root byte[] ----------

	[TestMethod]
	[DataRow(0)]
	[DataRow(1)]
	[DataRow(Threshold - 1)]
	[DataRow(Threshold)]
	[DataRow(Threshold + 1)]
	[DataRow(1000)]
	[DataRow(100_000)]
	public async Task RootByteArray_RoundtripsAsync(int size)
	{
		var payload = RandomBytes(size);

		var bytes = await SerializeAsyncToBytes(payload);
		var result = await DeserializeAsyncFromBytes<byte[]>(bytes);

		CollectionAssert.AreEqual(payload, result);
	}

	[TestMethod]
	[DataRow(0)]
	[DataRow(1)]
	[DataRow(Threshold - 1)]
	[DataRow(Threshold)]
	[DataRow(Threshold + 1)]
	[DataRow(1000)]
	[DataRow(100_000)]
	public void RootByteArray_RoundtripsSync(int size)
	{
		var payload = RandomBytes(size);

		var bytes = SerializeSync(payload);
		var result = DeserializeSync<byte[]>(bytes);

		CollectionAssert.AreEqual(payload, result);
	}

	[TestMethod]
	public async Task RootByteArray_FiveMegabytes_RoundtripsAsync()
	{
		var payload = RandomBytes(5 * 1024 * 1024);

		var bytes = await SerializeAsyncToBytes(payload);
		var result = await DeserializeAsyncFromBytes<byte[]>(bytes);

		CollectionAssert.AreEqual(payload, result);
	}

	// ---------- Roundtrip: all types ----------

	[TestMethod]
	[DataRow(10)]
	[DataRow(1000)]
	public async Task AllByteTypes_RoundtripAsync(int size)
	{
		var original = CreateAllTypes(size);

		var bytes = await SerializeAsyncToBytes(original);
		var result = await DeserializeAsyncFromBytes<AllTypes>(bytes);

		AssertAllTypesEqual(original, result);
	}

	[TestMethod]
	[DataRow(10)]
	[DataRow(1000)]
	public void AllByteTypes_RoundtripSync(int size)
	{
		var original = CreateAllTypes(size);

		var bytes = SerializeSync(original);
		var result = DeserializeSync<AllTypes>(bytes);

		AssertAllTypesEqual(original, result);
	}

	[TestMethod]
	public async Task MixedSmallLargeNullAndManyItems_RoundtripAsync()
	{
		var original = new Mixed
		{
			Small = RandomBytes(10),
			Large = RandomBytes(5000),
			Nothing = null,
			Many = Enumerable.Range(0, 30).Select(i => RandomBytes(200, seed: i)).ToList(),
		};

		var bytes = await SerializeAsyncToBytes(original);
		var result = await DeserializeAsyncFromBytes<Mixed>(bytes);

		Assert.IsNotNull(result);
		CollectionAssert.AreEqual(original.Small, result.Small);
		CollectionAssert.AreEqual(original.Large, result.Large);
		Assert.IsNull(result.Nothing);
		Assert.AreEqual(original.Many!.Count, result.Many!.Count);
		for (var i = 0; i < original.Many.Count; i++)
			CollectionAssert.AreEqual(original.Many[i], result.Many[i]);
	}

	// ---------- Sync and async is compatible ----------

	[TestMethod]
	public async Task SyncWritten_CanBeReadAsync()
	{
		var original = CreateAllTypes(1000);

		var bytes = SerializeSync(original);
		var result = await DeserializeAsyncFromBytes<AllTypes>(bytes);

		AssertAllTypesEqual(original, result);
	}

	[TestMethod]
	public async Task AsyncWritten_CanBeReadSync()
	{
		var original = CreateAllTypes(1000);

		var bytes = await SerializeAsyncToBytes(original);
		var result = DeserializeSync<AllTypes>(bytes);

		AssertAllTypesEqual(original, result);
	}

	// ---------- Wire-format ----------

	[TestMethod]
	public async Task LargePayload_BinaryFrameComesBeforeJson()
	{
		var bytes = await SerializeAsyncToBytes(RandomBytes(1000));

		Assert.AreEqual((byte)'B', bytes[0]);
		Assert.AreEqual((byte)'E', bytes[bytes.Length - 1]);// ^1]);
	}

	[TestMethod]
	public async Task SmallPayload_IsInlineBase64WithoutBinaryFrame()
	{
		var bytes = await SerializeAsyncToBytes(RandomBytes(10));

		Assert.AreEqual((byte)'J', bytes[0]);
		Assert.DoesNotContain((byte)'B', bytes.Take(1));
		Assert.AreEqual((byte)'E', bytes[bytes.Length - 1]);//^1]);
	}

	// ---------- Streams ----------

	[TestMethod]
	public async Task Streams_StayOpen_AndAreConsumedToEnd()
	{
		var destination = new MemoryStream();
		await BinaryJsonSerializer.SerializeAsync(destination, RandomBytes(1000));
		Assert.IsTrue(destination.CanWrite);

		destination.Position = 0;
		await BinaryJsonSerializer.DeserializeAsync<byte[]>(destination);

		Assert.IsTrue(destination.CanRead);
		Assert.AreEqual(destination.Length, destination.Position);
	}

	[TestMethod]
	public async Task MultipleMessagesOnOneStream_AreReadBackInOrder()
	{
		// BSTJ _does_ know the end (E), BUT since the read stream buffer read fixed amount per read,  then we can read past the E.
		// Since STJ has similar limitation...I think this is fine (no better, no worse).
//		return Assert.ThrowsExactlyAsync<InvalidDataException>(async () =>
			{
			var first = RandomBytes(1000, seed: 1);
			var second = RandomBytes(10, seed: 2);
			var third = RandomBytes(5000, seed: 3);

			var stream = new MemoryStream();
			await BinaryJsonSerializer.SerializeAsync(stream, first);
			await BinaryJsonSerializer.SerializeAsync(stream, second);
			await BinaryJsonSerializer.SerializeAsync(stream, third);

			stream.Position = 0;
			var firstResult = await BinaryJsonSerializer.DeserializeAsync<byte[]>(stream);
			var secondResult = await BinaryJsonSerializer.DeserializeAsync<byte[]>(stream);
			var thirdResult = await BinaryJsonSerializer.DeserializeAsync<byte[]>(stream);

			CollectionAssert.AreEqual(first, firstResult);
			CollectionAssert.AreEqual(second, secondResult);
			CollectionAssert.AreEqual(third, thirdResult);
		}
		//);
	}

	[TestMethod]
	public Task MultipleMessagesOnOneStream_AreReadBackInOrder_STJ()
	{
		// STJ does not know the end of the JSON, and can read past when desser.
		return Assert.ThrowsExactlyAsync<JsonException>(async () =>
		{
			var first = RandomBytes(1000, seed: 1);
			var second = RandomBytes(10, seed: 2);
			var third = RandomBytes(5000, seed: 3);

			var stream = new MemoryStream();
			await JsonSerializer.SerializeAsync(stream, first);
			await JsonSerializer.SerializeAsync(stream, second);
			await JsonSerializer.SerializeAsync(stream, third);

			stream.Position = 0;
			var firstResult = await JsonSerializer.DeserializeAsync<byte[]>(stream);
			var secondResult = await JsonSerializer.DeserializeAsync<byte[]>(stream);
			var thirdResult = await JsonSerializer.DeserializeAsync<byte[]>(stream);

			CollectionAssert.AreEqual(first, firstResult);
			CollectionAssert.AreEqual(second, secondResult);
			CollectionAssert.AreEqual(third, thirdResult);
		});
	}

	[TestMethod]
	public async Task OneByteAtATimeSource_RoundtripsAsync()
	{
		var original = CreateAllTypes(1000);
		var bytes = await SerializeAsyncToBytes(original);

		var slowStream = new OneByteReadStream(new MemoryStream(bytes));
		var result = await BinaryJsonSerializer.DeserializeAsync<AllTypes>(slowStream);

		AssertAllTypesEqual(original, result);
	}

	[TestMethod]
	public void OneByteAtATimeSource_RoundtripsSync()
	{
		var original = CreateAllTypes(1000);
		var bytes = SerializeSync(original);

		var slowStream = new OneByteReadStream(new MemoryStream(bytes));
		var result = BinaryJsonSerializer.Deserialize<AllTypes>(slowStream);

		AssertAllTypesEqual(original, result);
	}

	[TestMethod]
	public async Task AsyncApis_NeverUseSynchronousStreamCalls()
	{
		var original = CreateAllTypes(1000);
		var inner = new MemoryStream();
		var asyncOnly = new AsyncOnlyStream(inner);

		await BinaryJsonSerializer.SerializeAsync(asyncOnly, original);

		inner.Position = 0;
		var result = await BinaryJsonSerializer.DeserializeAsync<AllTypes>(asyncOnly);

		AssertAllTypesEqual(original, result);
	}

	// ---------- Concurrency ----------

	[TestMethod]
	public async Task ConcurrentSerializations_DoNotInterfere()
	{
		var tasks = Enumerable.Range(0, 20).Select(async i =>
		{
			var payload = RandomBytes(1000 + i * 100, seed: i);

			var bytes = await SerializeAsyncToBytes(payload);
			var result = await DeserializeAsyncFromBytes<byte[]>(bytes);

			CollectionAssert.AreEqual(payload, result);
		});

		await Task.WhenAll(tasks);
	}

	// ---------- Exceptions ----------

	[TestMethod]
	public async Task SerializeAsync_WithCancelledToken_Throws()
	{
		using var cts = new CancellationTokenSource();
		cts.Cancel();

		await Assert.ThrowsAsync<OperationCanceledException>(() =>
			BinaryJsonSerializer.SerializeAsync(new MemoryStream(), RandomBytes(1000), cancellationToken: cts.Token));
	}

	[TestMethod]
	public async Task DeserializeAsync_WithCancelledToken_Throws()
	{
		var bytes = await SerializeAsyncToBytes(RandomBytes(1000));
		using var cts = new CancellationTokenSource();
		cts.Cancel();

		await Assert.ThrowsAsync<OperationCanceledException>(async () =>
			await BinaryJsonSerializer.DeserializeAsync<byte[]>(new MemoryStream(bytes), cancellationToken: cts.Token));
	}

	// ---------- invalid data ----------

	[TestMethod]
	public async Task MissingEndSegment_ThrowsEndOfStream()
	{
		var bytes = await SerializeAsyncToBytes(RandomBytes(1000));
		//		var truncated = bytes[..^1];
		var truncated = new byte[bytes.Length - 1];
		Array.Copy(bytes, truncated, truncated.Length);

		await Assert.ThrowsAsync<IOException>(() => DeserializeAsyncFromBytes<byte[]>(truncated));
		Assert.Throws<IOException>(() => DeserializeSync<byte[]>(truncated));
	}

	[TestMethod]
	public async Task TruncatedInsideBinaryPayload_ThrowsEndOfStream()
	{
		var bytes = await SerializeAsyncToBytes(RandomBytes(1000));
		//var truncated = bytes[..500];
		var truncated = new byte[500];
		Array.Copy(bytes, truncated, 500);

		await Assert.ThrowsAsync<IOException>(() => DeserializeAsyncFromBytes<byte[]>(truncated));
		Assert.Throws<IOException>(() => DeserializeSync<byte[]>(truncated));
	}

	[TestMethod]
	public async Task UnknownSegmentType_ThrowsInvalidData()
	{
		var bytes = new[] { (byte)'X' };

		await Assert.ThrowsAsync<InvalidDataException>(() => DeserializeAsyncFromBytes<byte[]>(bytes));
		Assert.Throws<InvalidDataException>(() => DeserializeSync<byte[]>(bytes));
	}

	[TestMethod]
	public async Task ReferenceToMissingBinary_ThrowsInvalidData()
	{
		var bytes = JsonFrame("{\"$binary\":7}").Concat(End).ToArray();

		await Assert.ThrowsAsync<InvalidDataException>(() => DeserializeAsyncFromBytes<byte[]>(bytes));
		Assert.Throws<InvalidDataException>(() => DeserializeSync<byte[]>(bytes));
	}

	[TestMethod]
	public async Task UnreferencedBinary_ThrowsInvalidData()
	{
		var bytes = BinaryFrame(1, new byte[] { 1, 2, 3 })
			.Concat(JsonFrame("null"))
			.Concat(End)
			.ToArray();

		await Assert.ThrowsAsync<InvalidDataException>(() => DeserializeAsyncFromBytes<byte[]>(bytes));
		Assert.Throws<InvalidDataException>(() => DeserializeSync<byte[]>(bytes));
	}

	[TestMethod]
	public async Task DuplicateBinaryId_ThrowsInvalidData()
	{
		var payload = new byte[] { 1, 2, 3 };
		var bytes = BinaryFrame(1, payload)
			.Concat(BinaryFrame(1, payload))
			.Concat(JsonFrame("{\"$binary\":1}"))
			.Concat(End)
			.ToArray();

		await Assert.ThrowsAsync<InvalidDataException>(() => DeserializeAsyncFromBytes<byte[]>(bytes));
		Assert.Throws<InvalidDataException>(() => DeserializeSync<byte[]>(bytes));
	}

	// ---------- Test-streams ----------

	/// <summary>Returns max one byte per read</summary>
	private sealed class OneByteReadStream : Stream
	{
		private readonly Stream _inner;
		public OneByteReadStream(Stream inner) => _inner = inner;

		public override int Read(byte[] buffer, int offset, int count) =>
			_inner.Read(buffer, offset, Math.Min(1, count));

		public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) =>
			_inner.ReadAsync(buffer, offset, Math.Min(1, count), ct);

		public override bool CanRead => true;
		public override bool CanSeek => false;
		public override bool CanWrite => false;
		public override long Length => throw new NotSupportedException();
		public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
		public override void Flush() { }
		public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
		public override void SetLength(long value) => throw new NotSupportedException();
		public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
	}

	/// <summary>Thrown on all sync read/write-calls, so that async-paths as by accident blocks, will fail.</summary>
	private sealed class AsyncOnlyStream : Stream
	{
		private readonly Stream _inner;
		public AsyncOnlyStream(Stream inner) => _inner = inner;

		public override int Read(byte[] buffer, int offset, int count) =>
			throw new InvalidOperationException("Sync Read.");

		public override void Write(byte[] buffer, int offset, int count) =>
			throw new InvalidOperationException("Sync Write.");

		public override int ReadByte() =>
			throw new InvalidOperationException("Sync ReadByte.");

		public override void WriteByte(byte value) =>
			throw new InvalidOperationException("Sync WriteByte.");

		public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct) =>
			_inner.ReadAsync(buffer, offset, count, ct);

#if NET48
#else
		public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default) =>
			_inner.ReadAsync(buffer, ct);

		public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken ct = default) =>
			_inner.WriteAsync(buffer, ct);

#endif


		public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken ct) =>
			_inner.WriteAsync(buffer, offset, count, ct);


		public override Task FlushAsync(CancellationToken ct) => _inner.FlushAsync(ct);

		public override bool CanRead => true;
		public override bool CanSeek => false;
		public override bool CanWrite => true;
		public override long Length => throw new NotSupportedException();
		public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
		public override void Flush() { }
		public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
		public override void SetLength(long value) => throw new NotSupportedException();
	}
}
