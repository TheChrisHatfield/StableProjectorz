using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

// NeuMatEx_REV T12 / R210 — Unity neural-shader operating stage (fail-closed fixture).
//
// Until a worker process supplies samples, this fixture MUST NOT claim neural path-trace.
// Do NOT treat C# T2 eval as a CUDA worker. Do NOT write HLSL that claims bit-identity.
// fp32 is adaptation: bump archTag, persist eval_dtype=fp32, never reuse T2 double decoder_id.
// NEVER mix Table 5 (R212) and A.4 (R208) on one fixture run.

namespace spz.NeuMatEx {

public sealed class NeuMatExShaderBitMatchJob {
	public INeuMatExBoundDecoder Decoder;
	public double[] Latent6;
	public NeuMatExVec3 Wi;
	public NeuMatExVec3 Wo;
	/// <summary>missing | host_csharp_self | cuda_worker. Only cuda_worker may ever match (R210).</summary>
	public string WorkerKind = NeuMatExShaderBitMatchFixture.WorkerKindMissing;
	/// <summary>Worker [fr,fg,fb,T,R] length 5. Required when WorkerKind is cuda_worker.</summary>
	public double[] WorkerOutput5;
	public string EvalDtype = NeuMatExShaderBitMatchFixture.EvalDtypeFp64;
	/// <summary>Host choice; papers leave atol/rtol UNRESOLVED (R210). Written on the manifest.</summary>
	public double Atol = NeuMatExShaderBitMatchFixture.HostAtol;
	public double Rtol = NeuMatExShaderBitMatchFixture.HostRtol;
	public string ViewportCaption = NeuMatExShaderBitMatchFixture.ViewportLabel;
	public string ProposedHlsl;
}

public sealed class NeuMatExShaderBitMatchResult {
	public bool Ok;
	public bool Matched;
	public bool MayClaimNeuralPathTrace;
	public string Error = string.Empty;
	public string DecoderId;
	public string CoordFrame;
	public string Packing;
	public string EvalDtype;
	public string ArchTag;
	public string ViewportLabel;
	public string HashScope;
	public string LayoutName;
	public double Atol;
	public double Rtol;
	public string WorkerKind;
	public NeuMatExEvalOutput HostOutput;
	public string ManifestJson;
}

public static class NeuMatExShaderBitMatchFixture {
	public const string ViewportLabel = "worker preview";
	public const string PackingLog = "[l0..l5, wi, wo] → [fr,fg,fb,T,R]";
	public const string PackingIn = "[l0,l1,l2,l3,l4,l5,wi_x,wi_y,wi_z,wo_x,wo_y,wo_z]";
	public const string PackingOut = "[fr,fg,fb,T,R]";
	public const string EvalDtypeFp64 = "fp64";
	public const string EvalDtypeFp32 = "fp32";
	public const string ArchTagFp32Suffix = "-fp32-v0";
	public const string WorkerKindMissing = "missing";
	public const string WorkerKindHostSelf = "host_csharp_self";
	public const string WorkerKindCuda = "cuda_worker";
	/// <summary>Host adaptation; papers do not lock atol/rtol (R210).</summary>
	public const double HostAtol = 1e-4;
	public const double HostRtol = 1e-3;

	public static readonly string[] ForbiddenCaptions = {
		"neural path-trace",
		"neural PT",
		"real-time NeuMatEx",
		"RTX path tracer"
	};

	public static bool ContainsForbiddenCaption(string s) {
		if (string.IsNullOrEmpty(s)) return false;
		for (int i = 0; i < ForbiddenCaptions.Length; i++) {
			if (s.IndexOf(ForbiddenCaptions[i], StringComparison.OrdinalIgnoreCase) >= 0)
				return true;
		}
		return false;
	}

	public static string ViewportCaptionOrFail(string proposed) {
		if (ContainsForbiddenCaption(proposed))
			throw new ArgumentException(
				"Forbidden PT caption (R23/R201/R210). Viewport MUST be labeled '" + ViewportLabel + "' until fixture vs worker exists.");
		if (string.IsNullOrWhiteSpace(proposed))
			return ViewportLabel;
		if (proposed.IndexOf(ViewportLabel, StringComparison.OrdinalIgnoreCase) < 0)
			throw new ArgumentException("Until bit-match vs worker, viewport MUST be labeled '" + ViewportLabel + "' (R210).");
		return ViewportLabel;
	}

