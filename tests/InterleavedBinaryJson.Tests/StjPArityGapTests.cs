using System;
using System.Buffers;
using System.IO;
using System.Threading.Tasks;
using System.Linq;
#if NET8_0_OR_GREATER
using System.Collections.Immutable;
#endif
using System.Text;
using System.Text.Json;

namespace InterleavedBinaryJson.Tests;

/// <summary>
/// Each test compares BinaryJsonSerializer (BSTJ) against System.Text.Json (STJ) for the same value/JSON:
/// same result, or same exception type. STJ is the reference, so a failing test = a parity gap in BSTJ.
/// All tests run both sync and async. No handcrafted frames, so they are independent of the VarInt format.
/// </summary>
[TestClass]
public sealed class StjParityGapTests
{
	public sealed class ByteArrayH { public byte[]? V { get; set; } }
	public sealed class MemoryH { public Memory<byte> V { get; set; } }
	public sealed class ReadOnlyMemoryH { public ReadOnlyMemory<byte> V { get; set; } }
	public sealed class ArraySegmentH { public ArraySegment<byte> V { get; set; } }
#if NET8_0_OR_GREATER
	public sealed class ImmutableArrayH { public ImmutableArray<byte> V { get; set; } }
#endif
	public sealed class BinaryDataH { public BinaryData? V { get; set; } }
	public sealed class NullableMemoryH { public Memory<byte>? V { get; set; } }
	public sealed class NullableReadOnlyMemoryH { public ReadOnlyMemory<byte>? V { get; set; } }
	public sealed class NullableArraySegmentH { public ArraySegment<byte>? V { get; set; } }
#if NET8_0_OR_GREATER
	public sealed class NullableImmutableArrayH { public ImmutableArray<byte>? V { get; set; } }
#endif

	// ---------- outcome (result or exception type) ----------

	private static string Describe(object? holder)
	{
#if NET48
		static string Hex(ReadOnlySpan<byte> b) => b.IsEmpty ? "empty" : BitConverter.ToString(b.ToArray()).Replace("-", "");
#else
		static string Hex(ReadOnlySpan<byte> b) => b.IsEmpty ? "empty" : Convert.ToHexString(b);
#endif
		return holder switch
		{
			null => "null-holder",
			ByteArrayH h => h.V is null ? "null" : Hex(h.V),
			MemoryH h => Hex(h.V.Span),
			ReadOnlyMemoryH h => Hex(h.V.Span),
			ArraySegmentH h => h.V.Array is null ? "default" : Hex(h.V.AsSpan()),
#if NET8_0_OR_GREATER
			ImmutableArrayH h => h.V.IsDefault ? "default" : Hex(h.V.AsSpan()),
#endif
			BinaryDataH h => h.V is null ? "null" : Hex(h.V.ToMemory().Span),
			NullableMemoryH h => h.V is null ? "null" : Hex(h.V.Value.Span),
			NullableReadOnlyMemoryH h => h.V is null ? "null" : Hex(h.V.Value.Span),
			NullableArraySegmentH h => h.V is null ? "null" : Hex(h.V.Value.AsSpan()),
#if NET8_0_OR_GREATER
			NullableImmutableArrayH h => h.V is null ? "null" : h.V.Value.IsDefault ? "default" : Hex(h.V.Value.AsSpan()),
#endif
			_ => throw new InvalidOperationException()
		};
	}

	private static async Task<string> Outcome(Func<Task<string>> action)
	{
		try { return "ok: " + await action(); }
		catch (Exception ex) { return "throws: " + ex.GetType().Name; }
	}

	// ---------- writing ----------

	private static string StjWrite<T>(T value) => Encoding.UTF8.GetString(JsonSerializer.SerializeToUtf8Bytes(value));

	private static string BstjWriteSync<T>(T value)
	{
		using var stream = new MemoryStream();
		BinaryJsonSerializer.Serialize(stream, value);
		return TestHelpers.ExtractJson(stream.ToArray());
	}

	private static async Task<string> BstjWriteAsync<T>(T value)
	{
		using var stream = new MemoryStream();
		await BinaryJsonSerializer.SerializeAsync(stream, value);
		return TestHelpers.ExtractJson(stream.ToArray());
	}

	/// <summary>Small values (below MinBinarySegmentSize): the JSON text must be identical to STJ.</summary>
	private static async Task AssertWriteParity<T>(T value)
	{
		var stj = await Outcome(() => Task.FromResult(StjWrite(value)));
		var bstjSync = await Outcome(() => Task.FromResult(BstjWriteSync(value)));
		var bstjAsync = await Outcome(() => BstjWriteAsync(value));

		Assert.AreEqual(stj, bstjSync, "BSTJ Serialize (sync) != STJ");
		Assert.AreEqual(stj, bstjAsync, "BSTJ SerializeAsync != STJ");
	}

