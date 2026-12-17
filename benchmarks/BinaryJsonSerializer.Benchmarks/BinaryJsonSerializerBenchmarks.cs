
using System.Diagnostics;
using System.Text.Json;

namespace InterleavedBinaryJson.Benchmarks;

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
	public static async Task Main(string[] args)
	{
		// Run with: dotnet run -c Release
		// Optional filter argument, e.g.: dotnet run -c Release -- SingleBlob
		string? filter = args.FirstOrDefault();

		if (filter == null || nameof(SingleBlobBenchmarks).Contains(filter, StringComparison.OrdinalIgnoreCase))
			await SingleBlobBenchmarks.RunAllAsync();

		if (filter == null || nameof(ManyBlobsBenchmarks).Contains(filter, StringComparison.OrdinalIgnoreCase))
			await ManyBlobsBenchmarks.RunAllAsync();
	}
}

/// <summary>Central benchmark runner that performs warmup, executes tests, and prints a BenchmarkDotNet-style table.</summary>
public static class QuickBench
{
	public record Entry(string Category, string Method, string Params, bool IsBaseline, Func<Task> Action);

	public static async Task RunSuiteAsync(string suiteName, IEnumerable<Entry> entries, int iterations = 1, bool warmup = true)
	{
		Console.WriteLine($"\n// * {suiteName} (Iterations: {iterations}, Warmup: {warmup}) *");
		PrintHeader();

		var groups = entries.GroupBy(e => (e.Params, e.Category));

		foreach (var group in groups)
		{
			double? baselineMeanMs = null;

			foreach (var entry in group)
			{
				// 1. Warmup iteration (discarded) for JIT compilation and internal caches
				if (warmup)
				{
					await entry.Action();
				}

				// 2. Collect garbage after warmup and before measurements
				GC.Collect();
				GC.WaitForPendingFinalizers();
				GC.Collect();

				// 3. Measure execution time and allocated memory
				long memBefore = GC.GetAllocatedBytesForCurrentThread();
				var sw = Stopwatch.StartNew();

				for (int i = 0; i < iterations; i++)
				{
					await entry.Action();
				}

				sw.Stop();
				long memAfter = GC.GetAllocatedBytesForCurrentThread();

				double meanMs = sw.Elapsed.TotalMilliseconds / iterations;
				long allocBytes = Math.Max(0, (memAfter - memBefore) / iterations);

				if (entry.IsBaseline)
					baselineMeanMs = meanMs;

				string ratio = baselineMeanMs is > 0
					? $"{meanMs / baselineMeanMs.Value:F2}"
					: (entry.IsBaseline ? "1.00" : "N/A");

				Console.WriteLine(
					$"| {entry.Method,-22} | {entry.Category,-16} | {entry.Params,-18} | {FormatTime(meanMs),12} | {ratio,6} | {FormatBytes(allocBytes),10} |");
			}

			PrintSeparator();
		}
	}

	private static void PrintHeader()
	{
		PrintSeparator();
		Console.WriteLine($"| {"Method",-22} | {"Categories",-16} | {"Params",-18} | {"Mean",12} | {"Ratio",6} | {"Allocated",10} |");
		PrintSeparator();
	}

	private static void PrintSeparator() =>
		Console.WriteLine($"|-{new string('-', 22)}-|-{new string('-', 16)}-|-{new string('-', 18)}-|-{new string('-', 12)}:|-{new string('-', 6)}:|-{new string('-', 10)}:|");

	private static string FormatTime(double ms) => ms switch
	{
		< 0.001 => $"{ms * 1_000_000:F1} ns",
		< 1.0 => $"{ms * 1_000:F2} us",
		< 1000.0 => $"{ms:F3} ms",
		_ => $"{ms / 1000.0:F3} s"
	};

	private static string FormatBytes(long bytes) => bytes switch
	{
		< 1024 => $"{bytes} B",
		< 1024 * 1024 => $"{bytes / 1024.0:F2} KB",
		_ => $"{bytes / (1024.0 * 1024.0):F2} MB"
	};
}

