using System;
using System.Diagnostics;
using System.IO;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV T4c extract three-net train (R208, R214).
//
// A.4 widths (eval 4x64 / sample 2x32 / albedo 3x64), hash_scope=a4_three_net.
// Own-basis loop vs T4 factory rows. MUST NOT claim Yu/paper or path-C Table 5 (R212).
// Albedo step/loss copied from Table 5 as labeled adaptation (R192 UNRESOLVED A.4 counts).
// Missing Yu: fail-closed ClaimsPaperDecoder; do not skip own-basis; MUST NOT load stub Yu files (R106/R117).

namespace spz.NeuMatEx {

public sealed class NeuMatExExtractThreeNetJob {
	public string Kind = NeuMatExExtractThreeNetTrain.KindOwnBasisTrain;
	public string Profile = "mvp";
	public string DecoderLayout = NeuMatExThreeNetBackend.DecoderLayout;
	public string Corpus = NeuMatExExtractThreeNetTrain.CorpusT4Factory;
	public double InfillFraction = NeuMatExPathCThreeNetTrain.HygieneInfill;
	public double LatentJitter = NeuMatExPathCThreeNetTrain.HygieneJitter;
	public int Seed = 21;
	public NeuMatExVec3 Wi = new NeuMatExVec3(0.0, 0.0, 1.0);
	public NeuMatExVec3 Wo = new NeuMatExVec3(0.0, 0.0, 1.0);
	public bool PersistEvalOnly;
	public int EvalSteps = NeuMatExPathCThreeNetTrain.MvpEvalSteps;
	public int SamplerSteps = NeuMatExPathCThreeNetTrain.MvpSamplerSteps;
	public int AlbedoSteps = NeuMatExPathCThreeNetTrain.MvpAlbedoSteps;
	/// <summary>Paper decoder claim. Missing Yu MUST fail-closed (R117/R208). Default own-basis is false.</summary>
	public bool ClaimsPaperDecoder;
	/// <summary>Optional disk probe. A stub yu_eval.safetensors is not Yu and MUST NOT be loaded.</summary>
	public string YuSearchDirectory;
	/// <summary>Any load path is refused this slice (R106). Do not point at fake files.</summary>
	public string LoadYuWeightsPath;
	/// <summary>Portable three-net sidecar JSON (R205). When RequireSidecar, missing fails closed.</summary>
	public string SidecarJson;
	/// <summary>T4c consumer MUST resolve sidecar before train when true (R205).</summary>
	public bool RequireSidecar;
}

public sealed class NeuMatExA4Binding {
	public NeuMatExThreeNetBackend Decoder { get; }
	public string DecoderId => Decoder.DecoderId;
	public string HashScope => Decoder.HashScope;
	public string LayoutName => Decoder.LayoutName;

	NeuMatExA4Binding(NeuMatExThreeNetBackend decoder) { Decoder = decoder; }

	public static NeuMatExExtractThreeNetResult TryCreate(NeuMatExThreeNetBackend decoder, out NeuMatExA4Binding binding) {
		binding = null;
		if (decoder == null)
			return FailBind("T4c Path A MUST bind a trained A.4 three-net (R208/R209). Missing decoder.");
		if (decoder.HashScope == NeuMatExDecoderGuard.HashScopeEvalOnly)
			return FailBind("MUST NOT bind extract Path A to eval_only (R208/R209).");
		if (decoder.HashScope == NeuMatExDecoderGuard.HashScopeTable5ThreeNet ||
		    decoder.Layout == NeuMatExThreeNetLayout.Table5TrmBasis ||
		    decoder.AlbedoOutputDim != 3)
			return FailBind("A.4 extract MUST NOT bind CreateTable5 / T10 Table 5 (albedo 4x64). Use a4_extract 3x64 (R192/R208).");
		if (decoder.HashScope != NeuMatExDecoderGuard.HashScopeA4ThreeNet)
			return FailBind("extract bind requires hash_scope=a4_three_net (R208).");
		if (decoder.LayoutName != NeuMatExThreeNetBackend.DecoderLayout)
			return FailBind("extract bind requires decoder_layout=a4_extract (R208).");
		NeuMatExDecoderGuard.RequireSha256ContentId(decoder.DecoderId);
		binding = new NeuMatExA4Binding(decoder);
		return new NeuMatExExtractThreeNetResult { Ok = true, Stage = "bind", Binding = binding, Decoder = decoder };
	}

