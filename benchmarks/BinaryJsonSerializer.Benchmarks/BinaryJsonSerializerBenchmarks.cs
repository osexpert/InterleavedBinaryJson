using System.Text.Json;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Running;

namespace InterleavedBinaryJson.Benchmarks;

// Run:  dotnet run -c Release -- --filter "*"
//   (or e.g. --filter "*SingleBlob*" to run a single class)
//
// Each benchmark group (Serialize, SerializeAsync, Deserialize, DeserializeAsync) uses STJ as its baseline,
// so the Ratio column shows BinaryJsonSerializer relative to System.Text.Json (below 1.00 = faster).
// STJ serializes byte[] as Base64 in JSON, which is what BinaryJsonSerializer replaces.

public sealed class Blob
{
	public string Name { get; set; } = "demo";
	public byte[] Data { get; set; } = Array.Empty<byte>();
}

public sealed class BlobList
{
	public List<byte[]> Items { get; set; } = new();
}

public static class Program
{
	public static void Main(string[] args) =>
		BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
}

/// <summary>An object with a single byte[] property, ranging from below the threshold up to 16 MB.</summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
[ShortRunJob]
public class SingleBlobBenchmarks
{
	[Params(16, 1_024, 65_536, 1_048_576, 16_777_216)]
	public int PayloadSize { get; set; }

	private Blob _value = null!;
	private byte[] _stjWire = null!;
	private byte[] _bjsWire = null!;

	// Reused between invocations so we measure serialization rather than output stream allocation.
	private readonly MemoryStream _stjOut = new();
	private readonly MemoryStream _bjsOut = new();

	[GlobalSetup]
	public void Setup()
	{
		var data = new byte[PayloadSize];
		new Random(42).NextBytes(data);
		_value = new Blob { Data = data };

		_stjWire = JsonSerializer.SerializeToUtf8Bytes(_value);

		var wire = new MemoryStream();
		BinaryJsonSerializer.Serialize(wire, _value);
		_bjsWire = wire.ToArray();

		// Sanity check: both implementations must produce the same result when deserialized,
		// otherwise we would be comparing different things.
		var fromStj = JsonSerializer.Deserialize<Blob>(_stjWire)!;
		var fromBjs = BinaryJsonSerializer.Deserialize<Blob>(new MemoryStream(_bjsWire))!;
		if (!fromStj.Data.AsSpan().SequenceEqual(fromBjs.Data))
			throw new InvalidOperationException("Roundtrip results do not match.");

		Console.WriteLine($"[PayloadSize={PayloadSize}] wire: STJ {_stjWire.Length} B, BJS {_bjsWire.Length} B");
	}

	// ---------- Serialize ----------

	[BenchmarkCategory("Serialize"), Benchmark(Baseline = true)]
	public void Stj_Serialize()
	{
		_stjOut.SetLength(0);
		JsonSerializer.Serialize(_stjOut, _value);
	}

	[BenchmarkCategory("Serialize"), Benchmark]
	public void Bjs_Serialize()
	{
		_bjsOut.SetLength(0);
		BinaryJsonSerializer.Serialize(_bjsOut, _value);
	}

	// ---------- SerializeAsync ----------

	[BenchmarkCategory("SerializeAsync"), Benchmark(Baseline = true)]
	public async Task Stj_SerializeAsync()
	{
		_stjOut.SetLength(0);
		await JsonSerializer.SerializeAsync(_stjOut, _value);
	}

	[BenchmarkCategory("SerializeAsync"), Benchmark]
	public async Task Bjs_SerializeAsync()
	{
		_bjsOut.SetLength(0);
		await BinaryJsonSerializer.SerializeAsync(_bjsOut, _value);
	}

	// ---------- Deserialize ----------

	[BenchmarkCategory("Deserialize"), Benchmark(Baseline = true)]
	public Blob? Stj_Deserialize() =>
		JsonSerializer.Deserialize<Blob>(new MemoryStream(_stjWire));

	[BenchmarkCategory("Deserialize"), Benchmark]
	public Blob? Bjs_Deserialize() =>
		BinaryJsonSerializer.Deserialize<Blob>(new MemoryStream(_bjsWire));

	// ---------- DeserializeAsync ----------