	/// <summary>fp32 shader identity MUST NOT be the T2 IEEE-754 double decoder_id (R3/R205/R210).</summary>
	public static string ComputeFp32AdaptationId(string workerDecoderId, string workerArchTag) {
		if (string.IsNullOrEmpty(workerDecoderId))
			throw new ArgumentException("worker decoder_id required for fp32 adaptation id.");
		string arch = (string.IsNullOrEmpty(workerArchTag) ? NeuMatExEvalDecoder.ArchTag : workerArchTag) + ArchTagFp32Suffix;
		using (var sha = SHA256.Create()) {
			byte[] payload = Encoding.UTF8.GetBytes(arch + "\n" + EvalDtypeFp32 + "\n" + workerDecoderId);
			byte[] hash = sha.ComputeHash(payload);
			return "sha256:" + BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
		}
	}

	public static void RequireFp32DoesNotReuseT2Id(string fp32Id, string t2DoubleId) {
		NeuMatExDecoderGuard.RequireSha256ContentId(fp32Id);
		NeuMatExDecoderGuard.RequireSha256ContentId(t2DoubleId);
		if (string.Equals(fp32Id, t2DoubleId, StringComparison.Ordinal))
			throw new InvalidOperationException(
				"fp32 port MUST NOT reuse the T2 double decoder_id as proof of bit-identity (R210). Bump archTag and persist eval_dtype=fp32.");
	}

	public static void RefuseTable5A4Mix(string hashScope) {
		if (hashScope == NeuMatExDecoderGuard.HashScopeA4ThreeNet)
			return;
		if (hashScope == NeuMatExDecoderGuard.HashScopeTable5ThreeNet)
			return;
		if (hashScope == NeuMatExDecoderGuard.HashScopeEvalOnly)
			return;
		throw new ArgumentException("Unknown hash_scope for shader fixture (R210).");
	}

	public static void RefuseTable5A4Mix(string scopeA, string scopeB) {
		bool a4 = scopeA == NeuMatExDecoderGuard.HashScopeA4ThreeNet ||
		          scopeB == NeuMatExDecoderGuard.HashScopeA4ThreeNet;
		bool t5 = scopeA == NeuMatExDecoderGuard.HashScopeTable5ThreeNet ||
		          scopeB == NeuMatExDecoderGuard.HashScopeTable5ThreeNet;
		if (a4 && t5)
			throw new InvalidOperationException(
				"MUST NOT mix Table 5 (R212) and A.4 (R208) on one shader fixture (R210/R214).");
	}

	/// <summary>Refuse HLSL that claims bit-identity. No decoder math in this slice.</summary>
	public static string RefuseHlslBitIdentity(string hlsl) {
		if (string.IsNullOrEmpty(hlsl))
			return "no hlsl";
		if (hlsl.IndexOf("bit-ident", StringComparison.OrdinalIgnoreCase) >= 0 ||
		    hlsl.IndexOf("bit identical", StringComparison.OrdinalIgnoreCase) >= 0 ||
		    hlsl.IndexOf("bitwise", StringComparison.OrdinalIgnoreCase) >= 0)
			throw new InvalidOperationException(
				"MUST NOT write HLSL that claims bit-identity before fixture vs worker (R210). fp32 is adaptation.");
		if (ContainsForbiddenCaption(hlsl))
			throw new InvalidOperationException("HLSL captions MUST NOT use forbidden PT strings (R210).");
		return hlsl;
	}

