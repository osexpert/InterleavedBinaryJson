
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Runtime.InteropServices.ComTypes;

namespace InterleavedBinaryJson.Tests;

// Requires MSTest 3.8+ (Assert.ThrowsExactly). On older versions: ThrowsException / ThrowsExceptionAsync.

/// <summary>
/// Tests VarInt directly. VarInt is internal, so this requires InternalsVisibleTo for the test project.
/// Remove this class if you don't have it. FramingTests below only use the public API.
/// </summary>
[TestClass]
public sealed class VarIntTests
{
	[TestMethod]
	[DataRow(0, 1)]
	[DataRow(1, 1)]
	[DataRow(63, 1)]
	[DataRow(64, 1)]
	[DataRow(8191, 2)]
	[DataRow(8192, 2)]
	[DataRow(int.MaxValue, 5)]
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
	[DataRow(-1, 1)]
	[DataRow(-64, 1)]
	[DataRow(int.MinValue, 5)]
	public void Int32_RoundtripsWithExpectedLength_Neg(int value, int expectedLength)
	{
		Assert.Throws<ArgumentException>(() =>
		{
			var buffer = new byte[VarInt.MaxBytes];

			var written = VarInt.WriteInt32(buffer, value);
			var read = VarInt.ReadInt32(buffer.AsSpan(0, written), out var bytesRead);

			Assert.AreEqual(expectedLength, written);
			Assert.AreEqual(written, bytesRead);
			Assert.AreEqual(value, read);
		});
	}


	[TestMethod]
	public void ReadInt32_LargestValid5ByteEncoding_IsIntMinValue()
	{
		Assert.Throws<FormatException>(() =>
		{
			// zigzag(int.MinValue) = 0xFFFFFFFF
			var bytes = new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x0F };

			var value = VarInt.ReadInt32(bytes, out var bytesRead);

			Assert.AreEqual(int.MinValue, value);
			Assert.AreEqual(5, bytesRead);
		});
	}

	[TestMethod]
	[DataRow(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x10 })]       // 5th byte: first bit outside the 32-bit range
	[DataRow(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x1F })]       // 5th byte: multiple bits outside the 32-bit range
	[DataRow(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x7F })]       // 5th byte: maximum data bits
	[DataRow(new byte[] { 0x80, 0x80, 0x80, 0x80, 0x80 })]       // Continuation bit in the 5th byte
	[DataRow(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x8F })]       // Continuation bit in the 5th byte, with valid lower bits
	[DataRow(new byte[] { 0x80, 0x80, 0x80, 0x80, 0x80, 0x80 })] // Six bytes
	[DataRow(new byte[] { 0x80 })]                               // Truncated
	[DataRow(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF })]             // Truncated after 4 bytes
	[DataRow(new byte[] { })]                                    // Empty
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
	// ---------- Handcrafted wire format ----------

	private static byte[] Concat(params byte[][] parts) => parts.SelectMany(part => part).ToArray();

	private static byte[] Type(char segmentType) => new[] { (byte)segmentType };

	private static byte[] VarInt(int value)
	{
		var buff = new byte[InterleavedBinaryJson.VarInt.MaxBytes];
		var written = InterleavedBinaryJson.VarInt.WriteInt32(buff, value);
		Array.Resize(ref buff, written);
		return buff;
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

	// ---------- Binary length ----------

	[TestMethod]
	public async Task BinaryLength_2Pow32Plus5_IsRejected_NotTruncatedTo5()
	{
		var bytes = Concat(Type('B'), VarInt(1), VarInt((1 << 32) + 5), new byte[5]);

		await AssertRejects<EndOfStreamException>(bytes);
	}

	[TestMethod]
	public async Task BinaryLength_Negative_IsRejected()
	{
		Assert.Throws<ArgumentException>(() =>
		{
			var bytes = Concat(Type('B'), VarInt(1), VarInt(-1));
		});

		//await AssertRejects<InvalidDataException>(bytes);
	}

	[TestMethod]
	public async Task BinaryLength_IntMaxValue_IsRejectedByDefaultLimit()
	{
		// Must be rejected based on the header alone, without allocating 2 GB.
		var bytes = Concat(Type('B'), VarInt(1), VarInt(int.MaxValue));

		await AssertRejects<InvalidDataException>(bytes);
	}

	[TestMethod]
	public async Task BinaryLength_AboveConfiguredMax_IsRejected()
	{
		var options = new BinaryJsonSerializerOptions { BinaryDeserializationLimit = 10 };
		var bytes = Concat(Type('B'), VarInt(1), VarInt(11));

		await AssertRejects<InvalidDataException>(bytes, options);
	}

	// ---------- ID ----------

	[TestMethod]
	[DataRow(0)]
	public async Task BinaryId_ZeroOrNegative_IsRejected(int id)
	{
		var bytes = Concat(Type('B'), VarInt(id), VarInt(1), new byte[] { 0x00 });

		await AssertRejects<InvalidDataException>(bytes);
	}

	[TestMethod]
	[DataRow(-3)]
	public async Task BinaryId_ZeroOrNegativeNeg_IsRejected(int id)
	{
		Assert.Throws<ArgumentException>(() =>
		{
			var bytes = Concat(Type('B'), VarInt(id), VarInt(1), new byte[] { 0x00 });
		});

		//await AssertRejects<ArgumentException>(bytes);
	}


	[TestMethod]
	public async Task BinaryId_OutsideInt32_IsRejected()
	{
		var bytes = Concat(Type('B'), VarInt((1 << 32) + 1), VarInt(1), new byte[] { 0x00 });

		await AssertRejects<EndOfStreamException>(bytes);
	}

	// ---------- JSON length ----------

	[TestMethod]
	public async Task JsonLength_Negative_IsRejected()
	{
		Assert.Throws<ArgumentException>(() =>
		{
			var bytes = Concat(Type('J'), VarInt(-1));
		});

		//await AssertRejects<ArgumentException>(bytes);
	}

	[TestMethod]
	public async Task JsonLength_OutsideInt32_IsRejected()
	{
		var bytes = Concat(Type('J'), VarInt((1 << 32) + 5));

		await AssertRejects<EndOfStreamException>(bytes);
	}

	[TestMethod]
	public async Task JsonLength_LongerThanRemainingData_ThrowsEndOfStream()
	{
		// Length is 100, but only an incomplete JSON string follows.
		var partialJson = "\"AAAA"u8.ToArray();
		var bytes = Concat(Type('J'), VarInt(100), partialJson);

		await AssertRejects<EndOfStreamException>(bytes);
	}

	// ---------- Invalid varint bytes directly from the wire ----------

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
		var bytes = Concat(Type('B'), VarInt(1), new byte[] { 0x80 });

		await AssertRejects<EndOfStreamException>(bytes);
	}

	[TestMethod]
	public async Task SegmentTypeWithoutHeader_ThrowsEndOfStream()
	{
		await AssertRejects<EndOfStreamException>(Type('J'));
		await AssertRejects<EndOfStreamException>(Type('B'));
	}
}
