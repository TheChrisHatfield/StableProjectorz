using System;

// NeuMatEx_REV T11 Generate (R207, R34, R36, R213, R214).
//
// Binds T10 Table 5 three-net only. Named Cosmos job fields; checkpoints UNRESOLVED.
// Run() fail-closed without named checkpoints (R106). CosmosDitWired=false: no real DiT.
// SplatFromViews is the R34/R36 UV bake for when generated views exist (EditMode uses synthetic views;
// that is not Cosmos inference and MUST NOT be captioned NeuMatEx generate).
// Eq. (4) frame-concat MUST NOT become the UV layout (R33): output is two_rgb_v0 six floats.

namespace spz.NeuMatEx {

public sealed class NeuMatExGeneratedView {
	public int Width;
	public int Height;
	public double[] Coverage;
	public double[] Latents;
}

/// <summary>T10 lock: Table 5 three-net identity Generate must decode (R213).</summary>
public sealed class NeuMatExT10Binding {
	public NeuMatExThreeNetBackend Decoder { get; }
	public string DecoderId => Decoder.DecoderId;
	public string HashScope => Decoder.HashScope;
	public string LayoutName => Decoder.LayoutName;

	NeuMatExT10Binding(NeuMatExThreeNetBackend decoder) { Decoder = decoder; }

	public static NeuMatExGenerateResult TryCreate(NeuMatExThreeNetBackend decoder, out NeuMatExT10Binding binding) {
		binding = null;
		if (decoder == null)
			return FailBind("T11 MUST bind a T10 Table 5 decoder_id (R213). Missing T10.");
		if (decoder.HashScope == NeuMatExDecoderGuard.HashScopeEvalOnly)
			return FailBind("MUST NOT generate into eval_only (R213).");
		if (decoder.HashScope == NeuMatExDecoderGuard.HashScopeA4ThreeNet ||
		    decoder.Layout == NeuMatExThreeNetLayout.A4Extract)
			return FailBind("MUST NOT bind Generate to a4_three_net / R208 extract nets (R213).");
		if (decoder.HashScope != NeuMatExDecoderGuard.HashScopeTable5ThreeNet)
			return FailBind("T11 requires hash_scope=table5_three_net (R212/R213).");
		if (decoder.LayoutName != NeuMatExThreeNetBackend.DecoderLayoutTable5)
			return FailBind("T11 requires decoder_layout=table5_trm_basis (R202).");
		NeuMatExDecoderGuard.RequireSha256ContentId(decoder.DecoderId);
		binding = new NeuMatExT10Binding(decoder);
		return new NeuMatExGenerateResult { Ok = true, Stage = "generate", Binding = binding };
	}

