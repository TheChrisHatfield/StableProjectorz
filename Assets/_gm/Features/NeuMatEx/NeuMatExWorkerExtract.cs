using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV cmp-53 (P1 worker-extract): host-side acceptance of a worker-written extract manifest.
//
// The worker (CUDA or Python) runs LMRM and writes output files plus this manifest. The host never runs a DiT.
// Acceptance hashes every named output and registers its fingerprint only when every output verifies. Nothing is
// registered on any refusal. The host forces InferComplete false and Success false; a worker claim of either is refused.
// Live view pixel delivery to the worker is still OPEN and is not implemented here.

namespace spz.NeuMatEx {

public sealed class NeuMatExWorkerExtractResult {
	public bool Ok;
	public string Error = string.Empty;
	public List<string> Fingerprints = new List<string>();
}

public static class NeuMatExWorkerExtract {
	public const string Schema = "neumatex.worker_extract.v1";
	public const string ManifestFileName = "extract_worker_mvp.json";
	public const string KindCuda = "cuda_worker";
	public const string KindPython = "python_worker";
	public const string KindHostSelf = "host_csharp_self";
	public const string KindUnityHdrp = "unity_hdrp";
	public const string ProfileMvp = "mvp";
	public const int ViewCount = 6;
	public const int MaxOutputs = 64;

	/// <summary>Validate the worker manifest, hash each output in folder, then register only if all verify.</summary>
	public static NeuMatExWorkerExtractResult Accept(string json, string folder) {
		if (string.IsNullOrEmpty(folder)) return Fail("no worker output folder (fail closed)");
		if (!Directory.Exists(folder)) return Fail("worker output folder does not exist (fail closed)");

		JObject doc;
		try {
			doc = JObject.Parse(json ?? string.Empty);
		} catch (Exception e) {
			return Fail("worker extract JSON unreadable: " + e.Message);
		}
		if ((string)doc["schema"] != Schema) return Fail("schema must be " + Schema + " (cmp-53)");

		string kind = (string)doc["worker_kind"];
		if (kind == KindHostSelf) return Fail("host_csharp_self is not a worker; refused (R40/R210)");
		if (kind == KindUnityHdrp) return Fail("unity_hdrp is not a worker; refused (R40)");
		if (kind != KindCuda && kind != KindPython) return Fail("worker_kind must be cuda_worker or python_worker");

		if (ClaimTrueOrMalformed(doc["inference_complete"]))
			return Fail("worker must not claim inference_complete; host forces InferComplete false");
		if (ClaimTrueOrMalformed(doc["success_claimed"]))
			return Fail("success_claimed must be false or absent; success is not decided by a worker");

		if ((string)doc["profile"] != ProfileMvp) return Fail("worker extract is mvp only; paper 17+6 refused here (R17/R202)");
		JToken vc = doc["view_count"];
		if (vc == null || vc.Type != JTokenType.Integer || (int)vc != ViewCount)
			return Fail("view_count must be " + ViewCount + " for mvp (six live views, no silent pad)");

		string decoderId = (string)doc["decoder_id"];
		try {
			NeuMatExDecoderGuard.RequireSha256ContentId(decoderId);
		} catch (ArgumentException e) {
			return Fail("decoder_id: " + e.Message);
		}

		JArray outs = doc["outputs"] as JArray;
		if (outs == null || outs.Count == 0) return Fail("outputs array required and non-empty");
		if (outs.Count > MaxOutputs) return Fail("too many outputs (cap " + MaxOutputs + ")");

		var seen = new HashSet<string>(StringComparer.Ordinal);
		var fingerprints = new List<string>();
		for (int i = 0; i < outs.Count; i++) {
			JObject row = outs[i] as JObject;
			if (row == null) return Fail("output " + i + " is not an object");
			string name = (string)row["name"];
			string fp = (string)row["fingerprint"];
			if (string.IsNullOrEmpty(name) || Path.GetFileName(name) != name || name == "." || name == "..")
				return Fail("output " + i + ": name must be a plain filename inside the worker folder");
			if (!seen.Add(name)) return Fail("output " + i + ": duplicate name " + name);
			try {
				NeuMatExDecoderGuard.RequireSha256ContentId(fp);
			} catch (ArgumentException e) {
				return Fail("output " + i + " fingerprint: " + e.Message);
			}
			string path = Path.Combine(folder, name);
			if (!File.Exists(path)) return Fail("output " + i + ": file missing: " + name);
			if (!string.Equals(NeuMatExCheckpointProbe.Sha256File(path), fp, StringComparison.Ordinal))
				return Fail("output " + i + ": SHA-256 mismatch for " + name + "; nothing registered");
			fingerprints.Add(fp);
		}

		// Register only after every output verified, so a single bad output leaves the registry untouched.
		foreach (string fp in fingerprints) NeuMatExExtractRegistry.Register(fp);
		return new NeuMatExWorkerExtractResult { Ok = true, Fingerprints = fingerprints };
	}

	/// <summary>
	/// JobApi entry point (cmp-53). Source: the rpc worker_extract_json if given, else the sibling
	/// NeuMatEx/extract_worker_mvp.json of the last .spz. No file and no rpc json = nothing to accept, so the
	/// existing fail-closed LMRM path runs unchanged. Outputs live in the NeuMatEx/ folder beside the .spz.
	/// </summary>
	public static bool TryAcceptForProject(string spzPath, string rpcJson, out string error) {
		error = string.Empty;
		string folder = NeuMatExSessionPersist.ProjectFolderFor(spzPath ?? string.Empty);
		string json = rpcJson;
		if (string.IsNullOrEmpty(json)) {
			if (string.IsNullOrEmpty(folder)) return true;
			string sibling = Path.Combine(folder, ManifestFileName);
			if (!File.Exists(sibling)) return true;
			json = File.ReadAllText(sibling);
		} else if (string.IsNullOrEmpty(folder)) {
			error = "worker_extract_json needs a project .spz folder (fail closed)";
			return false;
		}
		NeuMatExWorkerExtractResult r = Accept(json, folder);
		if (!r.Ok) {
			error = "worker extract refused: " + r.Error;
			return false;
		}
		return true;
	}

	// Absent or exactly false is acceptable. Anything true, or any non-boolean value, is refused.
	static bool ClaimTrueOrMalformed(JToken t) =>
		t != null && (t.Type != JTokenType.Boolean || (bool)t);

	static NeuMatExWorkerExtractResult Fail(string error) =>
		new NeuMatExWorkerExtractResult { Ok = false, Error = error };
}
}
