using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Runtime.InteropServices.ComTypes;

namespace InterleavedBinaryJson.Tests;

// Krever MSTest 3.8+ (Assert.ThrowsExactly). På eldre versjoner: ThrowsException / ThrowsExceptionAsync.

/// <summary>
/// Tester VarInt direkte. VarInt er internal, så dette krever InternalsVisibleTo til testprosjektet.
/// Slett klassen hvis du ikke har det. FramingTests under bruker bare public API.
/// </summary>
[TestClass]
public sealed class VarIntTests
{
	[TestMethod]
	[DataRow(0, 1)]
	[DataRow(1, 1)]
	[DataRow(-1, 1)]
	[DataRow(63, 1)]
	[DataRow(-64, 1)]
	[DataRow(64, 2)]
	[DataRow(8191, 2)]
	[DataRow(8192, 3)]
	[DataRow(int.MaxValue, 5)]
	[DataRow(int.MinValue, 5)]
	public void Int32_RoundtripsWithExpectedLength(int value, int expectedLength)
	{
		var buffer = new byte[VarInt.MaxBytes];

		var written = VarInt.WriteInt32(buffer, value);
		var read = VarInt.ReadInt32(buffer.AsSpan(0, written), out var bytesRead);

		Assert.AreEqual(expectedLength, written);
		Assert.AreEqual(written, bytesRead);
		Assert.AreEqual(value, read);
	}

	[TestMethod]
	public void ReadInt32_LargestValid5ByteEncoding_IsIntMinValue()
	{
		// zigzag(int.MinValue) = 0xFFFFFFFF
		var bytes = new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x0F };

		var value = VarInt.ReadInt32(bytes, out var bytesRead);

		Assert.AreEqual(int.MinValue, value);
		Assert.AreEqual(5, bytesRead);
	}

	[TestMethod]
	[DataRow(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x10 })]       // 5. byte: første bit utenfor 32
	[DataRow(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x1F })]       // 5. byte: flere bits utenfor 32
	[DataRow(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x7F })]       // 5. byte: maks databits
	[DataRow(new byte[] { 0x80, 0x80, 0x80, 0x80, 0x80 })]       // continuation-bit i 5. byte
	[DataRow(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x8F })]       // continuation-bit i 5. byte, gyldige lave bits
	[DataRow(new byte[] { 0x80, 0x80, 0x80, 0x80, 0x80, 0x80 })] // seks bytes
	[DataRow(new byte[] { 0x80 })]                               // avbrutt
	[DataRow(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF })]             // avbrutt etter 4 bytes
	[DataRow(new byte[] { })]                                    // tom
	public void ReadInt32_InvalidInput_ThrowsFormatException(byte[] bytes)
	{
		Assert.ThrowsExactly<FormatException>(() =>
		{
			VarInt.ReadInt32(bytes, out _);
		});
	}
}

[TestClass]
public sealed class FramingTests
{
	// ---------- Håndlaget wire-format ----------

	private static byte[] Concat(params byte[][] parts) => parts.SelectMany(part => part).ToArray();

	private static byte[] Type(char segmentType) => new[] { (byte)segmentType };

	/// <summary>Zigzag + 7-bit varint for vilken som helst long, uten noen range-sjekk.</summary>
	private static byte[] Varint(long value)
	{
		var zigzag = (ulong)((value << 1) ^ (value >> 63));
		var bytes = new List<byte>();
		while (zigzag >= 0x80UL)
		{
			bytes.Add((byte)(zigzag | 0x80UL));
			zigzag >>= 7;
		}
		bytes.Add((byte)zigzag);
		return bytes.ToArray();
	}

	private static async Task AssertRejects<TException>(byte[] bytes, BinaryJsonSerializerOptions? binOptions = null)
		where TException : Exception
	{
		Assert.ThrowsExactly<TException>(() =>
		{
			BinaryJsonSerializer.Deserialize<byte[]>(new MemoryStream(bytes), binOptions: binOptions);
		});

		await Assert.ThrowsExactlyAsync<TException>(async () =>
		{
			await BinaryJsonSerializer.DeserializeAsync<byte[]>(new MemoryStream(bytes), binOptions: binOptions);
		});
	}