	static NeuMatExExtractThreeNetResult FailBind(string error) =>
		new NeuMatExExtractThreeNetResult { Ok = false, Error = error, Stage = "error" };
}

public sealed class NeuMatExExtractThreeNetResult {
	public bool Ok;
	public string Error = string.Empty;
	public string Stage = "error";
	public bool TrainComplete;
	public NeuMatExThreeNetBackend Decoder;
	public NeuMatExA4Binding Binding;
	public string ManifestJson = string.Empty;
	public string SidecarJson = string.Empty;
	public long WallMs;
	public int HygieneInfillHits;
	public int HygieneJitterHits;
}

public static class NeuMatExExtractThreeNetTrain {
	public const string KindOwnBasisTrain = "own_basis_train";
	public const string StageName = "own_basis_train";
	public const string CorpusT4Factory = "t4_synthetic_factory";
	public const string CorpusObjaversePhotos = NeuMatExPathCThreeNetTrain.CorpusObjaversePhotos;
	public const string YuWeightsStatusUnresolved = "UNRESOLVED (R106)";
	public const string AlbedoPaperItersUnresolved = "UNRESOLVED (R192/R208)";

	/// <summary>Yu extract checkpoints are not in-repo. File presence is not a paper decoder (R106/R117).</summary>
	public static bool YuPaperExtractWeightsResolved => false;

	/// <summary>MUST NOT load stub yu_eval.safetensors or any path as Yu extract weights (R106/R208).</summary>
	public static NeuMatExExtractThreeNetResult TryLoadYuExtractWeights(string path) {
		string named = string.IsNullOrEmpty(path) ? "(empty)" : Path.GetFileName(path);
		return Fail("Yu/paper extract weights are UNRESOLVED (R106/R208). MUST NOT load fake Yu files. refused=" + named);
	}

	public static NeuMatExExtractThreeNetResult Run(NeuMatExExtractThreeNetJob job) {
		NeuMatExExtractThreeNetResult gate = LockLayout(job);
		if (!gate.Ok) return gate;
		NeuMatExExtractThreeNetResult sidecar = ResolveSidecar(job, gate);
		if (!sidecar.Ok) return sidecar;
		gate = sidecar;
		if (job.EvalSteps <= 0 || job.SamplerSteps <= 0 || job.AlbedoSteps <= 0)
			return Fail("T4c train steps must be positive.");
		if (job.EvalSteps == NeuMatExPathCThreeNetTrain.EvalStepsRelL2 &&
		    job.SamplerSteps == NeuMatExPathCThreeNetTrain.SamplerStepsKl &&
		    job.AlbedoSteps == NeuMatExPathCThreeNetTrain.AlbedoStepsL1)
			return Fail("paper 500k/100k/500k is not T4c (R208). A.4 step counts UNRESOLVED; adaptation only.");
		if (job.EvalSteps > NeuMatExPathCThreeNetTrain.MvpEvalSteps ||
		    job.SamplerSteps > NeuMatExPathCThreeNetTrain.MvpSamplerSteps ||
		    job.AlbedoSteps > NeuMatExPathCThreeNetTrain.MvpAlbedoSteps)
			return Fail("T4c EditMode cap is 8 eval/sample/albedo steps (R208). A.4 paper iteration counts UNRESOLVED (R192).");

		NeuMatExExtractThreeNetResult yuGate = GateYuClaims(job);
		if (!yuGate.Ok) return yuGate;

		NeuMatExDatasetManifest factory;
		try {
			// Never pass YuSearchDirectory into T4 factory: a stub file MUST NOT skip own-basis (R117).
			factory = NeuMatExSyntheticDatasetFactory.Build(job.Seed);
		} catch (Exception e) {
			return Fail("T4 factory samples required (R208): " + e.Message);
		}
		if (factory.Rows.Count < 6)
			return Fail("T4 factory MUST supply types 0-5 (R208).");

		string idBefore = gate.Decoder.DecoderId;
		var sw = Stopwatch.StartNew();
		var counts = new LoopCounts();
		TrainEval(gate.Decoder, job, factory, counts);
		TrainSampler(gate.Decoder, job, factory, counts);
		TrainAlbedo(gate.Decoder, job, factory, counts);
		gate.Decoder.Rehash();
		sw.Stop();
		if (gate.Decoder.DecoderId == idBefore)
			return Fail("T4c MUST update decoder weights (R208). Untrained A.4 is not this stage.");

		gate.Ok = true;
		gate.Stage = StageName;
		gate.TrainComplete = true;
		gate.WallMs = sw.ElapsedMilliseconds;
		gate.HygieneInfillHits = counts.Infill;
		gate.HygieneJitterHits = counts.Jitter;
		gate.ManifestJson = Manifest(job, gate.Decoder, factory, gate.WallMs);
		try {
			gate.SidecarJson = NeuMatExThreeNetSidecar.Write(gate.Decoder);
		} catch (Exception e) {
			return Fail("T4c MUST persist a three-net sidecar after train (R205): " + e.Message);
		}
		NeuMatExExtractThreeNetResult bound = BindA4(gate);
		if (bound.Ok) gate.Binding = bound.Binding;
		return gate;
	}