	// ---------- roundtrip (also for large values, where the wire format intentionally differs) ----------

	private static async Task AssertRoundtripParity<T>(T value)
	{
		var stj = await Outcome(() => Task.FromResult(Describe(JsonSerializer.Deserialize<T>(JsonSerializer.SerializeToUtf8Bytes(value)))));

		var bstjSync = await Outcome(() =>
		{
			using var stream = new MemoryStream();
			BinaryJsonSerializer.Serialize(stream, value);
			stream.Position = 0;
			return Task.FromResult(Describe(BinaryJsonSerializer.Deserialize<T>(stream)));
		});

		var bstjAsync = await Outcome(async () =>
		{
			using var stream = new MemoryStream();
			await BinaryJsonSerializer.SerializeAsync(stream, value);
			stream.Position = 0;
			return Describe(await BinaryJsonSerializer.DeserializeAsync<T>(stream));
		});

		Assert.AreEqual(stj, bstjSync, "BSTJ roundtrip (sync) != STJ");
		Assert.AreEqual(stj, bstjAsync, "BSTJ roundtrip (async) != STJ");
	}

	// ---------- reading: same JSON in, same outcome out ----------

	/// <summary>Builds a BSTJ message containing exactly this JSON, without knowing the wire format.</summary>
	private static byte[] BstjWireFor(string json)
	{
		using var doc = JsonDocument.Parse(json);
		using var stream = new MemoryStream();
		BinaryJsonSerializer.Serialize(stream, doc.RootElement);
		return stream.ToArray();
	}

	private static async Task AssertReadParity<T>(string json)
	{
		var wire = BstjWireFor(json);

		var stj = await Outcome(() => Task.FromResult(Describe(JsonSerializer.Deserialize<T>(json))));
		var bstjSync = await Outcome(() => Task.FromResult(Describe(BinaryJsonSerializer.Deserialize<T>(new MemoryStream(wire)))));
		var bstjAsync = await Outcome(async () => Describe(await BinaryJsonSerializer.DeserializeAsync<T>(new MemoryStream(wire))));

		Assert.AreEqual(stj, bstjSync, $"BSTJ Deserialize (sync) != STJ for {json}");
		Assert.AreEqual(stj, bstjAsync, $"BSTJ DeserializeAsync != STJ for {json}");
	}

	private static byte[] Data(int length)
	{
		var bytes = new byte[length];
		new Random(length).NextBytes(bytes);
		return bytes;
	}

	private const int Small = 3;
	private const int Large = 500; // above MinBinarySegmentSize (50)

	// =====================================================================
	// WRITING: small values, the JSON text must equal STJ
	// =====================================================================

	[TestMethod] public Task Write_ByteArray_Null() => AssertWriteParity(new ByteArrayH { V = null });
	[TestMethod] public Task Write_ByteArray_Empty() => AssertWriteParity(new ByteArrayH { V = Array.Empty<byte>() });
	[TestMethod] public Task Write_ByteArray_Small() => AssertWriteParity(new ByteArrayH { V = Data(Small) });

	[TestMethod] public Task Write_Memory_Default() => AssertWriteParity(new MemoryH());
	[TestMethod] public Task Write_Memory_Small() => AssertWriteParity(new MemoryH { V = Data(Small) });
	[TestMethod] public Task Write_Memory_SmallSliceOfLargerArray() => AssertWriteParity(new MemoryH { V = new Memory<byte>(Data(20), 5, 4) });

	[TestMethod] public Task Write_ReadOnlyMemory_Default() => AssertWriteParity(new ReadOnlyMemoryH());
	[TestMethod] public Task Write_ReadOnlyMemory_Small() => AssertWriteParity(new ReadOnlyMemoryH { V = Data(Small) });
	[TestMethod] public Task Write_ReadOnlyMemory_SmallSliceOfLargerArray() => AssertWriteParity(new ReadOnlyMemoryH { V = new ReadOnlyMemory<byte>(Data(20), 5, 4) });

	[TestMethod] public Task Write_ArraySegment_Default() => AssertWriteParity(new ArraySegmentH());
#if NET8_0_OR_GREATER
	[TestMethod] public Task Write_ArraySegment_Empty() => AssertWriteParity(new ArraySegmentH { V = ArraySegment<byte>.Empty });
#endif
	[TestMethod] public Task Write_ArraySegment_Small() => AssertWriteParity(new ArraySegmentH { V = new ArraySegment<byte>(Data(Small)) });
	[TestMethod] public Task Write_ArraySegment_SmallSliceOfLargerArray() => AssertWriteParity(new ArraySegmentH { V = new ArraySegment<byte>(Data(20), 5, 4) });

#if NET8_0_OR_GREATER
	[TestMethod] public Task Write_ImmutableArray_Default() => AssertWriteParity(new ImmutableArrayH());
	[TestMethod] public Task Write_ImmutableArray_Empty() => AssertWriteParity(new ImmutableArrayH { V = ImmutableArray<byte>.Empty });
	[TestMethod] public Task Write_ImmutableArray_Small() => AssertWriteParity(new ImmutableArrayH { V = ImmutableArray.Create(Data(Small)) });
#endif

