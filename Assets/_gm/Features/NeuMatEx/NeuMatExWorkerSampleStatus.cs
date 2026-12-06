using System;
using System.IO;

// NeuMatEx_REV T12 / R210 panel status for worker samples. States only: no file, refused, unmatched.
// There is no "matched" state in this slice. A match result is turned into a refusal (fail closed).
// Text never uses a forbidden caption and never claims bit-identity or neural path-trace.

namespace spz.NeuMatEx {

public static class NeuMatExWorkerSampleStatus {
	public const string NoFile = "none (no file)";
	const string RefusedMatchPrefix = "refused: match not permitted this slice (R210)";

	static string current = NoFile;

	public static string Current => current;

	/// <summary>Host decoder for worker-sample checks. Null until a real host decoder is bound (fail closed).</summary>
	public static INeuMatExBoundDecoder BoundHost;

	/// <summary>cmp-67: read NeuMatEx/worker_samples.json beside the last .spz and record its state. No file = none.</summary>
	public static string RefreshFromSibling(string spzPath) {
		if (string.IsNullOrEmpty(spzPath)) return current = NoFile;
		string dir = Path.GetDirectoryName(spzPath);
		if (string.IsNullOrEmpty(dir)) return current = NoFile;
		string file = Path.Combine(dir, "NeuMatEx", "worker_samples.json");
		if (!File.Exists(file)) return current = NoFile;
		string json;
		try { json = File.ReadAllText(file); }
		catch (Exception e) { return current = "refused: read failed (" + e.GetType().Name + ")"; }
		return Record(json, BoundHost);
	}

	public static void Reset() {
		current = NoFile;
	}

	/// <summary>Evaluate a worker-sample file text against the host decoder and record the panel state.</summary>
	public static string Record(string json, INeuMatExBoundDecoder host) {
		if (string.IsNullOrEmpty(json)) return current = NoFile;
		NeuMatExWorkerSampleLoadResult load = NeuMatExWorkerSampleLoader.Load(json);
		if (!load.Ok) return current = "refused: " + load.Error;
		if (host == null) return current = "refused: no host decoder bound";
		int n = load.Set.Samples.Count;
		int unmatched = 0;
		for (int i = 0; i < n; i++) {
			NeuMatExShaderBitMatchResult c = NeuMatExWorkerSampleCheck.Check(host, load.Set, i);
			if (c.Matched) return current = RefusedMatchPrefix;
			if (!c.Ok) unmatched++;
		}
		return current = "unmatched: " + unmatched + "/" + n + " samples (Matched stays false; no bit-identity)";
	}
}
}