	// ---------- Binærlengde ----------

	[TestMethod]
	public async Task BinaryLength_2Pow32Plus5_IsRejected_NotTruncatedTo5()
	{
		var bytes = Concat(Type('B'), Varint(1), Varint((1L << 32) + 5), new byte[5]);

		await AssertRejects<FormatException>(bytes);
	}

	[TestMethod]
	public async Task BinaryLength_Negative_IsRejected()
	{
		var bytes = Concat(Type('B'), Varint(1), Varint(-1));

		await AssertRejects<InvalidDataException>(bytes);
	}

	[TestMethod]
	public async Task BinaryLength_IntMaxValue_IsRejectedByDefaultLimit()
	{
		// Skal avvises fra headeren alene, uten å allokere 2 GB.
		var bytes = Concat(Type('B'), Varint(1), Varint(int.MaxValue));

		await AssertRejects<InvalidDataException>(bytes);
	}

	[TestMethod]
	public async Task BinaryLength_AboveConfiguredMax_IsRejected()
	{
		var options = new BinaryJsonSerializerOptions { MaxBinaryPayloadLength = 10 };
		var bytes = Concat(Type('B'), Varint(1), Varint(11));

		await AssertRejects<InvalidDataException>(bytes, options);
	}

	// ---------- Id ----------

	[TestMethod]
	[DataRow(0)]
	[DataRow(-3)]
	public async Task BinaryId_ZeroOrNegative_IsRejected(int id)
	{
		var bytes = Concat(Type('B'), Varint(id), Varint(1), new byte[] { 0x00 });

		await AssertRejects<InvalidDataException>(bytes);
	}

	[TestMethod]
	public async Task BinaryId_OutsideInt32_IsRejected()
	{
		var bytes = Concat(Type('B'), Varint((1L << 32) + 1), Varint(1), new byte[] { 0x00 });

		await AssertRejects<FormatException>(bytes);
	}

	// ---------- JSON-lengde ----------

	[TestMethod]
	public async Task JsonLength_Negative_IsRejected()
	{
		var bytes = Concat(Type('J'), Varint(-1));

		await AssertRejects<InvalidDataException>(bytes);
	}

	[TestMethod]
	public async Task JsonLength_OutsideInt32_IsRejected()
	{
		var bytes = Concat(Type('J'), Varint((1L << 32) + 5));

		await AssertRejects<FormatException>(bytes);
	}

	[TestMethod]
	public async Task JsonLength_LongerThanRemainingData_ThrowsEndOfStream()
	{
		// Lengde 100, men bare en ufullstendig JSON-streng følger.
		var partialJson = "\"AAAA"u8.ToArray();
		var bytes = Concat(Type('J'), Varint(100), partialJson);

		await AssertRejects<EndOfStreamException>(bytes);
	}

	// ---------- Ugyldige varint-bytes rett fra wire ----------

	[TestMethod]
	public async Task Varint_5thByteOverflow_IsRejected()
	{
		var bytes = Concat(Type('J'), new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x1F });

		await AssertRejects<FormatException>(bytes);
	}

	[TestMethod]
	public async Task Varint_SixBytesWithContinuation_IsRejected()
	{
		var bytes = Concat(Type('J'), new byte[] { 0x80, 0x80, 0x80, 0x80, 0x80, 0x80 });

		await AssertRejects<FormatException>(bytes);
	}

	[TestMethod]
	public async Task Varint_TruncatedInJsonHeader_ThrowsEndOfStream()
	{
		var bytes = Concat(Type('J'), new byte[] { 0x80 });

		await AssertRejects<EndOfStreamException>(bytes);
	}

	[TestMethod]
	public async Task Varint_TruncatedInBinaryHeader_ThrowsEndOfStream()
	{
		var bytes = Concat(Type('B'), Varint(1), new byte[] { 0x80 });

		await AssertRejects<EndOfStreamException>(bytes);
	}

	[TestMethod]
	public async Task SegmentTypeWithoutHeader_ThrowsEndOfStream()
	{
		await AssertRejects<EndOfStreamException>(Type('J'));
		await AssertRejects<EndOfStreamException>(Type('B'));
	}
}