	[TestMethod] public Task Write_BinaryData_Null() => AssertWriteParity(new BinaryDataH { V = null });

	[TestMethod] public Task Write_NullableMemory_Null() => AssertWriteParity(new NullableMemoryH { V = null });
	[TestMethod] public Task Write_NullableMemory_Small() => AssertWriteParity(new NullableMemoryH { V = Data(Small) });
	[TestMethod] public Task Write_NullableReadOnlyMemory_Null() => AssertWriteParity(new NullableReadOnlyMemoryH { V = null });
	[TestMethod] public Task Write_NullableReadOnlyMemory_Small() => AssertWriteParity(new NullableReadOnlyMemoryH { V = new ReadOnlyMemory<byte>(Data(Small)) });
	[TestMethod] public Task Write_NullableArraySegment_Null() => AssertWriteParity(new NullableArraySegmentH { V = null });
	[TestMethod] public Task Write_NullableArraySegment_Default() => AssertWriteParity(new NullableArraySegmentH { V = default(ArraySegment<byte>) });
#if NET8_0_OR_GREATER
	[TestMethod] public Task Write_NullableImmutableArray_Null() => AssertWriteParity(new NullableImmutableArrayH { V = null });
	[TestMethod] public Task Write_NullableImmutableArray_Default() => AssertWriteParity(new NullableImmutableArrayH { V = default(ImmutableArray<byte>) });
	[TestMethod] public Task Write_NullableImmutableArray_Small() => AssertWriteParity(new NullableImmutableArrayH { V = ImmutableArray.Create(Data(Small)) });
#endif

	// Root values (not wrapped in a holder object)
	[TestMethod] public Task Write_Root_ByteArray_Null() => AssertWriteParity<byte[]?>(null);
	[TestMethod] public Task Write_Root_Memory_Default() => AssertWriteParity(default(Memory<byte>));
	[TestMethod] public Task Write_Root_ArraySegment_Default() => AssertWriteParity(default(ArraySegment<byte>));
#if NET8_0_OR_GREATER
	[TestMethod] public Task Write_Root_ImmutableArray_Default() => AssertWriteParity(default(ImmutableArray<byte>));
#endif

	// =====================================================================
	// ROUNDTRIP: large values (>= MinBinarySegmentSize) must give the same result as STJ
	// =====================================================================

	[TestMethod] public Task Roundtrip_ByteArray_Large() => AssertRoundtripParity(new ByteArrayH { V = Data(Large) });
	[TestMethod] public Task Roundtrip_Memory_Large() => AssertRoundtripParity(new MemoryH { V = Data(Large) });
	[TestMethod] public Task Roundtrip_Memory_LargeSlice() => AssertRoundtripParity(new MemoryH { V = new Memory<byte>(Data(Large + 20), 10, Large) });
	[TestMethod] public Task Roundtrip_ReadOnlyMemory_Large() => AssertRoundtripParity(new ReadOnlyMemoryH { V = Data(Large) });
	[TestMethod] public Task Roundtrip_ReadOnlyMemory_LargeSlice() => AssertRoundtripParity(new ReadOnlyMemoryH { V = new ReadOnlyMemory<byte>(Data(Large + 20), 10, Large) });
#if NET8_0_OR_GREATER
	[TestMethod] public Task Roundtrip_ImmutableArray_Large() => AssertRoundtripParity(new ImmutableArrayH { V = ImmutableArray.Create(Data(Large)) });
#endif
	[TestMethod] public Task Roundtrip_NullableMemory_Large() => AssertRoundtripParity(new NullableMemoryH { V = Data(Large) });
#if NET8_0_OR_GREATER
	[TestMethod] public Task Roundtrip_NullableImmutableArray_Large() => AssertRoundtripParity(new NullableImmutableArrayH { V = ImmutableArray.Create(Data(Large)) });
#endif
	// ImmutableArray tests are excluded outside NET8_0_OR_GREATER, because the library only has that converter there.
	// ArraySegment is missing on purpose: STJ cannot read it back (NotSupportedException), so there is no STJ reference for a roundtrip.

	// =====================================================================
	// READING: JSON null in
	// =====================================================================