	static NeuMatExGenerateResult FailBind(string error) =>
		new NeuMatExGenerateResult { Ok = false, Error = error, Stage = "error" };
}

public sealed class NeuMatExConditionTensors {
	public int ViewCount;
	public int Resolution;
	public double[] Normals;
	public double[] WorldPos;
	public double[] BaseColor;
}

public sealed class NeuMatExGenerateJob {
	public string Kind = "generate";
	public string Profile = "path_c";
	public NeuMatExThreeNetBackend T10;
	/// <summary>Named Cosmos model (R207). MUST be Cosmos-1.0-Diffusion-7B, never Wan/LMRM.</summary>
	public string CosmosModelId = NeuMatExGenerate.CosmosModelId;
	/// <summary>Named Cosmos job (R207). MUST be Video2World.</summary>
	public string CosmosJobKind = NeuMatExGenerate.CosmosJobKindVideo2World;
	/// <summary>Named checkpoint id when files exist. Empty means UNRESOLVED (R106).</summary>
	public string CosmosCheckpointId = "";
	public bool CosmosWeightsPresent;
	public string Caption = NeuMatExGenerate.UiCaption;
	public bool Artist16GbDevice = true;
	public bool ClaimPaperGenerateSuccessOnArtist16Gb;
	/// <summary>T9/T10 shared flag. Same gate as ClaimPaperGenerateSuccessOnArtist16Gb (R8).</summary>
	public bool ClaimPaperSuccessOnArtist16Gb;
	public string Device = NeuMatExDeviceGate.Artist16GbLabel;
	public int CosmosPaperTrainSteps = NeuMatExGenerate.CosmosPaperTrainSteps;
	public int CosmosPaperGpuCount = NeuMatExGenerate.CosmosPaperGpuCount;
	public double CosmosPaperAdamW = NeuMatExGenerate.CosmosPaperAdamW;
	public int ConditionViewCount = 16;
	public int ConditionResolution = 512;
	public bool AllowFullConditionRes;
	public NeuMatExConditionTensors Conditions;
	public NeuMatExGeneratedView[] Views;
	public NeuMatExVec3 BaseColor = new NeuMatExVec3(0.20, 0.18, 0.16);
	public NeuMatExVec3 Normal = new NeuMatExVec3(0.0, 0.0, 1.0);
	public int EnhancementType = 2;
	public NeuMatExAnalyticalParams Analytical;
	public int AtlasWidth = 32;
	public int AtlasHeight = 32;
}

public sealed class NeuMatExGenerateResult {
	public bool Ok;
	public string Error = string.Empty;
	public string Stage = "error";
	public NeuMatExMaterialPackage Package;
	public NeuMatExT10Binding Binding;
	public int ConditionViewsScheduled;
	public int ConditionResScheduled;
	public int ConditionResExecuted;
	public bool UsedEditModeCap;
}

public static class NeuMatExGenerate {
	public const string KindGenerate = "generate";
	public const string ProfilePathC = "path_c";
	public const string UiCaption = "TRM generate";
	public const string PathCProvenancePrefix = "path-c:";
	public const string CosmosModelId = "Cosmos-1.0-Diffusion-7B";
	public const string CosmosJobKindVideo2World = "Video2World";
	public const int CosmosPaperTrainSteps = 20000;
	public const int CosmosPaperGpuCount = 64;
	public const double CosmosPaperAdamW = 5e-5;
	/// <summary>DiT inference is UNRESOLVED. Run() MUST stay fail-closed (R106/R207).</summary>
	public const bool CosmosDitWired = false;
	public const int PaperConditionViews = 16;
	public const int PaperConditionRes = 512;
	public const int EditModeConditionRes = 16;
	public const int SilhouetteErodePx = 4;
	public const string ForbiddenCaption = "NeuMatEx generate";

	public static bool IsForbiddenCaption(string s) =>
		!string.IsNullOrEmpty(s) &&
		s.IndexOf(ForbiddenCaption, StringComparison.OrdinalIgnoreCase) >= 0;

	public static NeuMatExGenerateResult RefuseMvpOrPaper(NeuMatExGenerateJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		return Fail("kind=generate requires profile=path_c (R202/R207). mvp/paper MUST fail.");
	}

	public static NeuMatExGenerateResult RequireCaption(NeuMatExGenerateJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		if (IsForbiddenCaption(job.Caption))
			return Fail("UI MUST NOT caption a Cosmos job NeuMatEx generate (R35/R207). Use TRM generate.");
		return new NeuMatExGenerateResult { Ok = true, Stage = "generate" };
	}

	public static NeuMatExGenerateResult RequireNamedCosmosJob(NeuMatExGenerateJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		string model = job.CosmosModelId ?? "";
		string kind = job.CosmosJobKind ?? "";
		if (model.IndexOf("Wan", StringComparison.OrdinalIgnoreCase) >= 0 ||
		    model.IndexOf("LMRM", StringComparison.OrdinalIgnoreCase) >= 0 ||
		    kind.IndexOf("Wan", StringComparison.OrdinalIgnoreCase) >= 0 ||
		    kind.IndexOf("LMRM", StringComparison.OrdinalIgnoreCase) >= 0)
			return Fail("MUST NOT treat Cosmos weights as LMRM or Wan (R207). Named model must be " + CosmosModelId + ".");
		if (!string.Equals(model, CosmosModelId, StringComparison.Ordinal))
			return Fail("T11 Cosmos job MUST name CosmosModelId=" + CosmosModelId + " (R207).");
		if (!string.Equals(kind, CosmosJobKindVideo2World, StringComparison.Ordinal))
			return Fail("T11 Cosmos job MUST name CosmosJobKind=" + CosmosJobKindVideo2World + " (R207).");
		if (job.CosmosPaperTrainSteps != CosmosPaperTrainSteps ||
		    job.CosmosPaperGpuCount != CosmosPaperGpuCount ||
		    Math.Abs(job.CosmosPaperAdamW - CosmosPaperAdamW) > 1e-12)
			return Fail("T11 MUST name paper Cosmos recipe 20K / 64xA100 / AdamW 5e-5 (R207); that recipe is not a 16 GB SC (R8).");
		return new NeuMatExGenerateResult { Ok = true, Stage = "generate" };
	}

