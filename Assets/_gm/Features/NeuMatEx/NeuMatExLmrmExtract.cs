using System;
using System.IO;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV T5 reduced LMRM scaffold (R47 step 3, R5, R35, R78, R119, R125, R131).
//
// kind=extract, profile=mvp, decoder_layout=mvp_lmrm named before any hash.
// MUST NOT log as paper (R46). MUST NOT mix Cosmos / path_c Generate (R35/R123).
// MUST NOT treat A.4 extract three-net or Table 5 Generate as Wan (R118/R207/R208).
// No Wan 1.3B implementation in this slice (T8). Missing weights → fail closed (R106).

namespace spz.NeuMatEx {

public sealed class NeuMatExLmrmJob {
	public string Kind = NeuMatExLmrmExtract.KindExtract;
	public string Profile = "mvp";
	public string DecoderLayout = NeuMatExDecoderLayout.MvpLmrm;
	public string ViewPolicy = NeuMatExLmrmExtract.ViewPolicySixLive;
	public string Corpus = NeuMatExLmrmExtract.CorpusSixLive;
	public string WeightSearchDirectory;
	public bool ClaimsPaper;
	public bool ClaimR78OnArtist16Gb;
	public bool Artist16GbDevice = true;
	/// <summary>Poison: A.4 / Table 5 nets are D_neu, not Wan LMRM.</summary>
	public NeuMatExThreeNetBackend BoundThreeNet;
}

public sealed class NeuMatExLmrmResult {
	public bool Ok;
	public string Error = string.Empty;
	public string Stage = "error";
	public bool InferComplete;
	public bool PaperComplete;
	public string ManifestJson = string.Empty;
	public string Profile = string.Empty;
	public string DecoderLayout = string.Empty;
	public string HashScope = string.Empty;
	public bool WanWeightsPresent;
	public bool ReducedWeightsPresent;
}

public static class NeuMatExLmrmExtract {
	public const string KindExtract = "extract";
	public const string ViewPolicySixLive = "six_live";
	public const string ViewPolicyPaper176 = "paper_17_6";
	public const string CorpusSixLive = "six_live_views";
	public const string CorpusCosmosVideo2World = "cosmos_1.0_diffusion_7b_video2world";
	public const string CorpusObjaversePhotos = NeuMatExPathCThreeNetTrain.CorpusObjaversePhotos;
	public const string WanCheckpointFileName = "wan2.1-1.3b.safetensors";
	public const string ReducedCheckpointFileName = "mvp_lmrm.safetensors";
	public const string UiCaption = "mvp LMRM extract";
	public const string MvpBackboneTag = "reduced_image_to_triplane_mvp";
	public const string PaperBackbone = "Wan2.1-1.3B";
	public const int PaperTrainSteps = 200000;
	public const int PaperA100Count = 32;
	public const int PaperDitBlocks = 30;
	public const int PaperDitWidth = 1536;
	public const int NmGBufferChannels = 9;
	public const int HeadHiddenLayers = 4;
	public const int HeadWidth = 64;
	public const string HeadActivation = "relu";
	public const string ForbiddenPaperLog = "paper";

	public static bool IsForbiddenPaperLog(string s) {
		if (string.IsNullOrEmpty(s)) return false;
		return s.IndexOf("\"profile\":\"paper\"", StringComparison.OrdinalIgnoreCase) >= 0 ||
		       s.IndexOf("profile=paper", StringComparison.OrdinalIgnoreCase) >= 0;
	}

	public static bool WanWeightsPresent(string searchDirectory) {
		if (string.IsNullOrEmpty(searchDirectory)) return false;
		return File.Exists(Path.Combine(searchDirectory, WanCheckpointFileName));
	}

	public static bool ReducedWeightsPresent(string searchDirectory) {
		if (string.IsNullOrEmpty(searchDirectory)) return false;
		return File.Exists(Path.Combine(searchDirectory, ReducedCheckpointFileName));
	}