	[TestMethod] public Task Read_Null_ByteArray() => AssertReadParity<ByteArrayH>("{\"V\":null}");
	[TestMethod] public Task Read_Null_Memory() => AssertReadParity<MemoryH>("{\"V\":null}");
	[TestMethod] public Task Read_Null_ReadOnlyMemory() => AssertReadParity<ReadOnlyMemoryH>("{\"V\":null}");
	[TestMethod] public Task Read_Null_ArraySegment() => AssertReadParity<ArraySegmentH>("{\"V\":null}");
#if NET8_0_OR_GREATER
	[TestMethod] public Task Read_Null_ImmutableArray() => AssertReadParity<ImmutableArrayH>("{\"V\":null}");
#endif
	[TestMethod] public Task Read_Null_BinaryData() => AssertReadParity<BinaryDataH>("{\"V\":null}");
	[TestMethod] public Task Read_Null_NullableMemory() => AssertReadParity<NullableMemoryH>("{\"V\":null}");
	[TestMethod] public Task Read_Null_NullableReadOnlyMemory() => AssertReadParity<NullableReadOnlyMemoryH>("{\"V\":null}");
	[TestMethod] public Task Read_Null_NullableArraySegment() => AssertReadParity<NullableArraySegmentH>("{\"V\":null}");
#if NET8_0_OR_GREATER
	[TestMethod] public Task Read_Null_NullableImmutableArray() => AssertReadParity<NullableImmutableArrayH>("{\"V\":null}");
	[TestMethod] public Task Read_Null_Root_ImmutableArray() => AssertReadParity<ImmutableArray<byte>>("null");
#endif

	// =====================================================================
	// READING: wrong JSON token (same exception type as STJ)
	// =====================================================================

	[TestMethod]
	[DataRow("{\"V\":123}")]
	[DataRow("{\"V\":true}")]
	[DataRow("{\"V\":{}}")]
	[DataRow("{\"V\":\"!!not base64!!\"}")]
	[DataRow("{\"V\":[1,2,300]}")]
	public Task Read_BadToken_ByteArray(string json) => AssertReadParity<ByteArrayH>(json);

	[TestMethod]
	[DataRow("{\"V\":123}")]
	[DataRow("{\"V\":true}")]
	[DataRow("{\"V\":{}}")]
	[DataRow("{\"V\":\"!!not base64!!\"}")]
	[DataRow("{\"V\":[1,2,3]}")]
	public Task Read_BadToken_Memory(string json) => AssertReadParity<MemoryH>(json);

	[TestMethod]
	[DataRow("{\"V\":123}")]
	[DataRow("{\"V\":true}")]
	[DataRow("{\"V\":{}}")]
	[DataRow("{\"V\":\"!!not base64!!\"}")]
	[DataRow("{\"V\":[1,2,3]}")]
	public Task Read_BadToken_ReadOnlyMemory(string json) => AssertReadParity<ReadOnlyMemoryH>(json);

#if NET8_0_OR_GREATER
	[TestMethod]
	[DataRow("{\"V\":123}")]
	[DataRow("{\"V\":true}")]
	[DataRow("{\"V\":{}}")]
	[DataRow("{\"V\":\"AQID\"}")]
	[DataRow("{\"V\":[1,2,300]}")]
	[DataRow("{\"V\":[1,-2,3]}")]
	[DataRow("{\"V\":[1,2.5,3]}")]
	[DataRow("{\"V\":[1,\"2\",3]}")]
	public Task Read_BadToken_ImmutableArray(string json) => AssertReadParity<ImmutableArrayH>(json);

	[TestMethod]
	[DataRow("{\"V\":[1,2,3]}")]
	[DataRow("{\"V\":[]}")]
	[DataRow("{\"V\":\"\"}")]
	[DataRow("{\"V\":\"AQID\"}")]
	public Task Read_ImmutableArray_ValidInputs(string json) => AssertReadParity<ImmutableArrayH>(json);
#endif

	[TestMethod]
	[DataRow("{\"V\":\"\"}")]
	[DataRow("{\"V\":\"AQID\"}")]
	public Task Read_Base64_ByteArray(string json) => AssertReadParity<ByteArrayH>(json);

	[TestMethod]
	[DataRow("{\"V\":\"\"}")]
	[DataRow("{\"V\":\"AQID\"}")]
	public Task Read_Base64_Memory(string json) => AssertReadParity<MemoryH>(json);

	[TestMethod]
	[DataRow("{\"V\":\"\"}")]
	[DataRow("{\"V\":\"AQID\"}")]
	public Task Read_Base64_ReadOnlyMemory(string json) => AssertReadParity<ReadOnlyMemoryH>(json);

	// ArraySegment: STJ throws NotSupportedException when reading any token other than null, but BSTJ supports
	// reading on purpose. Hence only the null case above (Read_Null_ArraySegment), no parity tests for the rest.
}