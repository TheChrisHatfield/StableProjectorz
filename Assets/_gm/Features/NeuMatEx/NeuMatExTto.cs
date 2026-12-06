using System;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV T6 TTO freeze map (R6, R8, R97, R202).
//
// Fail-closed EditMode stub: optimize a dummy triplane only. MUST NOT step D_neu
// (that is R208 extract train / R212 Table 5 train). Sequential LMRM vs tracer (R8).
// paper starts lambda_reg=2.0 (A.2); tto_arm required (R202). 1000 steps / 15 min
// are SOURCE_VERIFIED A.2 and MUST NOT be fake-success.

namespace spz.NeuMatEx {

public sealed class NeuMatExTtoJob {
	public string Kind = NeuMatExTto.KindTto;
	public string Profile = "mvp";
	public string TtoArm;
	public string DecoderLayout;
	public NeuMatExThreeNetBackend FrozenDecoder;
	public double LambdaReg = NeuMatExTto.PaperLambdaReg;
	public string ProbeId;
	public string Mis;
	public string ViewPolicy = NeuMatExTto.ViewPolicySixLive;
	public bool LmrmResident;
	public bool TtoTracerResident;
	public bool WanResident;
	public bool CachedLmrmPrior;
	/// <summary>cmp-28 / R59: named extract fingerprint (sha256:&lt;64 hex&gt;) for the cached LMRM G-buffers.</summary>
	public string CachedLmrmFingerprint = string.Empty;
	public bool DetachedImportanceSampling = true;
	public bool UseUnityHdrpTracer;
	public bool TouchDecoderWeights;
	public bool ClaimPaperComplete;
	public bool PeerHeavyJobInFlight;
	public string PeerHeavyKind;
	public int StubSteps = NeuMatExTto.EditModeStubSteps;
	public int Spp = 8;
	public double AdamLr = NeuMatExTto.PaperAdamLr;
	public bool SkipOccupancyAcquire;
}

public sealed class NeuMatExTtoResult {
	public bool Ok;
	public string Error = string.Empty;
	public string Stage = "error";
	public bool Done;
	public string DecoderId = string.Empty;
	public string HashScope = string.Empty;
	public string TtoArm = string.Empty;
	public double LambdaReg;
	public string Mis = string.Empty;
	public double[] Triplane;
	public string FrozenDecoderIdBefore = string.Empty;
	public string FrozenDecoderIdAfter = string.Empty;
	public string ManifestJson = string.Empty;
	public int StepsRun;
	public int StepsScheduledPaper = NeuMatExTto.PaperTtoSteps;
}

public static class NeuMatExTto {
	public const string KindTto = "tto";
	public const string StageTto = "tto";
	/// <summary>cmp-68: false until a real CRF step is wired. While false, TTO refuses at stage crf_unwired.</summary>
	public const bool CrfWired = false;
	public const string ArmPbrOnly = "pbr_only";
	public const string ArmNeuralOnly = "neural_only";
	public const string ArmUnregularized = "unregularized";
	public const string ArmUncertaintyGuided = "uncertainty_guided";
	public const string MisPaper = "cosine_two_ggx_balance";
	public const string MisMvpAdaptation = "ggx_proxy_adaptation";
	public const string ViewPolicySixLive = "six_live";
	public const string ViewPolicyPaper176 = "paper_17_6";
	public const double PaperLambdaReg = 2.0;
	public const double PaperAdamLr = 5e-3;
	public const int PaperSpp = 128;
	public const int PaperTtoSteps = 1000;
	public const int EditModeStubSteps = 4;
	public const int TriplaneStubDim = 8;

	static string _heavyKind;

	public static bool HeavyJobInFlight => _heavyKind != null;
	public static string HeavyKind => _heavyKind;

