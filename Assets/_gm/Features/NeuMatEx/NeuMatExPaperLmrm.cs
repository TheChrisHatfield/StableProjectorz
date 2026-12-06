using System;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV T8 paper-profile LMRM scaffold (R5, R17, R202, R204).
//
// Wan2.1-1.3B, 17 orbital (video VAE) + 6 canonical (image VAE).
// MUST NOT download Wan. Missing weights fail closed (not silent success).
// MUST NOT treat six live SPZ cameras as paper 17+6 (R17/R202).
// MUST NOT mix path_c Cosmos (R207/R214) or Table 5 albedo 4x64 (R192) into this job.

namespace spz.NeuMatEx {

public sealed class NeuMatExPaperLmrmJob {
	public string Kind = NeuMatExPaperLmrm.KindExtract;
	public string Profile = NeuMatExPaperLmrm.ProfilePaper;
	public string ViewPolicy = NeuMatExPaperLmrm.ViewPolicyPaper176;
	public string DecoderLayout = NeuMatExThreeNetBackend.DecoderLayout;
	public int OrbitalCount = NeuMatExPaperLmrm.PaperOrbitalViews;
	public int CanonicalCount = NeuMatExPaperLmrm.PaperCanonicalViews;
	/// <summary>Test poison: claim weights without a file. Disk probe is T5's wan2.1-1.3b.safetensors name.</summary>
	public bool WanWeightsPresent;
	public string WeightSearchDirectory;
	public bool PadSixToTwentyThree;
	public bool ContactSheetUnsplit;
	public bool ClaimCosmosGenerate;
}

public sealed class NeuMatExPaperLmrmResult {
	public bool Ok;
	public string Error = string.Empty;
	public string Stage = "error";
	public string LoggedProfile = string.Empty;
	public string ViewPolicy = string.Empty;
	public string ManifestJson = string.Empty;
	public int OrbitalCount;
	public int CanonicalCount;
	public bool InferenceRan;
}

public static class NeuMatExPaperLmrm {
	public const string KindExtract = "extract";
	public const string KindGenerate = "generate";
	public const string KindPathCThreeNetTrain = "path_c_three_net_train";
	public const string ProfilePaper = "paper";
	public const string ProfileMvp = "mvp";
	public const string ProfilePathC = "path_c";
	public const string ViewPolicySixLive = "six_live";
	public const string ViewPolicyPaper176 = "paper_17_6";
	public const int PaperOrbitalViews = 17;
	public const int PaperCanonicalViews = 6;
	public const int LiveViewCap = 6;
	public const int PaperInputH = 512;
	public const int PaperInputW = 512;
	public const int DitBlocks = 30;
	public const int DitWidth = 1536;
	public const int DitHeads = 12;
	public const int DitFfnInner = 8960;
	public const int PatchT = 1;
	public const int PatchH = 2;
	public const int PatchW = 2;
	public const int Timestep = 0;
	public const string Rope = "3d";
	public const string Backbone = "Wan2.1-1.3B";
	public const string StageLmrm = "lmrm";
	public const string ForbiddenGenerateCaption = "NeuMatEx generate";
	public const string UiCaption = "LMRM extract";

	public static JObject PaperArchFields() => new JObject {
		["backbone"] = Backbone,
		["input_h"] = PaperInputH,
		["input_w"] = PaperInputW,
		["dit_blocks"] = DitBlocks,
		["dit_width"] = DitWidth,
		["dit_heads"] = DitHeads,
		["dit_ffn_inner"] = DitFfnInner,
		["patch"] = PatchT + "x" + PatchH + "x" + PatchW,
		["rope"] = Rope,
		["timestep"] = Timestep,
		["single_step"] = true,
		["null_text"] = true,
		["orbital_video_vae"] = PaperOrbitalViews,
		["canonical_image_vae"] = PaperCanonicalViews
	};

	public static bool IsForbiddenCaption(string s) =>
		!string.IsNullOrEmpty(s) &&
		s.IndexOf(ForbiddenGenerateCaption, StringComparison.OrdinalIgnoreCase) >= 0;

