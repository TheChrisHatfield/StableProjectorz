using System;
using System.Diagnostics;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV T10 path-C three-net train (R212, R172, R213, R214).
//
// Gates + Table 5 width lock. Run() trains RelL2 / KL / L1 on CreateTable5 init (R172 losses).
// R172 schedule is 500k / 100k / 500k; EditMode walks that schedule with stride unless AllowFullR172Iters.
// AllowFullR172Iters without a labeled non-16GB device MUST fail (R8). Missing Yu MUST NOT skip the job
// and MUST NOT claim a paper decoder (R117). Do NOT load Yu checkpoints. LockLayout stays untrained.
// Not A.4 extract (R208), not Path A bake (R209), not Cosmos DiT (R207).

namespace spz.NeuMatEx {

public sealed class NeuMatExPathCThreeNetJob {
	public string Kind = NeuMatExPathCThreeNetTrain.KindPathCThreeNetTrain;
	public string Profile = NeuMatExPathCThreeNetTrain.ProfilePathC;
	public string DecoderLayout = NeuMatExThreeNetBackend.DecoderLayoutTable5;
	public string Corpus = NeuMatExPathCThreeNetTrain.CorpusTable4Coupled;
	public double InfillFraction = NeuMatExPathCThreeNetTrain.HygieneInfill;
	public double LatentJitter = NeuMatExPathCThreeNetTrain.HygieneJitter;
	public int Seed = 21;
	public NeuMatExVec3 Wi = new NeuMatExVec3(0.0, 0.0, 1.0);
	public NeuMatExVec3 Wo = new NeuMatExVec3(0.0, 0.0, 1.0);
	public bool Artist16GbDevice = true;
	public bool ClaimPaperSuccessOnArtist16Gb;
	/// <summary>Set true only on a named non-16GB GPU (e.g. RTX 5090). Required for AllowFullR172Iters.</summary>
	public bool LabeledNon16GbDevice;
	/// <summary>MUST stay false. CreateTable5 is not Yu/paper Table 5 (R117).</summary>
	public bool ClaimPaperDecoder;
	public bool PersistEvalOnly;
	public string Device = "artist_16gb";
	/// <summary>Directory to probe for yu_eval.safetensors. Missing MUST NOT skip the job (R117).</summary>
	public string YuSearchDirectory;
	public int EvalSteps = NeuMatExPathCThreeNetTrain.MvpEvalSteps;
	public int SamplerSteps = NeuMatExPathCThreeNetTrain.MvpSamplerSteps;
	public int AlbedoSteps = NeuMatExPathCThreeNetTrain.MvpAlbedoSteps;
	/// <summary>When true, Run walks every R172 iter (500k/100k/500k). EditMode tests leave this false.</summary>
	public bool AllowFullR172Iters;
}

public sealed class NeuMatExPathCThreeNetResult {
	public bool Ok;
	public string Error = string.Empty;
	public string Stage = "error";
	public bool TrainComplete;
	public NeuMatExThreeNetBackend Decoder;
	public string Dataset = string.Empty;
	public int Seed;
	public string Device = string.Empty;
	public bool PaperTrainComplete;
	public int EvalStepsRun;
	public int SamplerStepsRun;
	public int AlbedoStepsRun;
	public int HygieneInfillHits;
	public int HygieneJitterHits;
	public int RusinkiewiczHits;
	public int InverseSamplingHits;
	public string Provenance = string.Empty;
	public int EvalStepsScheduled;
	public int SamplerStepsScheduled;
	public int AlbedoStepsScheduled;
	public int EvalStride;
	public int SamplerStride;
	public int AlbedoStride;
	public bool UsedR172Schedule;
	public long WallMs;
	public bool YuWeightsPresent;
	public bool ClaimsPaperDecoder;
	public string ManifestJson = string.Empty;
}

public static class NeuMatExPathCThreeNetTrain {
	public const string KindPathCThreeNetTrain = "path_c_three_net_train";
	public const string ProfilePathC = "path_c";
	public const string StageName = "path_c_three_net_train";
	public const string CorpusTable4Coupled = "table4_coupled_22param_types0to5";
	public const string CorpusObjaversePhotos = "objaverse_photos";
	public const double HygieneInfill = 0.20;
	public const double HygieneJitter = 0.005;
	public const int EvalStepsRelL2 = 500000;
	public const int SamplerStepsKl = 100000;
	public const int AlbedoStepsL1 = 500000;
	public const int PerMaterialLatentStepsL1 = 100000;
	public const double AdamLr = 0.001;
	public const double AdamB1 = 0.9;
	public const double AdamB2 = 0.999;
	public const double RusinkiewiczFraction = 0.90;
	public const double InverseSamplingFraction = 0.10;
	public const string ForbiddenExtractCaption = "NeuMatEx extract train";
	public const string ForbiddenWanCaption = "Wan train";
	public const string UiCaption = "path_c Table 5 three-net";
	public const int MvpEvalSteps = 8;
	public const int MvpSamplerSteps = 8;
	public const int MvpAlbedoSteps = 8;
	public const int ProbesPerStep = 4;
	public const double FiniteDiffEps = 1e-3;