	static NeuMatExExtractThreeNetResult ResolveSidecar(
		NeuMatExExtractThreeNetJob job, NeuMatExExtractThreeNetResult gate) {
		bool missing = string.IsNullOrWhiteSpace(job.SidecarJson);
		if (job.RequireSidecar && missing)
			return Fail("T4c MUST resolve three-net sidecar before train (R205). Missing sidecar.");
		if (missing)
			return gate;
		NeuMatExThreeNetSidecarResult load = NeuMatExThreeNetSidecar.Load(
			job.SidecarJson, NeuMatExThreeNetBackend.DecoderLayout);
		if (!load.Ok) return Fail(load.Error);
		gate.Decoder = load.Decoder;
		return gate;
	}

	public static NeuMatExExtractThreeNetResult LockLayout(NeuMatExExtractThreeNetJob job) {
		if (job == null) throw new ArgumentNullException(nameof(job));
		if (!string.Equals(job.Kind, KindOwnBasisTrain, StringComparison.Ordinal))
			return Fail("T4c kind must be own_basis_train (R202/R208).");
		if (string.Equals(job.Profile, NeuMatExPathCThreeNetTrain.ProfilePathC, StringComparison.Ordinal))
			return Fail("T4c MUST NOT use profile=path_c (that is T10/R212).");
		if (string.Equals(job.Profile, "paper", StringComparison.Ordinal))
			return Fail("paper extract three-net step counts are UNRESOLVED (R208). This slice is own-basis mvp.");
		if (!string.Equals(job.Profile, "mvp", StringComparison.Ordinal))
			return Fail("T4c own-basis train uses profile=mvp (R46/R208).");
		if (string.IsNullOrWhiteSpace(job.DecoderLayout))
			return Fail("decoder_layout must be named before hashing (R202/R208).");
		if (job.DecoderLayout == NeuMatExThreeNetBackend.DecoderLayoutTable5)
			return Fail("T4c is a4_extract / albedo 3x64. Table 5 is T10/R212.");
		if (job.DecoderLayout != NeuMatExThreeNetBackend.DecoderLayout)
			return Fail("T4c requires decoder_layout=a4_extract (R208).");
		if (job.ClaimsPaperDecoder)
			return Fail("ClaimsPaperDecoder MUST fail-closed: Yu extract weights are UNRESOLVED (R106/R117/R208). Own-basis continues only when claims_paper_decoder=false.");
		if (!string.IsNullOrEmpty(job.LoadYuWeightsPath))
			return TryLoadYuExtractWeights(job.LoadYuWeightsPath);
		if (job.PersistEvalOnly)
			return Fail("MUST NOT persist eval_only for extract three-net (R208).");
		if (job.Corpus == CorpusObjaversePhotos)
			return Fail("MUST NOT use Objaverse photos as universal-MLP corpus (R118/R208).");
		if (job.Corpus != CorpusT4Factory)
			return Fail("T4c samples MUST come from the T4 synthetic factory (R208).");
		if (job.InfillFraction != NeuMatExPathCThreeNetTrain.HygieneInfill ||
		    job.LatentJitter != NeuMatExPathCThreeNetTrain.HygieneJitter)
			return Fail("extract three-net hygiene is 20% infill and +/-0.005 jitter (R90/R208).");
		try {
			NeuMatExDecoderGuard.RequireUnitDirection(job.Wi, "wi");
			NeuMatExDecoderGuard.RequireUnitDirection(job.Wo, "wo");
		} catch (ArgumentException e) {
			return Fail(e.Message);
		}
		NeuMatExDecoderLayout.RequireLayoutMatchesScope(
			job.DecoderLayout, NeuMatExDecoderGuard.HashScopeA4ThreeNet);

		var decoder = new NeuMatExThreeNetBackend(job.Seed);
		if (decoder.AlbedoOutputDim != 3 || decoder.AlbedoHiddenLayers != 3)
			return Fail("A.4 albedo MUST be 3x64 (R72/R208).");
		NeuMatExDecoderGuard.RequireSha256ContentId(decoder.DecoderId);
		string sidecarJson;
		try {
			sidecarJson = NeuMatExThreeNetSidecar.Write(decoder);
		} catch (Exception e) {
			return Fail("T4c LockLayout MUST populate three-net sidecar (R205): " + e.Message);
		}
		return new NeuMatExExtractThreeNetResult {
			Ok = true,
			Stage = "sidecar_populated",
			TrainComplete = false,
			Decoder = decoder,
			SidecarJson = sidecarJson
		};
	}