	[BenchmarkCategory("DeserializeAsync"), Benchmark(Baseline = true)]
	public async Task<Blob?> Stj_DeserializeAsync() =>
		await JsonSerializer.DeserializeAsync<Blob>(new MemoryStream(_stjWire));

	[BenchmarkCategory("DeserializeAsync"), Benchmark]
	public async Task<Blob?> Bjs_DeserializeAsync() =>
		await BinaryJsonSerializer.DeserializeAsync<Blob>(new MemoryStream(_bjsWire));
}

/// <summary>
/// Multiple small blobs in a single message. This makes the framing overhead per binary segment visible,
/// and is where the MinBinarySegmentSize threshold has the greatest impact.
/// </summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
[ShortRunJob]
public class ManyBlobsBenchmarks
{
	[Params(1_000)]
	public int ItemCount { get; set; }

	// 40 is below the default threshold (50), so it is also serialized as Base64 by BinaryJsonSerializer.
	[Params(40, 200, 1_024)]
	public int ItemSize { get; set; }

	private BlobList _value = null!;
	private byte[] _stjWire = null!;
	private byte[] _bjsWire = null!;
	private readonly MemoryStream _stjOut = new();
	private readonly MemoryStream _bjsOut = new();

	[GlobalSetup]
	public void Setup()
	{
		var random = new Random(42);
		_value = new BlobList
		{
			Items = Enumerable.Range(0, ItemCount).Select(_ =>
			{
				var item = new byte[ItemSize];
				random.NextBytes(item);
				return item;
			}).ToList()
		};

		_stjWire = JsonSerializer.SerializeToUtf8Bytes(_value);

		var wire = new MemoryStream();
		BinaryJsonSerializer.Serialize(wire, _value);
		_bjsWire = wire.ToArray();

		var fromStj = JsonSerializer.Deserialize<BlobList>(_stjWire)!;
		var fromBjs = BinaryJsonSerializer.Deserialize<BlobList>(new MemoryStream(_bjsWire))!;
		if (fromStj.Items.Count != fromBjs.Items.Count ||
			!fromStj.Items.Zip(fromBjs.Items).All(p => p.First.AsSpan().SequenceEqual(p.Second)))
			throw new InvalidOperationException("Roundtrip results do not match.");

		Console.WriteLine($"[ItemSize={ItemSize}] wire: STJ {_stjWire.Length} B, BJS {_bjsWire.Length} B");
	}

	[BenchmarkCategory("Serialize"), Benchmark(Baseline = true)]
	public void Stj_Serialize()
	{
		_stjOut.SetLength(0);
		JsonSerializer.Serialize(_stjOut, _value);
	}

	[BenchmarkCategory("Serialize"), Benchmark]
	public void Bjs_Serialize()
	{
		_bjsOut.SetLength(0);
		BinaryJsonSerializer.Serialize(_bjsOut, _value);
	}

	[BenchmarkCategory("SerializeAsync"), Benchmark(Baseline = true)]
	public async Task Stj_SerializeAsync()
	{
		_stjOut.SetLength(0);
		await JsonSerializer.SerializeAsync(_stjOut, _value);
	}

	[BenchmarkCategory("SerializeAsync"), Benchmark]
	public async Task Bjs_SerializeAsync()
	{
		_bjsOut.SetLength(0);
		await BinaryJsonSerializer.SerializeAsync(_bjsOut, _value);
	}

	[BenchmarkCategory("Deserialize"), Benchmark(Baseline = true)]
	public BlobList? Stj_Deserialize() =>
		JsonSerializer.Deserialize<BlobList>(new MemoryStream(_stjWire));

	[BenchmarkCategory("Deserialize"), Benchmark]
	public BlobList? Bjs_Deserialize() =>
		BinaryJsonSerializer.Deserialize<BlobList>(new MemoryStream(_bjsWire));

	[BenchmarkCategory("DeserializeAsync"), Benchmark(Baseline = true)]
	public async Task<BlobList?> Stj_DeserializeAsync() =>
		await JsonSerializer.DeserializeAsync<BlobList>(new MemoryStream(_stjWire));

	[BenchmarkCategory("DeserializeAsync"), Benchmark]
	public async Task<BlobList?> Bjs_DeserializeAsync() =>
		await BinaryJsonSerializer.DeserializeAsync<BlobList>(new MemoryStream(_bjsWire));
}