	public static bool IsForbiddenCaption(string s) {
		if (string.IsNullOrEmpty(s)) return false;
		return s.IndexOf(ForbiddenExtractCaption, StringComparison.OrdinalIgnoreCase) >= 0 ||
		       s.IndexOf(ForbiddenWanCaption, StringComparison.OrdinalIgnoreCase) >= 0;
	}

	public static void ApplyR172Schedule(NeuMatExPathCThreeNetJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		job.EvalSteps = EvalStepsRelL2;
		job.SamplerSteps = SamplerStepsKl;
		job.AlbedoSteps = AlbedoStepsL1;
	}

	public static bool IsR172Schedule(NeuMatExPathCThreeNetJob job) =>
		job != null &&
		job.EvalSteps == EvalStepsRelL2 &&
		job.SamplerSteps == SamplerStepsKl &&
		job.AlbedoSteps == AlbedoStepsL1;

	public static int IterStride(int scheduled, bool allowFull) {
		if (scheduled <= 0) return 1;
		if (allowFull) return 1;
		if (scheduled <= MvpEvalSteps) return 1;
		return Math.Max(1, scheduled / MvpEvalSteps);
	}

	public static bool IsArtist16GbLabel(NeuMatExPathCThreeNetJob job) {
		if (job == null) return false;
		return NeuMatExDeviceGate.IsArtist16Gb(job.Artist16GbDevice, job.Device);
	}