	/// <summary>
	/// Live extract chain, code-before-train: lock A.4, write sidecar, no own-basis loop.
	/// Path A consumes this sidecar. MUST NOT run paper/Yu train.
	/// </summary>
	public static NeuMatExExtractThreeNetResult PopulateSidecar(NeuMatExExtractThreeNetJob job) {
		return LockLayout(job);
	}

	public static void RequireTrainComplete(NeuMatExExtractThreeNetResult r) {
		if (r == null) throw new ArgumentNullException(nameof(r));
		if (!r.TrainComplete || !r.Ok)
			throw new ArgumentException("extract three-net train is not complete (R117/R208).");
	}

	public static NeuMatExExtractThreeNetResult BindA4(NeuMatExThreeNetBackend decoder) {
		return NeuMatExA4Binding.TryCreate(decoder, out _);
	}

	public static NeuMatExExtractThreeNetResult BindA4(NeuMatExExtractThreeNetResult trained) {
		if (trained == null) throw new ArgumentNullException(nameof(trained));
		if (!trained.Ok || !trained.TrainComplete)
			return new NeuMatExExtractThreeNetResult {
				Ok = false, Error = "A.4 Path A bind requires a completed T4c train (R208/R209).", Stage = "error"
			};
		NeuMatExExtractThreeNetResult r = NeuMatExA4Binding.TryCreate(trained.Decoder, out NeuMatExA4Binding binding);
		if (r.Ok) {
			r.TrainComplete = true;
			r.Binding = binding;
			r.Decoder = trained.Decoder;
			r.ManifestJson = trained.ManifestJson;
			r.SidecarJson = trained.SidecarJson;
		}
		return r;
	}