	public static NeuMatExGenerateResult RefusePaperGenerateOnArtist16Gb(NeuMatExGenerateJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		bool claim = job.ClaimPaperGenerateSuccessOnArtist16Gb || job.ClaimPaperSuccessOnArtist16Gb;
		if (NeuMatExDeviceGate.TryRefusePaperClaimOnArtist16Gb(
			    job.Artist16GbDevice,
			    claim,
			    job.Device,
			    NeuMatExDeviceGate.RecipeCosmos64xA100,
			    out string err))
			return Fail(err);
		return new NeuMatExGenerateResult { Ok = true, Stage = "generate" };
	}

	public static bool HasNamedCosmosCheckpoints(NeuMatExGenerateJob job) =>
		job != null &&
		job.CosmosWeightsPresent &&
		!string.IsNullOrWhiteSpace(job.CosmosCheckpointId);

	public static NeuMatExGenerateResult GatePathCGenerate(NeuMatExGenerateJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		NeuMatExGenerateResult bind = BindT10(job);
		if (!bind.Ok) return bind;
		if (!string.Equals(job.Kind, KindGenerate, StringComparison.Ordinal))
			return Fail("T11 kind must be generate (R202).");
		if (!string.Equals(job.Profile, ProfilePathC, StringComparison.Ordinal))
			return RefuseMvpOrPaper(job);
		NeuMatExGenerateResult cap = RequireCaption(job);
		if (!cap.Ok) return cap;
		NeuMatExGenerateResult named = RequireNamedCosmosJob(job);
		if (!named.Ok) return named;
		NeuMatExGenerateResult r8 = RefusePaperGenerateOnArtist16Gb(job);
		if (!r8.Ok) return r8;
		bind.Stage = "generate";
		return bind;
	}

	public static NeuMatExGenerateResult Run(NeuMatExGenerateJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		NeuMatExGenerateResult gate = GatePathCGenerate(job);
		if (!gate.Ok) return gate;
		NeuMatExGenerateResult cond = RequireConditionSchedule(job);
		if (!cond.Ok) return cond;
		if (!HasNamedCosmosCheckpoints(job))
			return Fail("Cosmos checkpoint files missing (R207/R214/R106). T11 MUST fail closed, not silent success.");
		return Fail("Cosmos-1.0-Diffusion-7B inference is not wired in this slice (R207). Named checkpoints do not imply DiT success. CosmosDitWired=" + CosmosDitWired + ".");
	}