	public static NeuMatExPathCThreeNetResult Run(NeuMatExPathCThreeNetJob job) {
		NeuMatExPathCThreeNetResult gate = LockLayout(job);
		if (!gate.Ok) return gate;
		if (job.EvalSteps <= 0 || job.SamplerSteps <= 0 || job.AlbedoSteps <= 0)
			return Fail("T10 train steps must be positive.");

		bool yu = NeuMatExSyntheticDatasetFactory.YuWeightsPresent(job.YuSearchDirectory);
		if (job.ClaimPaperDecoder)
			return Fail("T10 MUST NOT claim paper decoder (R117). Missing or present Yu is not loaded; CreateTable5 init is not Yu/paper Table 5.");

		bool r172 = IsR172Schedule(job);
		int evalStride = IterStride(job.EvalSteps, job.AllowFullR172Iters);
		int sampStride = IterStride(job.SamplerSteps, job.AllowFullR172Iters);
		int albStride = IterStride(job.AlbedoSteps, job.AllowFullR172Iters);

		string idBefore = gate.Decoder.DecoderId;
		var sw = Stopwatch.StartNew();
		var counts = new LoopCounts();
		int evalRun = TrainEvalRelL2(gate.Decoder, job, counts, evalStride);
		int sampRun = TrainSamplerKl(gate.Decoder, job, counts, sampStride);
		int albRun = TrainAlbedoL1(gate.Decoder, job, counts, albStride);
		gate.Decoder.Rehash();
		sw.Stop();
		if (gate.Decoder.DecoderId == idBefore)
			return Fail("T10 train MUST update decoder weights (R212). CreateTable5 init is not trained.");

		gate.Ok = true;
		gate.Stage = StageName;
		gate.TrainComplete = true;
		gate.PaperTrainComplete = false;
		gate.UsedR172Schedule = r172;
		gate.EvalStepsScheduled = job.EvalSteps;
		gate.SamplerStepsScheduled = job.SamplerSteps;
		gate.AlbedoStepsScheduled = job.AlbedoSteps;
		gate.EvalStride = evalStride;
		gate.SamplerStride = sampStride;
		gate.AlbedoStride = albStride;
		gate.EvalStepsRun = evalRun;
		gate.SamplerStepsRun = sampRun;
		gate.AlbedoStepsRun = albRun;
		gate.HygieneInfillHits = counts.Infill;
		gate.HygieneJitterHits = counts.Jitter;
		gate.RusinkiewiczHits = counts.Rusinkiewicz;
		gate.InverseSamplingHits = counts.InverseSampling;
		gate.WallMs = sw.ElapsedMilliseconds;
		gate.YuWeightsPresent = yu;
		gate.ClaimsPaperDecoder = false;
		gate.Device = job.Device;
		gate.ManifestJson = Manifest(job, gate);
		gate.Provenance = "path-c: T10 Table 5 loop RelL2/KL/L1; init=CreateTable5; " +
			"scheduled_eval=" + job.EvalSteps + " executed_eval=" + evalRun + " stride=" + evalStride +
			"; scheduled_sampler=" + job.SamplerSteps + " executed_sampler=" + sampRun +
			"; scheduled_albedo=" + job.AlbedoSteps + " executed_albedo=" + albRun +
			"; wall_ms=" + gate.WallMs + "; device=" + job.Device +
			"; yu_weights_present=" + (yu ? "true" : "false") + " (not loaded)" +
			"; not Yu paper weights; not paper-scale (R117/R8); adam_lr=" + AdamLr +
			"; hygiene infill=" + HygieneInfill + " jitter=" + HygieneJitter +
			"; caption=" + UiCaption;
		return gate;
	}

	public static void RequirePaperTable5Train(NeuMatExPathCThreeNetResult r) {
		if (r == null) throw new ArgumentNullException(nameof(r));
		if (!r.PaperTrainComplete)
			throw new ArgumentException("paper Table 5 500k/100k/500k train is not this slice (R117/R172/R212).");
	}

		// cmp-54: train-only init. LockGate never builds a decoder; LockLayout (used by Run and generate tests) calls this.
	static NeuMatExThreeNetBackend BuildTable5Init(NeuMatExPathCThreeNetJob job, out string error) {
		error = null;
		var decoder = NeuMatExThreeNetBackend.CreateTable5(job.Seed);
		NeuMatExDecoderGuard.RequireSha256ContentId(decoder.DecoderId);
		if (decoder.AlbedoHiddenLayers != NeuMatExThreeNetBackend.AlbedoHiddenLayersTable5 ||
		    decoder.AlbedoOutputDim != 4)
			{ error = "Table 5 albedo MUST be 4x64, not A.4 3x64 (R172/R192)."; return null; }
		if (decoder.SampleOutputDim != 2 ||
		    NeuMatExThreeNetBackend.SampleHiddenLayers != 2 ||
		    NeuMatExThreeNetBackend.SampleWidth != 32)
			{ error = "Table 5 sampler MUST be 2x32 (R172)."; return null; }
		if (NeuMatExEvalDecoder.HiddenLayers != 4 || NeuMatExEvalDecoder.HiddenWidth != 64)
			{ error = "Table 5 eval MUST be 4x64 (R172)."; return null; }

		return decoder;
	}

public static NeuMatExPathCThreeNetResult LockLayout(NeuMatExPathCThreeNetJob job) {
		NeuMatExPathCThreeNetResult gate = LockGate(job);
		if (!gate.Ok) return gate;
		gate.Decoder = BuildTable5Init(job, out string initErr);
		if (gate.Decoder == null) return Fail(initErr);
		return gate;
	}