	public static bool TryAcquireHeavy(string kind, out string error) {
		if (string.IsNullOrWhiteSpace(kind)) {
			error = "heavy job kind required (R202).";
			return false;
		}
		if (_heavyKind != null) {
			error = "second overlapping " + kind + " fails; " + _heavyKind +
				" already in flight (R8/R202). MUST NOT queue silently.";
			return false;
		}
		_heavyKind = kind;
		error = null;
		return true;
	}

	public static void ReleaseHeavy() { _heavyKind = null; }

	public const string ErrorCachedGBufferNoFingerprint =
		"cached LMRM G-buffers refused: no named extract fingerprint (R59). MUST NOT invent buffers.";
	public const string ErrorUnverifiedExtractFingerprint =
		"cached LMRM fingerprint matches no registered extract output (R59). MUST NOT invent buffers.";

	/// <summary>cmp-28 / R59: cached G-buffers are accepted only with a named extract fingerprint (sha256:&lt;64 hex&gt;).</summary>
	public static bool TryRequireNamedExtractFingerprint(string fingerprint, out string error) {
		error = null;
		if (string.IsNullOrWhiteSpace(fingerprint)) {
			error = ErrorCachedGBufferNoFingerprint;
			return false;
		}
		try {
			NeuMatExDecoderGuard.RequireSha256ContentId(fingerprint);
		} catch (ArgumentException) {
			error = ErrorCachedGBufferNoFingerprint + " (fingerprint must be sha256:<64 hex>)";
			return false;
		}
		return true;
	}

	public static bool IsAllowedArm(string arm) =>
		arm == ArmPbrOnly || arm == ArmNeuralOnly ||
		arm == ArmUnregularized || arm == ArmUncertaintyGuided;

	public static NeuMatExTtoResult Run(NeuMatExTtoJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		bool acquired = false;
		if (!job.SkipOccupancyAcquire) {
			if (!TryAcquireHeavy(KindTto, out string occErr))
				return Fail(occErr);
			acquired = true;
		}
		try {
			return RunUnguarded(job);
		} finally {
			if (acquired) ReleaseHeavy();
		}
	}