	/// <summary>
	/// T11 after T10 train: Table 5 decoder only. EditMode caps 16x512 to 16px and splats synthetic views.
	/// Not Cosmos DiT. Not A.4 extract (R213).
	/// </summary>
	public static NeuMatExGenerateResult RunFromTrainedT10(
		NeuMatExPathCThreeNetResult t10, NeuMatExGenerateJob job) {
		if (t10 == null) throw new ArgumentNullException(nameof(t10));
		if (job == null) throw new ArgumentNullException(nameof(job));
		if (!t10.Ok || !t10.TrainComplete || t10.Decoder == null)
			return Fail("T11 MUST follow a completed T10 train (R213).");
		job.T10 = t10.Decoder;
		NeuMatExGenerateResult bind = GatePathCGenerate(job);
		if (!bind.Ok) return bind;
		NeuMatExGenerateResult cond = RequireConditionTensors(job);
		if (!cond.Ok) return cond;
		int execRes = ExecutedConditionRes(job);
		if (job.Views == null || job.Views.Length == 0)
			job.Views = MakeSyntheticViews(job.AtlasWidth, job.AtlasHeight, PaperConditionViews,
				NeuMatExRelightHarness.CreateSyntheticRequest().SpecularLatent);
		NeuMatExGenerateResult splat = SplatFromViews(job);
		if (!splat.Ok) return splat;
		splat.Binding = bind.Binding;
		splat.ConditionViewsScheduled = PaperConditionViews;
		splat.ConditionResScheduled = PaperConditionRes;
		splat.ConditionResExecuted = execRes;
		splat.UsedEditModeCap = !job.AllowFullConditionRes && job.ConditionResolution >= PaperConditionRes;
		if (splat.Package != null)
			splat.Package.Provenance += "; conditions 16x" + PaperConditionRes +
				" scheduled executed=" + execRes + " (EditMode cap, not Cosmos 16x512)";
		return splat;
	}

	public static NeuMatExConditionTensors MakeEditModeConditionTensors() =>
		MakeConditionTensors(PaperConditionViews, EditModeConditionRes);

	public static NeuMatExConditionTensors MakeConditionTensors(int views, int res) {
		if (views != PaperConditionViews)
			throw new ArgumentException("condition views MUST be 16 (R207).");
		if (res <= 0) throw new ArgumentException("condition resolution must be positive.");
		int n = views * res * res * 3;
		return new NeuMatExConditionTensors {
			ViewCount = views,
			Resolution = res,
			Normals = new double[n],
			WorldPos = new double[n],
			BaseColor = new double[n]
		};
	}

	public static NeuMatExGenerateResult RequireConditionSchedule(NeuMatExGenerateJob job) {
		if (job.ConditionViewCount == 6)
			return Fail("MUST NOT substitute live 6-view SPZ captures as paper-profile Generate (R207).");
		if (job.ConditionViewCount != PaperConditionViews)
			return Fail("paper-profile Generate requires 16 condition views (R207).");
		return new NeuMatExGenerateResult { Ok = true, Stage = "generate" };
	}

	public static NeuMatExGenerateResult RequireConditionTensors(NeuMatExGenerateJob job) {
		NeuMatExGenerateResult sched = RequireConditionSchedule(job);
		if (!sched.Ok) return sched;
		if (job.Conditions == null)
			return Fail("T11 requires 16x512 normals / world pos / base color condition tensors (R207).");
		if (job.Conditions.ViewCount != PaperConditionViews)
			return Fail("condition tensors MUST have 16 views (R207).");
		if (job.Conditions.Normals == null || job.Conditions.WorldPos == null || job.Conditions.BaseColor == null)
			return Fail("condition tensors MUST include normals, world pos, and base color (R207).");
		int need = job.Conditions.ViewCount * job.Conditions.Resolution * job.Conditions.Resolution * 3;
		if (job.Conditions.Normals.Length != need || job.Conditions.WorldPos.Length != need ||
		    job.Conditions.BaseColor.Length != need)
			return Fail("condition tensor length MUST be views*res*res*3 (R207).");
		if (job.AllowFullConditionRes && job.Conditions.Resolution != PaperConditionRes)
			return Fail("full-res Generate requires 512 condition resolution (R207).");
		if (!job.AllowFullConditionRes && job.Conditions.Resolution > EditModeConditionRes &&
		    job.Conditions.Resolution != PaperConditionRes)
			return Fail("EditMode condition res MUST be the cap (" + EditModeConditionRes + ") or scheduled 512.");
		if (!job.AllowFullConditionRes && job.Conditions.Resolution == PaperConditionRes)
			return Fail("EditMode MUST NOT execute 16x512 (cap " + EditModeConditionRes + "px). Set AllowFullConditionRes for paper res.");
		return new NeuMatExGenerateResult { Ok = true, Stage = "generate" };
	}