	// cmp-54: bind gates only. Builds no decoder, so the job-API bind never constructs a CreateTable5 stand-in.
	public static NeuMatExPathCThreeNetResult LockGate(NeuMatExPathCThreeNetJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		if (!string.Equals(job.Kind, KindPathCThreeNetTrain, StringComparison.Ordinal))
			return Fail("T10 kind must be path_c_three_net_train (R202/R212).");
		if (!string.Equals(job.Profile, ProfilePathC, StringComparison.Ordinal))
			return Fail("kind=path_c_three_net_train requires profile=path_c (R202/R212). mvp/paper MUST fail.");
		if (string.IsNullOrWhiteSpace(job.DecoderLayout))
			return Fail("decoder_layout must be named before hashing (R202/R212).");
		if (job.DecoderLayout == NeuMatExThreeNetBackend.DecoderLayout ||
		    job.DecoderLayout == NeuMatExDecoderLayout.A4Extract)
			return Fail("MUST NOT use a4_extract / albedo 3x64 on path-C three-net (R192/R212).");
		if (job.DecoderLayout == NeuMatExDecoderLayout.MvpEvalOnly)
			return Fail("MUST NOT persist eval_only as path-C three-net (R212).");
		if (job.DecoderLayout != NeuMatExThreeNetBackend.DecoderLayoutTable5)
			return Fail("T10 requires decoder_layout=table5_trm_basis before first hash (R212).");
		if (job.PersistEvalOnly)
			return Fail("MUST NOT persist eval_only (R212).");
		if (string.Equals(job.Corpus, CorpusObjaversePhotos, StringComparison.Ordinal))
			return Fail("MUST NOT use Objaverse photos as path-C three-net corpus (R118/R212).");
		if (job.Corpus != CorpusTable4Coupled)
			return Fail("T10 samples MUST be Table 4 coupled 22-param / types 0-5 (R121/R212).");
		if (job.InfillFraction != HygieneInfill || job.LatentJitter != HygieneJitter)
			return Fail("path-C train hygiene is 20% infill and +/-0.005 jitter on this train only (R90/R212).");
		if (NeuMatExDeviceGate.TryRefusePaperClaimOnArtist16Gb(
			    job.Artist16GbDevice,
			    job.ClaimPaperSuccessOnArtist16Gb,
			    job.Device,
			    NeuMatExDeviceGate.RecipeTable5Paper,
			    out string claim16Err))
			return Fail(claim16Err);
		if (job.ClaimPaperDecoder)
			return Fail("T10 MUST NOT claim paper decoder (R117). CreateTable5 init is not Yu/paper Table 5.");
		if (job.AllowFullR172Iters) {
			if (!job.LabeledNon16GbDevice)
				return Fail("AllowFullR172Iters requires a labeled non-16GB device (R8/R172/R212).");
			if (IsArtist16GbLabel(job))
				return Fail("MUST NOT run AllowFullR172Iters 500k/100k/500k on the artist 16 GB GPU (R8/R212).");
#if UNITY_EDITOR
			if (IsR172Schedule(job))
				return Fail("EditMode MUST NOT execute AllowFullR172Iters 500k/100k/500k (R172). Use a labeled non-16GB player job.");
#endif
		}

		try {
			NeuMatExDecoderGuard.RequireUnitDirection(job.Wi, "wi");
			NeuMatExDecoderGuard.RequireUnitDirection(job.Wo, "wo");
		} catch (ArgumentException e) {
			return Fail(e.Message);
		}

		NeuMatExDecoderLayout.RequireLayoutMatchesScope(
			job.DecoderLayout, NeuMatExDecoderGuard.HashScopeTable5ThreeNet);

		return new NeuMatExPathCThreeNetResult {
			Ok = true,
			Stage = "bind",
			TrainComplete = false,
			Decoder = null,
			Dataset = job.Corpus,
			Seed = job.Seed,
			Device = job.Device
		};
	}

