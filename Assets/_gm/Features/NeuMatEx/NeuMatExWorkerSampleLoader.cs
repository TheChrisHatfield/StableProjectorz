using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV T12 / R210 CUDA/Python worker-sample loader (fail-closed).
//
// Reads a worker_samples JSON produced by the Python/CUDA worker and validates its shape. It never creates samples,
// never sets Matched, and never claims bit-identity. Checking the samples goes through NeuMatExShaderBitMatchFixture,
// which keeps Matched false in this slice. Host C# is not a worker (host_csharp_self is refused here).

namespace spz.NeuMatEx {

public sealed class NeuMatExWorkerSample {
	public double[] Latent6;
	public NeuMatExVec3 Wi;
	public NeuMatExVec3 Wo;
	public double[] Out5;
}

public sealed class NeuMatExWorkerSampleSet {
	public string DecoderId = string.Empty;
	public string EvalDtype = string.Empty;
	public string CoordFrame = string.Empty;
	public string Packing = string.Empty;
	public double Atol;
	public double Rtol;
	public List<NeuMatExWorkerSample> Samples = new List<NeuMatExWorkerSample>();
}

public sealed class NeuMatExWorkerSampleLoadResult {
	public bool Ok;
	public string Error = string.Empty;
	public NeuMatExWorkerSampleSet Set;
}

public static class NeuMatExWorkerSampleLoader {
	public const string Schema = "neumatex.worker_samples.v1";
	public const string WorkerKind = NeuMatExShaderBitMatchFixture.WorkerKindCuda;
	public const int MaxSamples = 4096;

	public static NeuMatExWorkerSampleLoadResult Load(string json) {
		// t9 loop 25: any cast or parse exception becomes a refusal, so the panel refresh never throws.
		try {
			return LoadCore(json);
		} catch (Exception e) {
			return Fail("worker sample shape rejected (" + e.GetType().Name + ")");
		}
	}

	static NeuMatExWorkerSampleLoadResult LoadCore(string json) {
		JObject doc;
		try {
			doc = JObject.Parse(json ?? string.Empty);
		} catch (Exception e) {
			return Fail("worker sample JSON unreadable: " + e.Message);
		}
		if ((string)doc["schema"] != Schema) return Fail("schema must be " + Schema + " (R210)");
		string kind = (string)doc["worker_kind"];
		if (kind == NeuMatExShaderBitMatchFixture.WorkerKindHostSelf)
			return Fail("host_csharp_self is not a worker; samples refused (R210)");
		if (kind != WorkerKind) return Fail("worker_kind must be " + WorkerKind + " (R210)");

		string decoderId = (string)doc["decoder_id"];
		try {
			NeuMatExDecoderGuard.RequireSha256ContentId(decoderId);
		} catch (ArgumentException e) {
			return Fail("decoder_id: " + e.Message);
		}
		string dtype = (string)doc["eval_dtype"];
		if (dtype != NeuMatExShaderBitMatchFixture.EvalDtypeFp64 && dtype != NeuMatExShaderBitMatchFixture.EvalDtypeFp32)
			return Fail("eval_dtype must be fp64 or fp32 (R210)");
		if ((string)doc["coord_frame"] != NeuMatExMaterialPackage.CoordFrame)
			return Fail("coord_frame must match the package frame (R210)");
		if ((string)doc["packing"] != NeuMatExShaderBitMatchFixture.PackingLog)
			return Fail("packing must be " + NeuMatExShaderBitMatchFixture.PackingLog + " (R210)");

		// atol/rtol are host choices (paper UNRESOLVED). They must be written on the file, not defaulted silently.
		if (!TryPositive(doc["atol"], out double atol)) return Fail("atol must be a positive number on the manifest (R210)");
		if (!TryPositive(doc["rtol"], out double rtol)) return Fail("rtol must be a positive number on the manifest (R210)");

		JArray arr = doc["samples"] as JArray;
		if (arr == null) return Fail("samples array required (R210)");
		if (arr.Count == 0) return Fail("zero worker samples; nothing to check (R210)");
		if (arr.Count > MaxSamples) return Fail("too many worker samples (cap " + MaxSamples + ")");

		var set = new NeuMatExWorkerSampleSet {
			DecoderId = decoderId,
			EvalDtype = dtype,
			CoordFrame = (string)doc["coord_frame"],
			Packing = (string)doc["packing"],
			Atol = atol,
			Rtol = rtol
		};
		for (int i = 0; i < arr.Count; i++) {
			JObject row = arr[i] as JObject;
			if (row == null) return Fail("sample " + i + " is not an object");
			if (!TryVector(row["latent6"], 6, out double[] latent)) return Fail("sample " + i + ": latent6 must be 6 finite numbers");
			if (!TryVector(row["wi"], 3, out double[] wi)) return Fail("sample " + i + ": wi must be 3 finite numbers");
			if (!TryVector(row["wo"], 3, out double[] wo)) return Fail("sample " + i + ": wo must be 3 finite numbers");
			if (!TryVector(row["out5"], 5, out double[] out5)) return Fail("sample " + i + ": out5 must be 5 finite numbers");
			set.Samples.Add(new NeuMatExWorkerSample {
				Latent6 = latent,
				Wi = new NeuMatExVec3(wi[0], wi[1], wi[2]),
				Wo = new NeuMatExVec3(wo[0], wo[1], wo[2]),
				Out5 = out5
			});
		}
		return new NeuMatExWorkerSampleLoadResult { Ok = true, Set = set };
	}