	public static NeuMatExLmrmResult LockLayout(NeuMatExLmrmJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		if (string.Equals(job.Kind, NeuMatExGenerate.KindGenerate, StringComparison.Ordinal))
			return Fail("T5 extract MUST NOT use kind=generate (that is T11 Cosmos / R207).");
		if (string.Equals(job.Kind, NeuMatExPathCThreeNetTrain.KindPathCThreeNetTrain, StringComparison.Ordinal))
			return Fail("T5 extract MUST NOT use kind=path_c_three_net_train (that is T10 Table 5).");
		if (string.Equals(job.Kind, NeuMatExExtractThreeNetTrain.KindOwnBasisTrain, StringComparison.Ordinal))
			return Fail("T5 extract MUST NOT use kind=own_basis_train (that is T4c A.4, not Wan).");
		if (!string.Equals(job.Kind, KindExtract, StringComparison.Ordinal))
			return Fail("T5 kind must be extract (R202/R47.3).");
		if (string.Equals(job.Profile, NeuMatExPathCThreeNetTrain.ProfilePathC, StringComparison.Ordinal))
			return Fail("T5 MUST NOT use profile=path_c (Cosmos / Table 5 Generate is R35/R214).");
		if (string.Equals(job.Profile, "paper", StringComparison.Ordinal))
			return Fail("profile=paper is T8 Wan 1.3B 17+6 (R5/R127). T5 is mvp reduced LMRM and MUST NOT log as paper (R46).");
		if (!string.Equals(job.Profile, "mvp", StringComparison.Ordinal))
			return Fail("T5 reduced LMRM uses profile=mvp (R46/R47.3). Unlabeled profile is a fail.");
		if (job.ClaimsPaper)
			return Fail("T5 MUST NOT claim paper labels (R9/R46). Unlabeled paper is a fail.");
		if (string.IsNullOrWhiteSpace(job.DecoderLayout))
			return Fail("decoder_layout must be named before hashing (R202).");
		if (job.DecoderLayout == NeuMatExDecoderLayout.A4Extract ||
		    job.DecoderLayout == NeuMatExThreeNetBackend.DecoderLayout)
			return Fail("T5 LMRM MUST NOT bind decoder_layout=a4_extract as Wan (R5/R208). A.4 is D_neu extract three-net.");
		if (job.DecoderLayout == NeuMatExDecoderLayout.Table5TrmBasis ||
		    job.DecoderLayout == NeuMatExThreeNetBackend.DecoderLayoutTable5)
			return Fail("T5 LMRM MUST NOT bind decoder_layout=table5_trm_basis as Wan (R35/R207). Table 5 is path-C Generate.");
		if (job.DecoderLayout == NeuMatExDecoderLayout.MvpEvalOnly)
			return Fail("T5 MUST NOT use mvp_eval_only (T2 stub). Name mvp_lmrm (R47.3/R202).");
		if (job.DecoderLayout != NeuMatExDecoderLayout.MvpLmrm)
			return Fail("T5 requires decoder_layout=mvp_lmrm (R47.3/R202).");
		if (job.BoundThreeNet != null)
			return Fail("T5 MUST NOT bind A.4 or Table 5 three-net as Wan weights (R5/R118).");
		if (job.Corpus == CorpusCosmosVideo2World)
			return Fail("MUST NOT mix Cosmos clips into LMRM extract (R35/R123).");
		if (job.Corpus == CorpusObjaversePhotos)
			return Fail("Objaverse photos are paper PBR-pretrain corpus (R27), not unlabeled T5 mvp.");
		if (job.Corpus != CorpusSixLive)
			return Fail("T5 mvp extract corpus is six_live_views (R17/R202), not Cosmos.");
		if (job.ViewPolicy == ViewPolicyPaper176)
			return Fail("paper 17+6 is T8 (R5/R17). T5 mvp uses view_policy=six_live.");
		if (job.ViewPolicy != ViewPolicySixLive)
			return Fail("T5 mvp requires view_policy=six_live (R17/R202).");
		if (job.ClaimR78OnArtist16Gb && job.Artist16GbDevice)
			return Fail("MUST NOT run paper LMRM 200K / 32xA100 (R78) on the artist 16 GB GPU as a success test (R8).");

		NeuMatExDecoderLayout.RequireLayoutMatchesScope(
			job.DecoderLayout, NeuMatExDecoderGuard.HashScopeMvpLmrm);

		return new NeuMatExLmrmResult {
			Ok = true,
			Stage = "bind",
			InferComplete = false,
			PaperComplete = false,
			Profile = job.Profile,
			DecoderLayout = job.DecoderLayout,
			HashScope = NeuMatExDecoderGuard.HashScopeMvpLmrm,
			WanWeightsPresent = WanWeightsPresent(job.WeightSearchDirectory),
			ReducedWeightsPresent = ReducedWeightsPresent(job.WeightSearchDirectory),
			ManifestJson = Manifest(job, false, false)
		};
	}