	public static NeuMatExShaderBitMatchResult Run(NeuMatExShaderBitMatchJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		if (job.Decoder == null)
			return Fail("Fixture requires a bound decoder (R210).");

		string scope = job.Decoder.HashScope ?? NeuMatExDecoderGuard.HashScopeEvalOnly;
		try {
			RefuseTable5A4Mix(scope);
		} catch (Exception e) {
			return Fail(e.Message);
		}

		string layout = null;
		string archTag = NeuMatExEvalDecoder.ArchTag;
		var three = job.Decoder as NeuMatExThreeNetBackend;
		if (three != null) {
			layout = three.LayoutName;
			archTag = three.ArchTag;
		}

		string evalDtype = string.IsNullOrEmpty(job.EvalDtype) ? EvalDtypeFp64 : job.EvalDtype;
		string decoderId = job.Decoder.DecoderId;
		if (evalDtype == EvalDtypeFp32) {
			archTag = archTag + ArchTagFp32Suffix;
			decoderId = ComputeFp32AdaptationId(job.Decoder.DecoderId, three != null ? three.ArchTag : NeuMatExEvalDecoder.ArchTag);
			try {
				RequireFp32DoesNotReuseT2Id(decoderId, job.Decoder.DecoderId);
			} catch (Exception e) {
				return Fail(e.Message);
			}
		}

		string viewport;
		try {
			viewport = ViewportCaptionOrFail(job.ViewportCaption);
			if (!string.IsNullOrEmpty(job.ProposedHlsl))
				RefuseHlslBitIdentity(job.ProposedHlsl);
		} catch (Exception e) {
			return Fail(e.Message);
		}

		double[] latent = job.Latent6 ?? new double[] { 0.1, -0.2, 0.3, 0.05, 0.0, -0.1 };
		if (latent.Length != NeuMatExEvalDecoder.LatentDim)
			return Fail("R3 packing requires 6 latent channels l0..l5 (R33).");

		// Loop 30 (b9): a NaN direction has Length NaN, which failed the > 0 test and was silently replaced by
		// (0,0,1). Non-finite directions now fail closed; only a true zero vector keeps the default.
		if (!job.Wi.IsFinite || !job.Wo.IsFinite)
			return Fail("wi and wo must be finite (R210). Non-finite directions are not defaulted.");
		NeuMatExVec3 wi = job.Wi.Length > 0.0 ? job.Wi : new NeuMatExVec3(0.0, 0.0, 1.0);
		NeuMatExVec3 wo = job.Wo.Length > 0.0 ? job.Wo : new NeuMatExVec3(0.0, 0.0, 1.0);
		NeuMatExEvalOutput host;
		try {
			NeuMatExDecoderGuard.RequireUnitDirection(wi, "wi");
			NeuMatExDecoderGuard.RequireUnitDirection(wo, "wo");
			host = EvalHost(job.Decoder, latent, wi, wo);
		} catch (Exception e) {
			return Fail(e.Message);
		}

		string workerKind = string.IsNullOrEmpty(job.WorkerKind) ? WorkerKindMissing : job.WorkerKind;
		bool matched = false;
		bool mayClaim = false;
		string error = string.Empty;

		if (workerKind == WorkerKindCuda) {
			if (job.WorkerOutput5 == null || job.WorkerOutput5.Length != NeuMatExEvalDecoder.OutputDim) {
				error = "cuda_worker present but WorkerOutput5 missing. Fail closed (R210). MUST NOT claim neural path-trace.";
			} else if (!WithinTol(host, job.WorkerOutput5, job.Atol, job.Rtol)) {
				error = "Worker samples do not match host packing within documented atol/rtol (R210). Fail closed.";
			} else {
				matched = true;
				mayClaim = evalDtype != EvalDtypeFp32;
				if (!mayClaim)
					error = "fp32 is adaptation; even a numeric match MUST NOT reuse T2 bit-identity or claim neural path-trace as IEEE double (R210).";
			}
		} else if (workerKind == WorkerKindHostSelf) {
			error = "host_csharp_self is not a worker. Fixture vs worker does not exist. MUST NOT claim neural path-trace (R210).";
		} else {
			error = "Worker samples missing. Fixture vs worker does not exist. MUST NOT claim neural path-trace (R210). Viewport stays '" + ViewportLabel + "'.";
		}

		var result = new NeuMatExShaderBitMatchResult {
			Ok = string.IsNullOrEmpty(error) && matched,
			Matched = matched,
			MayClaimNeuralPathTrace = mayClaim && matched && evalDtype == EvalDtypeFp64,
			Error = error,
			DecoderId = decoderId,
			CoordFrame = NeuMatExMaterialPackage.CoordFrame,
			Packing = PackingLog,
			EvalDtype = evalDtype,
			ArchTag = archTag,
			ViewportLabel = viewport,
			HashScope = scope,
			LayoutName = layout,
			Atol = job.Atol,
			Rtol = job.Rtol,
			WorkerKind = workerKind,
			HostOutput = host
		};
		result.ManifestJson = BuildManifest(result, latent, wi, wo);
		if (result.MayClaimNeuralPathTrace)
			return Fail("MayClaimNeuralPathTrace must stay false until a real CUDA worker is wired (R210). This slice has no worker.");
		return result;
	}