	static int ExecutedConditionRes(NeuMatExGenerateJob job) {
		if (job.Conditions != null) return job.Conditions.Resolution;
		return job.AllowFullConditionRes ? PaperConditionRes : EditModeConditionRes;
	}

	public static NeuMatExGenerateResult BindT10(NeuMatExGenerateJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		NeuMatExGenerateResult r = NeuMatExT10Binding.TryCreate(job.T10, out NeuMatExT10Binding binding);
		if (r.Ok) r.Binding = binding;
		return r;
	}

	public static NeuMatExGenerateResult BindEvalOnly(NeuMatExEvalDecoder eval) {
		if (eval == null) throw new ArgumentNullException(nameof(eval));
		return Fail("MUST NOT bind Generate to eval_only (R213).");
	}

	/// <summary>
	/// R34 splat + R36 4px silhouette erosion. Synthetic views are an EditMode stand-in, not Cosmos.
	/// Latent holes are not interpolated (R34). Silhouette ring is diffuse-only (ell = 0).
	/// </summary>
	public static NeuMatExGenerateResult SplatFromViews(NeuMatExGenerateJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		NeuMatExGenerateResult gate = GatePathCGenerate(job);
		if (!gate.Ok) return gate;
		if (job.Views == null || job.Views.Length == 0)
			return Fail("R34 splat needs generated views (T11).");
		if (job.Analytical == null)
			return Fail("analytical params required for furnace on passthrough rho_d (R56).");

		int w = job.AtlasWidth;
		int h = job.AtlasHeight;
		if (w <= 0 || h <= 0) return Fail("UV atlas size must be positive.");
		var sum = new double[w * h * 6];
		var weight = new double[w * h];
		for (int v = 0; v < job.Views.Length; v++) {
			NeuMatExGeneratedView view = job.Views[v];
			if (view == null || view.Width != w || view.Height != h)
				return Fail("this slice requires view size = atlas (adaptation of 16x512 paper views, R207).");
			int n = w * h;
			if (view.Coverage == null || view.Coverage.Length != n)
				return Fail("view coverage length mismatch.");
			if (view.Latents == null || view.Latents.Length != n * 6)
				return Fail("view latents must be two RGB maps per texel (R33), not eq.4 frame-concat.");
			for (int i = 0; i < n; i++) {
				double c = view.Coverage[i];
				if (c <= 0.0) continue;
				weight[i] += c;
				int o = i * 6;
				for (int k = 0; k < 6; k++) sum[o + k] += c * view.Latents[o + k];
			}
		}

		var coverage = new double[w * h];
		var latent = new double[w * h * 6];
		for (int i = 0; i < w * h; i++) {
			if (weight[i] > 0.0) {
				coverage[i] = 1.0;
				int o = i * 6;
				for (int k = 0; k < 6; k++) latent[o + k] = sum[o + k] / weight[i];
			}
		}

		ErodeSilhouetteDiffuseOnly(coverage, latent, w, h, SilhouetteErodePx);

		double[] packed = AverageAtlasToSix(latent, coverage, w, h);

		var req = new NeuMatExCompileRequest {
			BaseColor = job.BaseColor,
			Normal = job.Normal,
			SpecularLatent = packed,
			EnhancementType = job.EnhancementType,
			Analytical = job.Analytical.Clone()
		};
		req.Analytical.BaseColor = job.BaseColor;
		NeuMatExCompileResult furnace = NeuMatExCompiler.Compile(req, job.T10.Eval);
		if (!furnace.Ok)
			return Fail("path C furnace on passthrough rho_d failed (R56): " + furnace.Error);

		var package = new NeuMatExMaterialPackage {
			DecoderId = job.T10.DecoderId,
			LatentSpaceId = job.T10.DecoderId,
			BaseColor = job.BaseColor,
			Normal = job.Normal,
			SpecularLatent = packed,
			EnhancementType = job.EnhancementType,
			Analytical = req.Analytical,
			Provenance = PathCProvenancePrefix +
				" T11 splat+erode; T10 table5 bound; cosmos=not-this-call; " +
				"erode=" + SilhouetteErodePx + "px diffuse-only; two_rgb_v0 not eq.4; " +
				"views=" + job.Views.Length + " atlas=" + w + "x" + h +
				" (adaptation vs 16x512); not LMRM; caption=" + UiCaption,
			HashScope = job.T10.HashScope,
			DecoderLayout = job.T10.LayoutName,
			JobProfile = ProfilePathC,
			EvalSeed = null,
			WeightsSidecarSchema = NeuMatExThreeNetSidecar.SchemaId
		};
		return new NeuMatExGenerateResult {
			Ok = true,
			Stage = "splat",
			Package = package
		};
	}