	public static NeuMatExLmrmResult Run(NeuMatExLmrmJob job) {
		NeuMatExLmrmResult gate = LockLayout(job);
		if (!gate.Ok) return gate;

		bool wan = WanWeightsPresent(job.WeightSearchDirectory);
		bool reduced = ReducedWeightsPresent(job.WeightSearchDirectory);
		gate.WanWeightsPresent = wan;
		gate.ReducedWeightsPresent = reduced;

		if (wan)
			return Fail("Wan 1.3B weights are T8 paper-profile (R5/R127). T5 mvp MUST NOT load them as reduced LMRM.");
		if (!reduced)
			return Fail("LMRM checkpoint files missing (R5/R106). T5 MUST fail closed, not silent success. No Wan weights in-repo.");
		return Fail("reduced LMRM DiT is not wired in this slice (R47.3). MUST NOT implement Wan 1.3B here (T8).");
	}

	public static void RequireInferComplete(NeuMatExLmrmResult r) {
		if (r == null) throw new ArgumentNullException(nameof(r));
		if (!r.InferComplete || !r.Ok)
			throw new ArgumentException("T5 reduced LMRM inference is not complete (R47.3/R125).");
	}

	public static void RequirePaperWan13B(NeuMatExLmrmResult r) {
		if (r == null) throw new ArgumentNullException(nameof(r));
		if (!r.PaperComplete)
			throw new ArgumentException("paper Wan 1.3B 17+6 is T8 (R5/R127), not T5 mvp.");
	}

	public static NeuMatExLmrmResult RefuseBindA4AsWan(NeuMatExThreeNetBackend net) {
		string extra = net == null ? "missing net" : net.HashScope;
		return Fail("T5 LMRM MUST NOT bind A.4 extract three-net as Wan (R5/R118/R208). got=" + extra);
	}

	public static NeuMatExLmrmResult RefuseBindTable5AsWan(NeuMatExThreeNetBackend net) {
		string extra = net == null ? "missing net" : net.HashScope;
		return Fail("T5 LMRM MUST NOT bind Table 5 Generate as Wan (R35/R207/R212). got=" + extra);
	}

	public static NeuMatExGenerateResult RefuseGenerateAsExtract(NeuMatExGenerateJob job) {
		return NeuMatExGenerate.RefuseMvpOrPaper(job ?? new NeuMatExGenerateJob { Profile = "mvp" });
	}

	static string Manifest(NeuMatExLmrmJob job, bool wan, bool reduced) {
		return new JObject {
			["kind"] = KindExtract,
			["profile"] = "mvp",
			["decoder_layout"] = NeuMatExDecoderLayout.MvpLmrm,
			["hash_scope"] = NeuMatExDecoderGuard.HashScopeMvpLmrm,
			["view_policy"] = job.ViewPolicy,
			["corpus"] = job.Corpus,
			["caption"] = UiCaption,
			["backbone"] = MvpBackboneTag,
			["paper_backbone"] = PaperBackbone,
			["claims_paper"] = false,
			["yu_weights_present"] = false,
			["wan_weights_present"] = wan,
			["reduced_weights_present"] = reduced,
			["cosmos_mixed"] = false,
			["single_step"] = true,
			["text_conditioning"] = "null",
			["nm_gbuffer_channels"] = NmGBufferChannels,
			["head"] = HeadHiddenLayers + "x" + HeadWidth + "_" + HeadActivation,
			["r78_200k_32xa100"] = "paper recipe not this slice (R78); adaptation unlabeled-as-paper forbidden",
			["paper_dit_blocks"] = PaperDitBlocks,
			["paper_dit_width"] = PaperDitWidth,
			["infer_complete"] = false
		}.ToString(Newtonsoft.Json.Formatting.None);
	}

	static NeuMatExLmrmResult Fail(string error) =>
		new NeuMatExLmrmResult { Ok = false, Error = error, Stage = "error", PaperComplete = false };
}

}
