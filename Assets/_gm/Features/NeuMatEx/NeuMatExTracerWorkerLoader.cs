using System;
using System.Globalization;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV T6 / R6 / R40: fail-closed loader for an NVDiffRecMC-class tracer worker manifest.
//
// This reads and validates a manifest the worker wrote. It never runs a tracer, never writes G-buffers, never
// sets TTO success, and never claims the paper 128 spp / 1000-step preset was met. The result has no success
// flag on purpose: a valid manifest is a valid shape, not evidence that test-time optimization ran.
// Unity HDRP and host C# are refused as the tracer (R40).

namespace spz.NeuMatEx {

public sealed class NeuMatExTracerWorkerSet {
	public string WorkerKind = string.Empty;
	public string DecoderId = string.Empty;
	public string LmrmFingerprint = string.Empty;
	public int Spp;
	public int Steps;
	public string[] GBufferFingerprints = Array.Empty<string>();
	// True only when the manifest names the paper preset numbers. It is a label, never success.
	public bool NamesPaperPreset;
}

public sealed class NeuMatExTracerWorkerLoadResult {
	public bool Ok;
	public string Error = string.Empty;
	public NeuMatExTracerWorkerSet Set;
}

public static class NeuMatExTracerWorkerLoader {
	public const string Schema = "neumatex.tracer_worker.v1";
	public const string WorkerKind = "nvdiffrecmc_class_worker";
	public const string KindHostSelf = "host_csharp_self";
	public const string KindUnityHdrp = "unity_hdrp";
	public const int PaperSpp = 128;
	public const int PaperSteps = 1000;
	public const int MaxSpp = 65536;
	public const int MaxSteps = 100000;
	public const int MaxGBuffers = 64;

	public static NeuMatExTracerWorkerLoadResult Load(string json) {
		JObject doc;
		try {
			doc = JObject.Parse(json ?? string.Empty);
		} catch (Exception e) {
			return Fail("tracer worker JSON unreadable: " + e.Message);
		}
		// Loop 38 (b9): explicit (string) casts on untrusted fields threw InvalidCastException out of this fail-result
		// loader when a field held an object or array. TextOf turns any non-text value into a refusal instead.
		if (TextOf(doc["schema"]) != Schema) return Fail("schema must be " + Schema + " (T6)");

		string kind = TextOf(doc["worker_kind"]);
		if (kind == KindHostSelf) return Fail("host_csharp_self is not a tracer worker; refused (R40)");
		if (kind == KindUnityHdrp) return Fail("unity_hdrp is not the NVDiffRecMC-class tracer; refused (R40)");
		if (kind != WorkerKind) return Fail("worker_kind must be " + WorkerKind + " (R40)");

		// A success claim from the worker is refused outright. The host decides success, not the worker.
		if (ClaimTrueOrMalformed(doc["success_claimed"]))
			return Fail("success_claimed must be false or absent; TTO success is not decided by a worker (T6)");
		if (ClaimTrueOrMalformed(doc["bit_identity_claimed"]))
			return Fail("bit_identity_claimed must be false or absent (R210)");

		string decoderId = TextOf(doc["decoder_id"]);
		try {
			NeuMatExDecoderGuard.RequireSha256ContentId(decoderId);
		} catch (ArgumentException e) {
			return Fail("decoder_id: " + e.Message);
		}

		string lmrm = TextOf(doc["lmrm_fingerprint"]);
		try {
			NeuMatExDecoderGuard.RequireSha256ContentId(lmrm);
		} catch (ArgumentException e) {
			return Fail("lmrm_fingerprint: " + e.Message);
		}

		if (!TryInt(doc["spp"], 1, MaxSpp, out int spp)) return Fail("spp must be an integer in 1.." + MaxSpp + " (T6)");
		if (!TryInt(doc["steps"], 1, MaxSteps, out int steps)) return Fail("steps must be an integer in 1.." + MaxSteps + " (T6)");

		JArray gb = doc["gbuffer_fingerprints"] as JArray;
		if (gb == null || gb.Count == 0) return Fail("gbuffer_fingerprints required; no fake G-buffers (T6)");
		if (gb.Count > MaxGBuffers) return Fail("too many gbuffer_fingerprints (cap " + MaxGBuffers + ")");
		var fps = new string[gb.Count];
		for (int i = 0; i < gb.Count; i++) {
			string fp = TextOf(gb[i]);
			try {
				NeuMatExDecoderGuard.RequireSha256ContentId(fp);
			} catch (ArgumentException e) {
				return Fail("gbuffer_fingerprints[" + i + "]: " + e.Message);
			}
			if (!NeuMatExExtractRegistry.IsRegistered(fp))
				return Fail("gbuffer_fingerprints[" + i + "] is not a registered extract output; refused (T6)");
			fps[i] = fp;
		}

		var set = new NeuMatExTracerWorkerSet {
			WorkerKind = kind,
			DecoderId = decoderId,
			LmrmFingerprint = lmrm,
			Spp = spp,
			Steps = steps,
			GBufferFingerprints = fps,
			NamesPaperPreset = spp == PaperSpp && steps == PaperSteps
		};
		return new NeuMatExTracerWorkerLoadResult { Ok = true, Set = set };
	}

	// Non-text values (object, array, null) read as empty, so the caller's existing refusals apply.
	static string TextOf(JToken t) {
		var v = t as JValue;
		if (v == null || v.Value == null) return string.Empty;
		return Convert.ToString(v.Value, CultureInfo.InvariantCulture) ?? string.Empty;
	}

	// Absent or exactly false is acceptable. Anything true, or any non-boolean value, is refused.
	static bool ClaimTrueOrMalformed(JToken t) =>
		t != null && (t.Type != JTokenType.Boolean || (bool)t);

	static bool TryInt(JToken t, int min, int max, out int v) {
		v = 0;
		if (t == null || t.Type != JTokenType.Integer) return false;
		// Loop 38 (b9): (long)t threw OverflowException for an integer token beyond long range. Parse the digits instead,
		// so an out-of-range integer is refused like any other out-of-range value.
		if (!long.TryParse(TextOf(t), NumberStyles.AllowLeadingSign,
		        CultureInfo.InvariantCulture, out long l)) return false;
		if (l < min || l > max) return false;
		v = (int)l;
		return true;
	}

	static NeuMatExTracerWorkerLoadResult Fail(string error) =>
		new NeuMatExTracerWorkerLoadResult { Ok = false, Error = error };
}
}