	public static void RequirePathC(NeuMatExMaterialPackage pkg) {
		if (pkg == null) throw new ArgumentNullException(nameof(pkg));
		string p = pkg.Provenance ?? "";
		if (!p.StartsWith(PathCProvenancePrefix, StringComparison.Ordinal))
			throw new ArgumentException("path C package must use path-c: provenance (R207).");
		if (pkg.HashScope != NeuMatExDecoderGuard.HashScopeTable5ThreeNet)
			throw new ArgumentException("path C MUST bind table5_three_net (R213).");
		if (!string.Equals(pkg.JobProfile, ProfilePathC, StringComparison.Ordinal))
			throw new ArgumentException("path C package profile must be path_c (R207).");
		if (pkg.DecoderLayout != NeuMatExThreeNetBackend.DecoderLayoutTable5)
			throw new ArgumentException("path C decoder_layout must be table5_trm_basis.");
	}

	public static NeuMatExGeneratedView[] MakeSyntheticViews(int w, int h, int count, double[] latent6) {
		if (latent6 == null || latent6.Length != 6)
			throw new ArgumentException("synthetic view latent must be 6 channels (R33).");
		var views = new NeuMatExGeneratedView[count];
		for (int v = 0; v < count; v++) {
			var cov = new double[w * h];
			var lat = new double[w * h * 6];
			for (int y = 2; y < h - 2; y++)
			for (int x = 2; x < w - 2; x++) {
				int i = y * w + x;
				cov[i] = 1.0;
				int o = i * 6;
				for (int k = 0; k < 6; k++) lat[o + k] = latent6[k];
			}
			views[v] = new NeuMatExGeneratedView {
				Width = w, Height = h, Coverage = cov, Latents = lat
			};
		}
		return views;
	}

	static void ErodeSilhouetteDiffuseOnly(double[] coverage, double[] latent, int w, int h, int px) {
		var eroded = (double[])coverage.Clone();
		for (int pass = 0; pass < px; pass++) {
			var next = (double[])eroded.Clone();
			for (int y = 0; y < h; y++)
			for (int x = 0; x < w; x++) {
				if (eroded[y * w + x] <= 0.0) continue;
				bool edge = x == 0 || y == 0 || x == w - 1 || y == h - 1
					|| eroded[y * w + x - 1] <= 0.0 || eroded[y * w + x + 1] <= 0.0
					|| eroded[(y - 1) * w + x] <= 0.0 || eroded[(y + 1) * w + x] <= 0.0;
				if (edge) next[y * w + x] = 0.0;
			}
			eroded = next;
		}
		for (int i = 0; i < coverage.Length; i++) {
			if (coverage[i] > 0.0 && eroded[i] <= 0.0) {
				int o = i * 6;
				for (int k = 0; k < 6; k++) latent[o + k] = 0.0;
			}
		}
	}

	static double[] AverageAtlasToSix(double[] latent, double[] coverage, int w, int h) {
		var acc = new double[6];
		double n = 0.0;
		for (int i = 0; i < coverage.Length; i++) {
			if (coverage[i] <= 0.0) continue;
			int o = i * 6;
			for (int k = 0; k < 6; k++) acc[k] += latent[o + k];
			n += 1.0;
		}
		if (n > 0.0)
			for (int k = 0; k < 6; k++) acc[k] /= n;
		return acc;
	}

	static NeuMatExGenerateResult Fail(string error) =>
		new NeuMatExGenerateResult { Ok = false, Error = error, Stage = "error" };
}

}