	public static void RequireTrainComplete(NeuMatExPathCThreeNetResult r) {
		if (r == null) throw new ArgumentNullException(nameof(r));
		if (!r.TrainComplete || !r.Ok)
			throw new ArgumentException("path-C three-net train is not complete (R117/R212). Untrained 4x64 is not this stage.");
	}

	sealed class LoopCounts {
		public int Infill;
		public int Jitter;
		public int Rusinkiewicz;
		public int InverseSampling;
		public readonly SplitMix64 Rng = new SplitMix64(0xC0FFEEUL);
	}

	static int TrainEvalRelL2(NeuMatExThreeNetBackend net, NeuMatExPathCThreeNetJob job, LoopCounts c, int stride) {
		int layer = net.Eval.LayerCount - 1;
		int n = net.Eval.WeightCount(layer);
		int ran = 0;
		for (int s = 0; s < job.EvalSteps; s += stride) {
			SampleCtx ctx = MakeSample(job, s, c);
			Func<double> loss = () => RelL2(net, ctx);
			for (int p = 0; p < ProbesPerStep; p++) {
				int idx = (s * ProbesPerStep + p) % n;
				FiniteDiff(loss, d => net.Eval.AddWeight(layer, idx, d));
			}
			ran++;
		}
		return ran;
	}

	static int TrainSamplerKl(NeuMatExThreeNetBackend net, NeuMatExPathCThreeNetJob job, LoopCounts c, int stride) {
		int layer = net.SampleLayerCount - 1;
		int n = net.SampleWeightCount(layer);
		int ran = 0;
		for (int s = 0; s < job.SamplerSteps; s += stride) {
			SampleCtx ctx = MakeSample(job, s, c);
			Func<double> loss = () => SamplerKl(net, ctx);
			for (int p = 0; p < ProbesPerStep; p++) {
				int idx = (s * ProbesPerStep + p) % n;
				FiniteDiff(loss, d => net.AddSampleWeight(layer, idx, d));
			}
			ran++;
		}
		return ran;
	}

	static int TrainAlbedoL1(NeuMatExThreeNetBackend net, NeuMatExPathCThreeNetJob job, LoopCounts c, int stride) {
		int layer = net.AlbedoLayerCount - 1;
		int n = net.AlbedoWeightCount(layer);
		int ran = 0;
		for (int s = 0; s < job.AlbedoSteps; s += stride) {
			SampleCtx ctx = MakeSample(job, s, c);
			Func<double> loss = () => AlbedoL1(net, ctx);
			for (int p = 0; p < ProbesPerStep; p++) {
				int idx = (s * ProbesPerStep + p) % n;
				FiniteDiff(loss, d => net.AddAlbedoWeight(layer, idx, d));
			}
			ran++;
		}
		return ran;
	}

	static void FiniteDiff(Func<double> loss, Action<double> add) {
		double baseline = loss();
		add(FiniteDiffEps);
		double up = loss();
		add(-2.0 * FiniteDiffEps);
		double down = loss();
		add(FiniteDiffEps);
		if (up < baseline && up <= down) add(FiniteDiffEps);
		else if (down < baseline) add(-FiniteDiffEps);
	}

	struct SampleCtx {
		public double[] Latent;
		public NeuMatExVec3 Wi;
		public NeuMatExVec3 Wo;
		public NeuMatExAnalyticalMaterial Material;
		public NeuMatExVec3 Rho;
	}

	static SampleCtx MakeSample(NeuMatExPathCThreeNetJob job, int step, LoopCounts c) {
		NeuMatExCompileRequest req = NeuMatExRelightHarness.CreateSyntheticRequest();
		req.EnhancementType = step % 6;
		req.Analytical.BaseColor = req.BaseColor;
		var material = new NeuMatExAnalyticalMaterial(req.EnhancementType, req.Analytical);
		bool rusin = c.Rng.NextUnit() < RusinkiewiczFraction;
		if (rusin) c.Rusinkiewicz++;
		else c.InverseSampling++;
		DirPair dir = rusin ? RusinkiewiczDir(step) : InverseSampleDir(c.Rng);
		double[] ell = (double[])req.SpecularLatent.Clone();
		ApplyHygiene(ell, job, c);
		return new SampleCtx {
			Latent = ell,
			Wi = dir.Wi,
			Wo = dir.Wo,
			Material = material,
			Rho = req.BaseColor
		};
	}