	static bool TryPositive(JToken t, out double v) {
		v = 0;
		if (t == null || t.Type != JTokenType.Float && t.Type != JTokenType.Integer) return false;
		v = (double)t;
		return v > 0 && !double.IsNaN(v) && !double.IsInfinity(v);
	}

	static bool TryVector(JToken t, int n, out double[] v) {
		v = null;
		JArray a = t as JArray;
		if (a == null || a.Count != n) return false;
		var o = new double[n];
		for (int i = 0; i < n; i++) {
			JToken x = a[i];
			if (x == null || (x.Type != JTokenType.Float && x.Type != JTokenType.Integer)) return false;
			double d = (double)x;
			if (double.IsNaN(d) || double.IsInfinity(d)) return false;
			o[i] = d;
		}
		v = o;
		return true;
	}

	static NeuMatExWorkerSampleLoadResult Fail(string error) =>
		new NeuMatExWorkerSampleLoadResult { Ok = false, Error = error };
}

public static class NeuMatExWorkerSampleCheck {
	/// <summary>
	/// Run every loaded sample through the bit-match fixture against the host decoder. The decoder id must match the
	/// file. Matched stays false in this slice (the fixture refuses a match claim), and no bit-identity is claimed.
	/// </summary>
	public static NeuMatExShaderBitMatchResult Check(INeuMatExBoundDecoder host, NeuMatExWorkerSampleSet set, int index) {
		if (host == null) throw new ArgumentNullException(nameof(host));
		if (set == null) throw new ArgumentNullException(nameof(set));
		if (set.DecoderId != host.DecoderId) {
			return new NeuMatExShaderBitMatchResult {
				Ok = false, Matched = false, MayClaimNeuralPathTrace = false,
				Error = "worker decoder_id does not match the host decoder (R210). Fail closed."
			};
		}
		if (index < 0 || index >= set.Samples.Count)
			throw new ArgumentOutOfRangeException(nameof(index));
		NeuMatExWorkerSample s = set.Samples[index];
		return NeuMatExShaderBitMatchFixture.Run(new NeuMatExShaderBitMatchJob {
			Decoder = host,
			Latent6 = s.Latent6,
			Wi = s.Wi,
			Wo = s.Wo,
			WorkerKind = NeuMatExWorkerSampleLoader.WorkerKind,
			WorkerOutput5 = s.Out5,
			EvalDtype = set.EvalDtype,
			Atol = set.Atol,
			Rtol = set.Rtol,
			ViewportCaption = NeuMatExShaderBitMatchFixture.ViewportLabel
		});
	}
}
}