	public static NeuMatExCompileResult BakePathA(NeuMatExExtractThreeNetResult trained) {
		NeuMatExExtractThreeNetResult bind = BindA4(trained);
		if (!bind.Ok)
			return new NeuMatExCompileResult { Ok = false, Error = bind.Error };
		if (string.IsNullOrWhiteSpace(bind.SidecarJson) && string.IsNullOrWhiteSpace(trained.SidecarJson))
			return new NeuMatExCompileResult {
				Ok = false,
				Error = "Path A extract bake MUST resolve three-net sidecar (R205). Missing sidecar."
			};
		// Loop 10 fix: the only request here is the synthetic slice material, so a bake would report success
		// for data that is not the artist's. Sidecar checks above still run; the bake itself is refused.
		return RefuseSyntheticBake();
	}

	static NeuMatExCompileResult RefuseSyntheticBake() => new NeuMatExCompileResult {
		Ok = false,
		Error = "Path A bake is not wired to the artist material: only the synthetic slice request exists, so no bake success is reported (R208/R209)."
	};

	/// <summary>Live Path A from populated sidecar only. No T4c train loop.</summary>
	public static NeuMatExCompileResult BakePathALive(NeuMatExExtractThreeNetResult populated) {
		if (populated == null)
			return new NeuMatExCompileResult { Ok = false, Error = "missing T4c populate result (R205)." };
		if (!populated.Ok)
			return new NeuMatExCompileResult { Ok = false, Error = populated.Error };
		if (string.IsNullOrWhiteSpace(populated.SidecarJson))
			return new NeuMatExCompileResult {
				Ok = false,
				Error = "Path A live chain MUST resolve three-net sidecar (R205). Missing sidecar."
			};
		// Loop 10 fix: same as BakePathA. The live chain has no artist request, so it refuses instead of
		// baking the synthetic slice material and reporting Ok.
		return RefuseSyntheticBake();
	}

	public static void RequireNotEvalOnlyOrPathAUntrained(NeuMatExThreeNetBackend net) {
		if (net == null) throw new ArgumentNullException(nameof(net));
		if (net.HashScope == NeuMatExDecoderGuard.HashScopeEvalOnly)
			throw new ArgumentException("MUST NOT tick T4c from T2 eval_only (R208).");
	}

	static string Manifest(NeuMatExExtractThreeNetJob job, NeuMatExThreeNetBackend net,
		NeuMatExDatasetManifest factory, long wallMs) {
		var types = new JArray();
		for (int i = 0; i < factory.Rows.Count; i++)
			types.Add(factory.Rows[i].EnhancementType);
		return new JObject {
			["dataset_name"] = factory.DatasetName,
			["kind"] = KindOwnBasisTrain,
			["profile"] = job.Profile,
			["decoder_layout"] = net.LayoutName,
			["hash_scope"] = net.HashScope,
			["decoder_id"] = net.DecoderId,
			["seed"] = job.Seed,
			["wall_ms"] = wallMs,
			["yu_weights_present"] = false,
			["claims_paper_decoder"] = false,
			["yu_weights_status"] = YuWeightsStatusUnresolved,
			["albedo_paper_iters"] = AlbedoPaperItersUnresolved,
			["albedo_steps_from_table5"] = "adaptation (R192 A.4 counts UNRESOLVED)",
			["hygiene_infill"] = job.InfillFraction,
			["hygiene_jitter"] = job.LatentJitter,
			["enhancement_types"] = types,
			["split"] = "train"
		}.ToString(Newtonsoft.Json.Formatting.None);
	}

	sealed class LoopCounts {
		public int Infill;
		public int Jitter;
		public readonly Rng Rng = new Rng(0xA4E4UL);
	}

	struct SampleCtx {
		public double[] Latent;
		public NeuMatExVec3 Wi;
		public NeuMatExVec3 Wo;
		public NeuMatExAnalyticalMaterial Material;
		public NeuMatExVec3 Rho;
	}