public class SingleBlobBenchmarks
{
	private Blob _value = null!;
	private byte[] _stjWire = null!;
	private byte[] _bjsWire = null!;
	private readonly MemoryStream _stjOut = new();
	private readonly MemoryStream _bjsOut = new();

	public static async Task RunAllAsync()
	{
		int[] payloadSizes = new[] { 16, 1_024, 65_536, 1_048_576, 16_777_216 };
		var entries = new List<QuickBench.Entry>();

		foreach (var size in payloadSizes)
		{
			var bench = new SingleBlobBenchmarks();
			bench.Setup(size);
			string paramLabel = $"Size={size}";

			entries.Add(new("Serialize", nameof(Stj_Serialize), paramLabel, true, () => { bench.Stj_Serialize(); return Task.CompletedTask; }));
			entries.Add(new("Serialize", nameof(Bjs_Serialize), paramLabel, false, () => { bench.Bjs_Serialize(); return Task.CompletedTask; }));

			entries.Add(new("SerializeAsync", nameof(Stj_SerializeAsync), paramLabel, true, bench.Stj_SerializeAsync));
			entries.Add(new("SerializeAsync", nameof(Bjs_SerializeAsync), paramLabel, false, bench.Bjs_SerializeAsync));

			entries.Add(new("Deserialize", nameof(Stj_Deserialize), paramLabel, true, () => { bench.Stj_Deserialize(); return Task.CompletedTask; }));
			entries.Add(new("Deserialize", nameof(Bjs_Deserialize), paramLabel, false, () => { bench.Bjs_Deserialize(); return Task.CompletedTask; }));

			entries.Add(new("DeserializeAsync", nameof(Stj_DeserializeAsync), paramLabel, true, bench.Stj_DeserializeAsync));
			entries.Add(new("DeserializeAsync", nameof(Bjs_DeserializeAsync), paramLabel, false, bench.Bjs_DeserializeAsync));
		}

		await QuickBench.RunSuiteAsync(nameof(SingleBlobBenchmarks), entries, iterations: 1, warmup: true);
	}

	public void Setup(int payloadSize)
	{
		var data = new byte[payloadSize];
		new Random(42).NextBytes(data);
		_value = new Blob { Data = data };

		_stjWire = JsonSerializer.SerializeToUtf8Bytes(_value);

		var wire = new MemoryStream();
		BinaryJsonSerializer.Serialize(wire, _value);
		_bjsWire = wire.ToArray();

		var fromStj = JsonSerializer.Deserialize<Blob>(_stjWire)!;
		var fromBjs = BinaryJsonSerializer.Deserialize<Blob>(new MemoryStream(_bjsWire))!;
		if (!fromStj.Data.AsSpan().SequenceEqual(fromBjs.Data))
			throw new InvalidOperationException("Roundtrip results do not match.");

		Console.WriteLine($"[PayloadSize={payloadSize}] wire: STJ {_stjWire.Length} B, BJS {_bjsWire.Length} B");
	}

	public void Stj_Serialize() { _stjOut.SetLength(0); JsonSerializer.Serialize(_stjOut, _value); }
	public void Bjs_Serialize() { _bjsOut.SetLength(0); BinaryJsonSerializer.Serialize(_bjsOut, _value); }
	public async Task Stj_SerializeAsync() { _stjOut.SetLength(0); await JsonSerializer.SerializeAsync(_stjOut, _value); }
	public async Task Bjs_SerializeAsync() { _bjsOut.SetLength(0); await BinaryJsonSerializer.SerializeAsync(_bjsOut, _value); }
	public Blob? Stj_Deserialize() => JsonSerializer.Deserialize<Blob>(new MemoryStream(_stjWire));
	public Blob? Bjs_Deserialize() => BinaryJsonSerializer.Deserialize<Blob>(new MemoryStream(_bjsWire));
	public async Task<Blob?> Stj_DeserializeAsync() => await JsonSerializer.DeserializeAsync<Blob>(new MemoryStream(_stjWire));
	public async Task<Blob?> Bjs_DeserializeAsync() => await BinaryJsonSerializer.DeserializeAsync<Blob>(new MemoryStream(_bjsWire));
}