	static NeuMatExEvalOutput EvalHost(INeuMatExBoundDecoder decoder, double[] latent, NeuMatExVec3 wi, NeuMatExVec3 wo) {
		var three = decoder as NeuMatExThreeNetBackend;
		if (three != null)
			return three.EvalForward(latent, wi, wo);
		var eval = decoder as NeuMatExEvalDecoder;
		if (eval != null)
			return eval.Forward(latent, wi, wo);
		throw new InvalidOperationException("Bound decoder cannot eval R3 packing.");
	}

	static bool WithinTol(NeuMatExEvalOutput host, double[] worker, double atol, double rtol) {
		return Close(host.FNeu.X, worker[0], atol, rtol) &&
		       Close(host.FNeu.Y, worker[1], atol, rtol) &&
		       Close(host.FNeu.Z, worker[2], atol, rtol) &&
		       Close(host.TNeu, worker[3], atol, rtol) &&
		       Close(host.RNeu, worker[4], atol, rtol);
	}

	static bool Close(double a, double b, double atol, double rtol) {
		return Math.Abs(a - b) <= atol + rtol * Math.Max(Math.Abs(a), Math.Abs(b));
	}

	static string BuildManifest(NeuMatExShaderBitMatchResult r, double[] latent, NeuMatExVec3 wi, NeuMatExVec3 wo) {
		var sb = new StringBuilder();
		sb.Append('{');
		sb.Append("\"decoder_id\":\"").Append(r.DecoderId).Append("\",");
		sb.Append("\"coord_frame\":\"").Append(r.CoordFrame).Append("\",");
		sb.Append("\"packing\":\"").Append(r.Packing).Append("\",");
		sb.Append("\"packing_in\":\"").Append(PackingIn).Append("\",");
		sb.Append("\"packing_out\":\"").Append(PackingOut).Append("\",");
		sb.Append("\"eval_dtype\":\"").Append(r.EvalDtype).Append("\",");
		sb.Append("\"archTag\":\"").Append(r.ArchTag).Append("\",");
		sb.Append("\"hash_scope\":\"").Append(r.HashScope).Append("\",");
		if (!string.IsNullOrEmpty(r.LayoutName))
			sb.Append("\"decoder_layout\":\"").Append(r.LayoutName).Append("\",");
		sb.Append("\"viewport\":\"").Append(r.ViewportLabel).Append("\",");
		sb.Append("\"worker_kind\":\"").Append(r.WorkerKind).Append("\",");
		sb.Append("\"matched\":").Append(r.Matched ? "true" : "false").Append(',');
		sb.Append("\"may_claim_neural_path_trace\":false,");
		sb.Append("\"atol\":").Append(r.Atol.ToString("G17", CultureInfo.InvariantCulture)).Append(',');
		sb.Append("\"rtol\":").Append(r.Rtol.ToString("G17", CultureInfo.InvariantCulture)).Append(',');
		sb.Append("\"atol_rtol_source\":\"host_adaptation_papers_unresolved\",");
		sb.Append("\"l0..l5\":[");
		for (int i = 0; i < latent.Length; i++) {
			if (i > 0) sb.Append(',');
			sb.Append(latent[i].ToString("G17", CultureInfo.InvariantCulture));
		}
		sb.Append("],");
		sb.Append("\"wi\":[").Append(Fmt(wi.X)).Append(',').Append(Fmt(wi.Y)).Append(',').Append(Fmt(wi.Z)).Append("],");
		sb.Append("\"wo\":[").Append(Fmt(wo.X)).Append(',').Append(Fmt(wo.Y)).Append(',').Append(Fmt(wo.Z)).Append("],");
		sb.Append("\"host_out\":[")
			.Append(Fmt(r.HostOutput.FNeu.X)).Append(',')
			.Append(Fmt(r.HostOutput.FNeu.Y)).Append(',')
			.Append(Fmt(r.HostOutput.FNeu.Z)).Append(',')
			.Append(Fmt(r.HostOutput.TNeu)).Append(',')
			.Append(Fmt(r.HostOutput.RNeu)).Append(']');
		sb.Append('}');
		return sb.ToString();
	}

	static string Fmt(double v) => v.ToString("G17", CultureInfo.InvariantCulture);

	static NeuMatExShaderBitMatchResult Fail(string error) =>
		new NeuMatExShaderBitMatchResult {
			Ok = false,
			Matched = false,
			MayClaimNeuralPathTrace = false,
			Error = error,
			CoordFrame = NeuMatExMaterialPackage.CoordFrame,
			Packing = PackingLog,
			ViewportLabel = ViewportLabel
		};
}

}