	static NeuMatExTtoResult RunUnguarded(NeuMatExTtoJob job) {
		if (job.PeerHeavyJobInFlight)
			return Fail("second overlapping tto fails; " +
				(string.IsNullOrWhiteSpace(job.PeerHeavyKind) ? "extract" : job.PeerHeavyKind) +
				" already in flight (R8/R202).");
		if (!string.Equals(job.Kind, KindTto, StringComparison.Ordinal))
			return Fail("T6 kind must be tto (R202).");
		if (string.Equals(job.Profile, NeuMatExPathCThreeNetTrain.ProfilePathC, StringComparison.Ordinal))
			return Fail("TTO is extract Path B, not path_c Generate (R6/R207).");
		bool paper = string.Equals(job.Profile, "paper", StringComparison.Ordinal);
		if (!paper && !string.Equals(job.Profile, "mvp", StringComparison.Ordinal))
			return Fail("TTO profile must be mvp or paper (R46/R202).");

		if (string.IsNullOrWhiteSpace(job.TtoArm))
			return Fail("tto_arm required (R202). MUST NOT default to uncertainty_guided.");
		if (!IsAllowedArm(job.TtoArm))
			return Fail("tto_arm must be pbr_only|neural_only|unregularized|uncertainty_guided (R202).");

		if (job.LmrmResident && job.TtoTracerResident)
			return Fail("MUST NOT keep LMRM and TTO resident together (R8/R60). Sequential unload only.");
		if (job.WanResident && job.TtoTracerResident)
			return Fail("Wan/LMRM weights MUST unload before TTO (R8/R59).");
		if (job.UseUnityHdrpTracer)
			return Fail("Unity HDRP is not the TTO tracer (R40/R96).");
		if (!job.DetachedImportanceSampling)
			return Fail("TTO importance sampling MUST be detached (R71/R97).");

		if (job.FrozenDecoder == null)
			return Fail("frozen decoder_id required (A.4 extract or Table 5). MUST NOT TTO unlabeled stubs (R6/R205).");
		if (string.IsNullOrWhiteSpace(job.DecoderLayout))
			return Fail("decoder_layout must be named on TTO (R202).");
		if (job.FrozenDecoder.HashScope == NeuMatExDecoderGuard.HashScopeEvalOnly ||
		    job.DecoderLayout == NeuMatExDecoderLayout.MvpEvalOnly)
			return Fail("MUST NOT TTO against eval_only / mvp_eval_only (R205/R6).");
		if (job.DecoderLayout == NeuMatExDecoderLayout.MvpLmrm)
			return Fail("TTO MUST NOT treat mvp_lmrm / Wan as D_neu (R5/R6). Frozen decoder is A.4 extract or Table 5.");
		if (job.DecoderLayout != NeuMatExDecoderLayout.A4Extract &&
		    job.DecoderLayout != NeuMatExDecoderLayout.Table5TrmBasis)
			return Fail("TTO decoder_layout MUST be a4_extract or table5_trm_basis (R202). Never mixed unlabeled.");
		try {
			NeuMatExDecoderLayout.RequireLayoutMatchesScope(job.DecoderLayout, job.FrozenDecoder.HashScope);
		} catch (ArgumentException e) {
			return Fail("mixed unlabeled decoder refused: " + e.Message);
		}
		if (!string.Equals(job.DecoderLayout, job.FrozenDecoder.LayoutName, StringComparison.Ordinal))
			return Fail("decoder_layout does not match frozen net. MUST NOT mix A.4 and Table 5 (R192/R202).");
		try {
			NeuMatExDecoderGuard.RequireSha256ContentId(job.FrozenDecoder.DecoderId);
		} catch (ArgumentException e) {
			return Fail(e.Message);
		}

		if (paper) {
			if (Math.Abs(job.LambdaReg - PaperLambdaReg) > 1e-12)
				return Fail("paper TTO starts lambda_reg=2.0 (R6/R201). Recorded start is not a sweep default.");
			if (string.IsNullOrWhiteSpace(job.ProbeId))
				return Fail("paper TTO job_start without probe_id MUST fail (R54/R202).");
			if (job.Mis != MisPaper)
				return Fail("paper TTO MUST name mis=cosine_two_ggx_balance (R41/R203).");
			if (job.ViewPolicy != ViewPolicyPaper176)
				return Fail("paper TTO with fewer than 17+6 frames MUST refuse (R17/R202).");
			if (job.Spp != PaperSpp)
				return Fail("paper TTO spp is 128; fewer spp is adaptation and MUST be labeled (R82). This stub refuses unlabeled spp.");
			if (Math.Abs(job.AdamLr - PaperAdamLr) > 1e-12)
				return Fail("paper TTO Adam lr is 5e-3 (R81).");
			if (job.ClaimPaperComplete)
				return Fail("1000 steps / ~15 min A100 MUST NOT be fake-success (R6/R81). EditMode stub only.");
			if (job.StubSteps >= PaperTtoSteps)
				return Fail("EditMode MUST NOT run paper 1000 TTO steps (R6). Stub steps only.");
		} else {
			if (job.Mis != MisMvpAdaptation)
				return Fail("mvp TTO MUST label mis=ggx_proxy_adaptation (R203). Unlabeled proxy fails.");
			if (job.ViewPolicy != ViewPolicySixLive)
				return Fail("mvp TTO view_policy is six_live (R17/R202).");
		}

		if (job.TtoArm == ArmUncertaintyGuided && !job.CachedLmrmPrior)
			return Fail("uncertainty_guided TTO requires cached LMRM prior (R6/R59). MUST NOT re-run LMRM each step.");
		if (job.CachedLmrmPrior) {
			if (!TryRequireNamedExtractFingerprint(job.CachedLmrmFingerprint, out string fpErr))
				return Fail(fpErr);
			if (!NeuMatExExtractRegistry.IsRegistered(job.CachedLmrmFingerprint))
				return Fail(ErrorUnverifiedExtractFingerprint);
		}

		if (job.StubSteps <= 0)
			return Fail("TTO stub steps must be positive.");
		if (job.StubSteps > EditModeStubSteps * 4)
			return Fail("EditMode stub steps only (R6). Full NVDiffRecMC TTO is not this slice.");

		string idBefore = job.FrozenDecoder.DecoderId;
		string fpBefore = job.FrozenDecoder.Fingerprint;
		if (job.TouchDecoderWeights)
			return Fail("MUST NOT optimize decoder weights (R208/R212). TTO freezes D_neu and material MLP (R6/R97).");

		var tri = new double[TriplaneStubDim];
		for (int s = 0; s < job.StubSteps; s++) {
			int i = s % tri.Length;
			double photo = tri[i] * tri[i];
			double reg = job.TtoArm == ArmUnregularized || job.TtoArm == ArmPbrOnly
				? 0.0
				: job.LambdaReg * (tri[(i + 1) % tri.Length] * tri[(i + 1) % tri.Length]);
			double g = 2.0 * tri[i] + (reg == 0.0 ? 0.0 : 0.01);
			tri[i] -= job.AdamLr * (photo + g);
		}

		if (job.FrozenDecoder.Fingerprint != fpBefore ||
		    job.FrozenDecoder.DecoderId != idBefore)
			return Fail("MUST NOT optimize decoder weights (R208/R212). Decoder fingerprint changed during TTO.");

		var r = new NeuMatExTtoResult {
			Ok = true,
			Stage = StageTto,
			Done = true,
			DecoderId = idBefore,
			HashScope = job.FrozenDecoder.HashScope,
			TtoArm = job.TtoArm,
			LambdaReg = job.LambdaReg,
			Mis = job.Mis,
			Triplane = tri,
			FrozenDecoderIdBefore = idBefore,
			FrozenDecoderIdAfter = job.FrozenDecoder.DecoderId,
			StepsRun = job.StubSteps,
			StepsScheduledPaper = PaperTtoSteps
		};
		r.ManifestJson = Manifest(job, r);
		return r;
	}