	public static NeuMatExPaperLmrmResult LockViews(NeuMatExPaperLmrmJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		if (!string.Equals(job.Kind, KindExtract, StringComparison.Ordinal))
			return Fail("T8 kind must be extract (R5/R202). generate/path_c_three_net_train is Cosmos/T10, not Wan LMRM.");
		if (job.ClaimCosmosGenerate)
			return Fail("MUST NOT mix path_c Cosmos Generate with paper Wan LMRM (R35/R207).");
		if (string.Equals(job.Profile, ProfilePathC, StringComparison.Ordinal))
			return Fail("T8 MUST NOT use profile=path_c (Cosmos, R214). Use paper or mvp.");
		if (!string.Equals(job.Profile, ProfilePaper, StringComparison.Ordinal) &&
		    !string.Equals(job.Profile, ProfileMvp, StringComparison.Ordinal))
			return Fail("T8 profile must be paper or mvp (R46/R202).");
		if (job.ViewPolicy != ViewPolicySixLive && job.ViewPolicy != ViewPolicyPaper176)
			return Fail("view_policy must be six_live or paper_17_6 (R202).");
		if (job.PadSixToTwentyThree)
			return Fail("MUST NOT silently duplicate six views into 23 tiles (R53/R202).");
		if (job.ContactSheetUnsplit)
			return Fail("contact sheet MUST be split into views before LMRM encode (R53).");
		// Loop 22 fix: negative or empty view counts passed the mvp caps (the sum and canonical checks never saw them).
		if (job.OrbitalCount < 0 || job.CanonicalCount < 0)
			return Fail("view counts must be non-negative (R17/R202).");
		if (job.OrbitalCount + job.CanonicalCount == 0)
			return Fail("at least one view is required before LMRM encode (R17/R202).");

		bool paper = string.Equals(job.Profile, ProfilePaper, StringComparison.Ordinal);
		if (paper && job.ViewPolicy == ViewPolicySixLive)
			return Fail("MUST NOT substitute live 6-view SPZ captures as paper-profile LMRM (R17/R202/R204).");
		if (paper && (job.OrbitalCount < PaperOrbitalViews || job.CanonicalCount < PaperCanonicalViews))
			return Fail("profile=paper requires 17 orbital + 6 canonical frames (R5/R17/R202).");
		if (paper && job.ViewPolicy != ViewPolicyPaper176)
			return Fail("profile=paper requires view_policy=paper_17_6 (R202).");
		if (!paper && job.ViewPolicy == ViewPolicySixLive &&
		    (job.OrbitalCount + job.CanonicalCount > LiveViewCap) &&
		    job.OrbitalCount != PaperOrbitalViews)
			return Fail("mvp six_live MUST NOT log extra orbitals as paper 17+6.");
		if (!paper && job.ViewPolicy == ViewPolicySixLive &&
		    job.CanonicalCount > LiveViewCap)
			return Fail("mvp six_live is cap 6 live views (R17).");

		return new NeuMatExPaperLmrmResult {
			Ok = true,
			Stage = StageLmrm,
			LoggedProfile = job.Profile,
			ViewPolicy = job.ViewPolicy,
			OrbitalCount = job.OrbitalCount,
			CanonicalCount = job.CanonicalCount,
			InferenceRan = false
		};
	}

	public static NeuMatExPaperLmrmResult LockLayout(NeuMatExPaperLmrmJob job) {
		NeuMatExPaperLmrmResult views = LockViews(job);
		if (!views.Ok) return views;
		if (string.IsNullOrWhiteSpace(job.DecoderLayout))
			return Fail("decoder_layout must be named before hashing (R202).");
		if (job.DecoderLayout == NeuMatExThreeNetBackend.DecoderLayoutTable5 ||
		    job.DecoderLayout == NeuMatExDecoderLayout.Table5TrmBasis)
			return Fail("T8 paper extract MUST NOT mix Table 5 albedo 4x64 (R192/R202). Use a4_extract 3x64.");
		if (job.DecoderLayout == NeuMatExDecoderLayout.MvpEvalOnly &&
		    string.Equals(job.Profile, ProfilePaper, StringComparison.Ordinal))
			return Fail("profile=paper extract MUST be a4_extract, not mvp_eval_only (R202).");
		if (string.Equals(job.Profile, ProfilePaper, StringComparison.Ordinal) &&
		    job.DecoderLayout != NeuMatExThreeNetBackend.DecoderLayout)
			return Fail("paper-profile extract requires decoder_layout=a4_extract (R202).");
		try {
			if (string.Equals(job.Profile, ProfilePaper, StringComparison.Ordinal))
				NeuMatExDecoderLayout.RequireLayoutMatchesScope(
					job.DecoderLayout, NeuMatExDecoderGuard.HashScopeA4ThreeNet);
		} catch (ArgumentException e) {
			return Fail(e.Message);
		}
		return views;
	}