	static void TrainEval(NeuMatExThreeNetBackend net, NeuMatExExtractThreeNetJob job,
		NeuMatExDatasetManifest factory, LoopCounts c) {
		int layer = net.Eval.LayerCount - 1;
		int n = net.Eval.WeightCount(layer);
		for (int s = 0; s < job.EvalSteps; s++) {
			SampleCtx ctx = MakeSample(job, factory, s, c);
			Func<double> loss = () => RelL2(net, ctx);
			for (int p = 0; p < NeuMatExPathCThreeNetTrain.ProbesPerStep; p++)
				FiniteDiff(loss, d => net.Eval.AddWeight(layer, (s * 4 + p) % n, d));
		}
	}

	static void TrainSampler(NeuMatExThreeNetBackend net, NeuMatExExtractThreeNetJob job,
		NeuMatExDatasetManifest factory, LoopCounts c) {
		int layer = net.SampleLayerCount - 1;
		int n = net.SampleWeightCount(layer);
		for (int s = 0; s < job.SamplerSteps; s++) {
			SampleCtx ctx = MakeSample(job, factory, s, c);
			Func<double> loss = () => SamplerKl(net, ctx);
			for (int p = 0; p < NeuMatExPathCThreeNetTrain.ProbesPerStep; p++)
				FiniteDiff(loss, d => net.AddSampleWeight(layer, (s * 4 + p) % n, d));
		}
	}

	static void TrainAlbedo(NeuMatExThreeNetBackend net, NeuMatExExtractThreeNetJob job,
		NeuMatExDatasetManifest factory, LoopCounts c) {
		int layer = net.AlbedoLayerCount - 1;
		int n = net.AlbedoWeightCount(layer);
		for (int s = 0; s < job.AlbedoSteps; s++) {
			SampleCtx ctx = MakeSample(job, factory, s, c);
			Func<double> loss = () => AlbedoL1(net, ctx);
			for (int p = 0; p < NeuMatExPathCThreeNetTrain.ProbesPerStep; p++)
				FiniteDiff(loss, d => net.AddAlbedoWeight(layer, (s * 4 + p) % n, d));
		}
	}

	static SampleCtx MakeSample(NeuMatExExtractThreeNetJob job, NeuMatExDatasetManifest factory,
		int step, LoopCounts c) {
		NeuMatExDatasetRow row = factory.Rows[step % factory.Rows.Count];
		var material = new NeuMatExAnalyticalMaterial(row.EnhancementType, row.Package.Analytical);
		bool rusin = c.Rng.NextUnit() < NeuMatExPathCThreeNetTrain.RusinkiewiczFraction;
		NeuMatExVec3 wi;
		NeuMatExVec3 wo;
		if (rusin) {
			wi = job.Wi;
			wo = job.Wo;
		} else {
			wi = new NeuMatExVec3(c.Rng.NextSymmetric(1.0), c.Rng.NextSymmetric(1.0), 0.7).Normalize();
			wo = new NeuMatExVec3(c.Rng.NextSymmetric(1.0), c.Rng.NextSymmetric(1.0), 0.7).Normalize();
		}
		double[] ell = (double[])row.Package.SpecularLatent.Clone();
		for (int i = 0; i < ell.Length; i++) {
			ell[i] += c.Rng.NextSymmetric(job.LatentJitter);
			c.Jitter++;
			if (c.Rng.NextUnit() < job.InfillFraction) {
				ell[i] = 0.0;
				c.Infill++;
			}
		}
		return new SampleCtx {
			Latent = ell,
			Wi = wi,
			Wo = wo,
			Material = material,
			Rho = row.Package.BaseColor
		};
	}

	static void FiniteDiff(Func<double> loss, Action<double> add) {
		double eps = NeuMatExPathCThreeNetTrain.FiniteDiffEps;
		double baseline = loss();
		add(eps);
		double up = loss();
		add(-2.0 * eps);
		double down = loss();
		add(eps);
		if (up < baseline && up <= down) add(eps);
		else if (down < baseline) add(-eps);
	}