	static string Manifest(NeuMatExTtoJob job, NeuMatExTtoResult r) {
		return new JObject {
			["kind"] = KindTto,
			["profile"] = job.Profile,
			["tto_arm"] = job.TtoArm,
			["decoder_layout"] = job.DecoderLayout,
			["hash_scope"] = r.HashScope,
			["decoder_id"] = r.DecoderId,
			["lambda_reg"] = job.LambdaReg,
			["lambda_reg_paper_start"] = PaperLambdaReg,
			["adam_lr"] = job.AdamLr,
			["spp"] = job.Spp,
			["mis"] = job.Mis,
			["view_policy"] = job.ViewPolicy,
			["probe_id"] = job.ProbeId ?? "",
			["cached_lmrm_prior"] = job.CachedLmrmPrior,
			["cached_lmrm_fingerprint"] = job.CachedLmrmFingerprint ?? "",
			["detached_is"] = job.DetachedImportanceSampling,
			["steps_run"] = r.StepsRun,
			["steps_scheduled_paper"] = PaperTtoSteps,
			["paper_complete"] = false,
			["claims_paper_tto"] = false,
			["freeze"] = "D_neu+material_mlp",
			["opt"] = "triplane_stub+crf_unwired",
			["tracer"] = "editmode_stub_not_nvdifrecmc",
			["sequential_unload"] = !(job.LmrmResident || job.WanResident)
		}.ToString(Newtonsoft.Json.Formatting.None);
	}

	static NeuMatExTtoResult Fail(string error) =>
		new NeuMatExTtoResult { Ok = false, Error = error, Stage = "error", Done = true };
}

}