	static void ApplyHygiene(double[] ell, NeuMatExPathCThreeNetJob job, LoopCounts c) {
		for (int i = 0; i < ell.Length; i++) {
			ell[i] += c.Rng.NextSymmetric(job.LatentJitter);
			c.Jitter++;
			if (c.Rng.NextUnit() < job.InfillFraction) {
				ell[i] = 0.0;
				c.Infill++;
			}
		}
	}

	static double RelL2(NeuMatExThreeNetBackend net, SampleCtx ctx) {
		NeuMatExEvalOutput o = net.EvalForward(ctx.Latent, ctx.Wi, ctx.Wo);
		NeuMatExVec3 f = ctx.Material.EvaluateSpecular(ctx.Wi, ctx.Wo);
		double t = TransmissionHat(ctx.Material, ctx.Wo);
		double r = Luminance(f);
		double num = Dist2(o.FNeu, f) + Sq(o.TNeu - t) + Sq(o.RNeu - r);
		double den = f.Dot(f) + t * t + r * r + 1e-8;
		return num / den;
	}

	static double SamplerKl(NeuMatExThreeNetBackend net, SampleCtx ctx) {
		double[] z = net.SampleForward(Pack(ctx));
		double[] p = Softmax2(z);
		const double q0 = RusinkiewiczFraction;
		const double q1 = InverseSamplingFraction;
		return p[0] * Math.Log((p[0] + 1e-12) / q0) + p[1] * Math.Log((p[1] + 1e-12) / q1);
	}

	static double AlbedoL1(NeuMatExThreeNetBackend net, SampleCtx ctx) {
		double[] y = net.AlbedoForward(Pack(ctx));
		if (y.Length != 4)
			throw new InvalidOperationException("Table 5 albedo output MUST be 4 (R172).");
		double t = TransmissionHat(ctx.Material, ctx.Wo);
		return Math.Abs(y[0] - ctx.Rho.X) + Math.Abs(y[1] - ctx.Rho.Y) +
		       Math.Abs(y[2] - ctx.Rho.Z) + Math.Abs(y[3] - t);
	}

	static double[] Pack(SampleCtx ctx) {
		var input = new double[NeuMatExEvalDecoder.InputDim];
		Array.Copy(ctx.Latent, 0, input, 0, 6);
		input[6] = ctx.Wi.X; input[7] = ctx.Wi.Y; input[8] = ctx.Wi.Z;
		input[9] = ctx.Wo.X; input[10] = ctx.Wo.Y; input[11] = ctx.Wo.Z;
		return input;
	}

	static double[] Softmax2(double[] z) {
		double a = z.Length > 0 ? z[0] : 0.0;
		double b = z.Length > 1 ? z[1] : 0.0;
		double m = Math.Max(a, b);
		double e0 = Math.Exp(a - m);
		double e1 = Math.Exp(b - m);
		double s = e0 + e1;
		return new[] { e0 / s, e1 / s };
	}

	static double TransmissionHat(NeuMatExAnalyticalMaterial material, NeuMatExVec3 wo) {
		double t = 1.0;
		if (material.Params.LobeWeights[(int)NeuMatExLobe.Coat] > 0.0)
			t *= 1.0 - Math.Min(1.0, NeuMatExFresnel.Dielectric(wo.Z, material.Params.CoatIor));
		if (material.Params.LobeWeights[(int)NeuMatExLobe.Sheen] > 0.0)
			t *= 1.0 - Math.Min(1.0, material.Params.LobeWeights[(int)NeuMatExLobe.Sheen] *
				NeuMatExFresnel.Dielectric(wo.Z, 1.5));
		return t;
	}