	public static NeuMatExPaperLmrmResult Run(NeuMatExPaperLmrmJob job) {
		NeuMatExPaperLmrmResult gate = LockLayout(job);
		if (!gate.Ok) return gate;
		bool onDisk = NeuMatExLmrmExtract.WanWeightsPresent(job.WeightSearchDirectory);
		bool claimed = job.WanWeightsPresent || onDisk;
		gate.ManifestJson = BuildManifest(job, weightsPresent: claimed, ran: false);
		if (!claimed)
			return FailClosed(gate,
				"Wan2.1-1.3B checkpoint files missing (R5/R106/R204). T8 MUST fail closed, not silent success. MUST NOT download Wan.");
		return FailClosed(gate,
			"Wan2.1-1.3B single-step DiT is not wired in this slice (R5/R204). Weights present but inference MUST NOT fake-succeed.");
	}

	public static void RequireLoggedMvp(NeuMatExPaperLmrmResult r) {
		if (r == null) throw new ArgumentNullException(nameof(r));
		if (!string.Equals(r.LoggedProfile, ProfileMvp, StringComparison.Ordinal))
			throw new ArgumentException("mvp + six_live MUST log mvp, not paper (R202).");
	}

	public static void RequirePaperArchRecorded(string manifestJson) {
		if (string.IsNullOrEmpty(manifestJson))
			throw new ArgumentException("paper LMRM MUST record Wan internals (R5/R204).");
		JObject j = JObject.Parse(manifestJson);
		if ((string)j["backbone"] != Backbone)
			throw new ArgumentException("paper backbone MUST be Wan2.1-1.3B (R5).");
		if ((int)j["dit_blocks"] != DitBlocks || (int)j["dit_width"] != DitWidth ||
		    (int)j["dit_heads"] != DitHeads || (int)j["dit_ffn_inner"] != DitFfnInner)
			throw new ArgumentException("paper DiT layout MUST match A.1 30/1536/12/FFN 8960 (R204).");
		if ((string)j["patch"] != "1x2x2" || (string)j["rope"] != Rope || (int)j["timestep"] != Timestep)
			throw new ArgumentException("paper MUST record patch 1x2x2, 3D RoPE, t=0 (R204).");
		if ((int)j["input_h"] != PaperInputH || (int)j["input_w"] != PaperInputW)
			throw new ArgumentException("paper LMRM input MUST be 512x512 (R5/R204).");
	}

	static string BuildManifest(NeuMatExPaperLmrmJob job, bool weightsPresent, bool ran) {
		JObject arch = PaperArchFields();
		arch["profile"] = job.Profile;
		arch["view_policy"] = job.ViewPolicy;
		arch["decoder_layout"] = job.DecoderLayout;
		arch["kind"] = job.Kind;
		arch["wan_weights_present"] = weightsPresent;
		arch["inference_ran"] = ran;
		arch["caption"] = UiCaption;
		arch["not_cosmos"] = true;
		arch["not_table5_albedo"] = true;
		arch["claims_paper"] = string.Equals(job.Profile, ProfilePaper, StringComparison.Ordinal);
		return arch.ToString(Newtonsoft.Json.Formatting.None);
	}

	static NeuMatExPaperLmrmResult FailClosed(NeuMatExPaperLmrmResult gate, string error) {
		gate.Ok = false;
		gate.Error = error;
		gate.Stage = "error";
		gate.InferenceRan = false;
		return gate;
	}

	static NeuMatExPaperLmrmResult Fail(string error) =>
		new NeuMatExPaperLmrmResult { Ok = false, Error = error, Stage = "error" };
}

}