public class ManyBlobsBenchmarks
{
	private BlobList _value = null!;
	private byte[] _stjWire = null!;
	private byte[] _bjsWire = null!;
	private readonly MemoryStream _stjOut = new();
	private readonly MemoryStream _bjsOut = new();

	public static async Task RunAllAsync()
	{
		int itemCount = 1_000;
		int[] itemSizes = new[] { 40, 200, 1_024 };
		var entries = new List<QuickBench.Entry>();

		foreach (var itemSize in itemSizes)
		{
			var bench = new ManyBlobsBenchmarks();
			bench.Setup(itemCount, itemSize);
			string paramLabel = $"N={itemCount}, S={itemSize}";

			entries.Add(new("Serialize", nameof(Stj_Serialize), paramLabel, true, () => { bench.Stj_Serialize(); return Task.CompletedTask; }));
			entries.Add(new("Serialize", nameof(Bjs_Serialize), paramLabel, false, () => { bench.Bjs_Serialize(); return Task.CompletedTask; }));

			entries.Add(new("SerializeAsync", nameof(Stj_SerializeAsync), paramLabel, true, bench.Stj_SerializeAsync));
			entries.Add(new("SerializeAsync", nameof(Bjs_SerializeAsync), paramLabel, false, bench.Bjs_SerializeAsync));

			entries.Add(new("Deserialize", nameof(Stj_Deserialize), paramLabel, true, () => { bench.Stj_Deserialize(); return Task.CompletedTask; }));
			entries.Add(new("Deserialize", nameof(Bjs_Deserialize), paramLabel, false, () => { bench.Bjs_Deserialize(); return Task.CompletedTask; }));

			entries.Add(new("DeserializeAsync", nameof(Stj_DeserializeAsync), paramLabel, true, bench.Stj_DeserializeAsync));
			entries.Add(new("DeserializeAsync", nameof(Bjs_DeserializeAsync), paramLabel, false, bench.Bjs_DeserializeAsync));
		}

		await QuickBench.RunSuiteAsync(nameof(ManyBlobsBenchmarks), entries, iterations: 1, warmup: true);
	}

	public void Setup(int itemCount, int itemSize)
	{
		var random = new Random(42);
		_value = new BlobList
		{
			Items = Enumerable.Range(0, itemCount).Select(_ =>
			{
				var item = new byte[itemSize];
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

		Console.WriteLine($"[ItemSize={itemSize}] wire: STJ {_stjWire.Length} B, BJS {_bjsWire.Length} B");
	}

	public void Stj_Serialize() { _stjOut.SetLength(0); JsonSerializer.Serialize(_stjOut, _value); }
	public void Bjs_Serialize() { _bjsOut.SetLength(0); BinaryJsonSerializer.Serialize(_bjsOut, _value); }
	public async Task Stj_SerializeAsync() { _stjOut.SetLength(0); await JsonSerializer.SerializeAsync(_stjOut, _value); }
	public async Task Bjs_SerializeAsync() { _bjsOut.SetLength(0); await BinaryJsonSerializer.SerializeAsync(_bjsOut, _value); }
	public BlobList? Stj_Deserialize() => JsonSerializer.Deserialize<BlobList>(new MemoryStream(_stjWire));
	public BlobList? Bjs_Deserialize() => BinaryJsonSerializer.Deserialize<BlobList>(new MemoryStream(_bjsWire));

	public async Task<BlobList?> Stj_DeserializeAsync() => await JsonSerializer.DeserializeAsync<BlobList>(new MemoryStream(_stjWire));
	public async Task<BlobList?> Bjs_DeserializeAsync() => await BinaryJsonSerializer.DeserializeAsync<BlobList>(new MemoryStream(_bjsWire));
}
