using System;
using System.IO;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV extract registry persist (R59 / R206).
//
// Saves and restores NeuMatExExtractRegistry as <project>/NeuMatEx/extract_registry.json.
// Same policy as NeuMatExSessionPersist: project folder only. No AppData, no StreamingAssets, no silent dump.
// Load is all-or-nothing: every entry must pass the sha256 format check before any is registered.
// This does not set InferComplete or create any output bytes.

namespace spz.NeuMatEx {

public sealed class NeuMatExExtractRegistryPersistResult {
	public bool Ok;
	public string Error = string.Empty;
	public int Count;
	public string Path = string.Empty;
}

public static class NeuMatExExtractRegistryPersist {
	public const string FileName = "extract_registry.json";
	public const string Schema = "neumatex.extract_registry.v1";

	public static NeuMatExExtractRegistryPersistResult Save(string projectNeuMatExFolder) {
		if (string.IsNullOrEmpty(projectNeuMatExFolder))
			return Fail("no project NeuMatEx/ folder; registry stays session-only (R206)");
		if (!Directory.Exists(projectNeuMatExFolder))
			return Fail("project NeuMatEx/ folder missing (R206)");

		string[] fps = NeuMatExExtractRegistry.Snapshot();
		var arr = new JArray();
		foreach (string fp in fps) arr.Add(fp);
		var doc = new JObject {
			["schema"] = Schema,
			["fingerprints"] = arr
		};
		string path = Path.Combine(projectNeuMatExFolder, FileName);
		File.WriteAllText(path, doc.ToString(Newtonsoft.Json.Formatting.Indented));
		return new NeuMatExExtractRegistryPersistResult { Ok = true, Count = fps.Length, Path = path };
	}

	public static NeuMatExExtractRegistryPersistResult Load(string projectNeuMatExFolder) {
		// t9 loop 29: Save_MGR calls this during project load, so any cast or IO exception must become a refusal.
		try {
			return LoadCore(projectNeuMatExFolder);
		} catch (Exception e) {
			return Fail("extract_registry.json read failed (" + e.GetType().Name + "); nothing loaded");
		}
	}

	static NeuMatExExtractRegistryPersistResult LoadCore(string projectNeuMatExFolder) {
		if (string.IsNullOrEmpty(projectNeuMatExFolder))
			return Fail("no project NeuMatEx/ folder; nothing to load (R206)");
		string path = Path.Combine(projectNeuMatExFolder, FileName);
		if (!File.Exists(path))
			return new NeuMatExExtractRegistryPersistResult { Ok = true, Count = 0, Path = path };

		JObject doc;
		try {
			doc = JObject.Parse(File.ReadAllText(path));
		} catch (Exception e) {
			return Fail("extract_registry.json unreadable: " + e.Message);
		}
		if ((string)doc["schema"] != Schema)
			return Fail("extract_registry.json schema mismatch; refused (R206)");
		JArray arr = doc["fingerprints"] as JArray;
		if (arr == null)
			return Fail("extract_registry.json missing fingerprints array");

		// Validate every entry first; register nothing if any entry is bad.
		var pending = new System.Collections.Generic.List<string>();
		foreach (JToken t in arr) {
			string fp = t.Type == JTokenType.String ? (string)t : null;
			if (!NeuMatExTto.TryRequireNamedExtractFingerprint(fp, out _))
				return Fail("extract_registry.json has a malformed fingerprint; nothing loaded (R59)");
			pending.Add(fp);
		}
		foreach (string fp in pending) NeuMatExExtractRegistry.Register(fp);
		return new NeuMatExExtractRegistryPersistResult { Ok = true, Count = pending.Count, Path = path };
	}

	static NeuMatExExtractRegistryPersistResult Fail(string error) =>
		new NeuMatExExtractRegistryPersistResult { Ok = false, Error = error };
}
}