	static double RelL2(NeuMatExThreeNetBackend net, SampleCtx ctx) {
		NeuMatExEvalOutput o = net.EvalForward(ctx.Latent, ctx.Wi, ctx.Wo);
		NeuMatExVec3 f = ctx.Material.EvaluateSpecular(ctx.Wi, ctx.Wo);
		double t = 1.0;
		double r = 0.2126 * f.X + 0.7152 * f.Y + 0.0722 * f.Z;
		double num = Dist2(o.FNeu, f) + (o.TNeu - t) * (o.TNeu - t) + (o.RNeu - r) * (o.RNeu - r);
		double den = f.Dot(f) + t * t + r * r + 1e-8;
		return num / den;
	}

	static double SamplerKl(NeuMatExThreeNetBackend net, SampleCtx ctx) {
		double[] z = net.SampleForward(Pack(ctx));
		double a = z.Length > 0 ? z[0] : 0.0;
		double b = z.Length > 1 ? z[1] : 0.0;
		double m = Math.Max(a, b);
		double e0 = Math.Exp(a - m);
		double e1 = Math.Exp(b - m);
		double s = e0 + e1;
		double p0 = e0 / s;
		double p1 = e1 / s;
		const double q0 = NeuMatExPathCThreeNetTrain.RusinkiewiczFraction;
		const double q1 = NeuMatExPathCThreeNetTrain.InverseSamplingFraction;
		return p0 * Math.Log((p0 + 1e-12) / q0) + p1 * Math.Log((p1 + 1e-12) / q1);
	}

	static double AlbedoL1(NeuMatExThreeNetBackend net, SampleCtx ctx) {
		double[] y = net.AlbedoForward(Pack(ctx));
		if (y.Length != 3)
			throw new InvalidOperationException("A.4 albedo output MUST be 3 (R72).");
		return Math.Abs(y[0] - ctx.Rho.X) + Math.Abs(y[1] - ctx.Rho.Y) + Math.Abs(y[2] - ctx.Rho.Z);
	}

	static double[] Pack(SampleCtx ctx) {
		var input = new double[NeuMatExEvalDecoder.InputDim];
		Array.Copy(ctx.Latent, 0, input, 0, 6);
		input[6] = ctx.Wi.X; input[7] = ctx.Wi.Y; input[8] = ctx.Wi.Z;
		input[9] = ctx.Wo.X; input[10] = ctx.Wo.Y; input[11] = ctx.Wo.Z;
		return input;
	}

	static double Dist2(NeuMatExVec3 a, NeuMatExVec3 b) {
		double dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z;
		return dx * dx + dy * dy + dz * dz;
	}

	static NeuMatExExtractThreeNetResult GateYuClaims(NeuMatExExtractThreeNetJob job) {
		if (job.ClaimsPaperDecoder)
			return Fail("ClaimsPaperDecoder MUST fail-closed: Yu extract weights are UNRESOLVED (R106/R117/R208). Own-basis continues only when claims_paper_decoder=false.");
		if (!string.IsNullOrEmpty(job.LoadYuWeightsPath))
			return TryLoadYuExtractWeights(job.LoadYuWeightsPath);
		if (YuPaperExtractWeightsResolved)
			return Fail("Yu paper extract resolved is out of this own-basis slice (R117/R208).");
		// Stub filename on disk is not Yu. Do not load; do not skip own-basis (R117).
		if (!string.IsNullOrEmpty(job.YuSearchDirectory) &&
		    File.Exists(Path.Combine(job.YuSearchDirectory, NeuMatExSyntheticDatasetFactory.YuCheckpointFileName))) {
			NeuMatExExtractThreeNetResult refused = TryLoadYuExtractWeights(
				Path.Combine(job.YuSearchDirectory, NeuMatExSyntheticDatasetFactory.YuCheckpointFileName));
			if (refused.Ok)
				return Fail("stub Yu file MUST NOT load as paper extract weights (R106/R208).");
		}
		return new NeuMatExExtractThreeNetResult { Ok = true, Stage = "yu_gate" };
	}

	static NeuMatExExtractThreeNetResult Fail(string error) =>
		new NeuMatExExtractThreeNetResult { Ok = false, Error = error, Stage = "error" };

	sealed class Rng {
		ulong state;
		public Rng(ulong seed) { state = seed; }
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