	static double Dist2(NeuMatExVec3 a, NeuMatExVec3 b) =>
		Sq(a.X - b.X) + Sq(a.Y - b.Y) + Sq(a.Z - b.Z);

	static double Luminance(NeuMatExVec3 v) => 0.2126 * v.X + 0.7152 * v.Y + 0.0722 * v.Z;

	static double Sq(double x) => x * x;

	struct DirPair {
		public NeuMatExVec3 Wi;
		public NeuMatExVec3 Wo;
	}

	static DirPair RusinkiewiczDir(int step) {
		int k = step % 5;
		if (k == 0) return Pair(0.0, 0.0, 1.0, 0.0, 0.0, 1.0);
		if (k == 1) return Pair(0.2, 0.0, 1.0, -0.2, 0.0, 1.0);
		if (k == 2) return Pair(0.5, 0.1, 0.8, -0.4, 0.2, 0.9);
		if (k == 3) return Pair(0.0, 0.4, 0.9, 0.3, -0.2, 0.9);
		return Pair(0.7, 0.0, 0.7, 0.0, 0.5, 0.85);
	}

	static DirPair InverseSampleDir(SplitMix64 rng) {
		return Pair(rng.NextSymmetric(1.0), rng.NextSymmetric(1.0), 0.6 + 0.4 * rng.NextUnit(),
			rng.NextSymmetric(1.0), rng.NextSymmetric(1.0), 0.6 + 0.4 * rng.NextUnit());
	}

	static DirPair Pair(double ix, double iy, double iz, double ox, double oy, double oz) =>
		new DirPair {
			Wi = new NeuMatExVec3(ix, iy, iz).Normalize(),
			Wo = new NeuMatExVec3(ox, oy, oz).Normalize()
		};

	static string Manifest(NeuMatExPathCThreeNetJob job, NeuMatExPathCThreeNetResult r) {
		return new JObject {
			["kind"] = KindPathCThreeNetTrain,
			["profile"] = job.Profile,
			["decoder_layout"] = r.Decoder.LayoutName,
			["hash_scope"] = r.Decoder.HashScope,
			["decoder_id"] = r.Decoder.DecoderId,
			["seed"] = job.Seed,
			["device"] = job.Device,
			["wall_ms"] = r.WallMs,
			["dataset"] = job.Corpus,
			["yu_weights_present"] = r.YuWeightsPresent,
			["claims_paper_decoder"] = false,
			["paper_train_complete"] = false,
			["eval_steps_scheduled"] = r.EvalStepsScheduled,
			["eval_steps_executed"] = r.EvalStepsRun,
			["sampler_steps_scheduled"] = r.SamplerStepsScheduled,
			["sampler_steps_executed"] = r.SamplerStepsRun,
			["albedo_steps_scheduled"] = r.AlbedoStepsScheduled,
			["albedo_steps_executed"] = r.AlbedoStepsRun,
			["eval_stride"] = r.EvalStride,
			["sampler_stride"] = r.SamplerStride,
			["albedo_stride"] = r.AlbedoStride,
			["allow_full_r172_iters"] = job.AllowFullR172Iters,
			["labeled_non_16gb_device"] = job.LabeledNon16GbDevice,
			["init"] = "CreateTable5"
		}.ToString(Newtonsoft.Json.Formatting.None);
	}

	static NeuMatExPathCThreeNetResult Fail(string error) =>
		new NeuMatExPathCThreeNetResult { Ok = false, Error = error, Stage = "error", TrainComplete = false };

	sealed class SplitMix64 {
		ulong state;
		public SplitMix64(ulong seed) { state = seed; }
		public double NextUnit() {
			state += 0x9E3779B97F4A7C15UL;
			ulong z = state;
			z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
			z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
			z = z ^ (z >> 31);
			return (z >> 11) * (1.0 / 9007199254740992.0);
		}
		public double NextSymmetric(double amplitude) => (NextUnit() * 2.0 - 1.0) * amplitude;
	}
}
}
