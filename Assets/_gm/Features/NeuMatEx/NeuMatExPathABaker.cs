using System;

// NeuMatEx_REV Path A bake (spec R20, R30, R55, R57, R209).
//
// Frozen D_neu, optimize 6D latents only. Sampling decoder is NOT in the loss (TRM footnote 2).
// Encoder dump is not Path A (R55). eval_only T2 stubs are refused (R209).
// Paper-profile opt is Table 5 100k L1 (R172). This slice uses MvpBakeSteps as labeled adaptation.
// Furnace after fit is analytical composite on unchanged rho_d (R56 slack 1+0.02); neural T_neu furnace
// is deferred until R208 trains D_neu (untrained nets are not a paper decoder, R117).

namespace spz.NeuMatEx {

public static class NeuMatExPathABaker {
	public const double LambdaF = 0.95;
	public const double LambdaT = 0.04;
	public const double LambdaR = 0.01;
	public const int PaperMaterialOptSteps = 100000;
	public const int MvpBakeSteps = 32;
	public const string PathAProvenancePrefix = "path-a:";
	public const string EncoderDumpProvenancePrefix = "encoder-dump:";

	public static NeuMatExCompileResult BakeAgainstEvalOnly(NeuMatExCompileRequest request, NeuMatExEvalDecoder eval) {
		if (eval == null) throw new ArgumentNullException(nameof(eval));
		return Fail("MUST NOT bake Path A against eval_only (R209/R55). Frozen three-net required.");
	}

	public static NeuMatExMaterialPackage EncoderDump(NeuMatExCompileRequest request, NeuMatExThreeNetBackend frozen) {
		if (request == null) throw new ArgumentNullException(nameof(request));
		if (frozen == null) throw new ArgumentNullException(nameof(frozen));
		NeuMatExCompileResult c = NeuMatExCompiler.Compile(CloneRequest(request), frozen.Eval);
		if (!c.Ok) throw new InvalidOperationException("encoder dump source failed furnace: " + c.Error);
		c.Package.DecoderId = frozen.DecoderId;
		c.Package.LatentSpaceId = frozen.DecoderId;
		c.Package.HashScope = frozen.HashScope;
		c.Package.DecoderLayout = NeuMatExThreeNetBackend.DecoderLayout;
		c.Package.EvalSeed = null;
		c.Package.Provenance = EncoderDumpProvenancePrefix +
			" analytical encoder init; not Path A (R55/R30 footnote 1)";
		c.Package.BakeSteps = 0;
		return c.Package;
	}

	public static void RequirePathA(NeuMatExMaterialPackage pkg) {
		if (pkg == null) throw new ArgumentNullException(nameof(pkg));
		string p = pkg.Provenance ?? "";
		if (p.StartsWith(EncoderDumpProvenancePrefix, StringComparison.Ordinal))
			throw new ArgumentException("encoder-dump packages MUST fail load as compiled Path A (R55/R209).");
		if (p.StartsWith("t3-slice:", StringComparison.Ordinal))
			throw new ArgumentException("t3-slice is not Path A (R15/R209).");
		if (!p.StartsWith(PathAProvenancePrefix, StringComparison.Ordinal))
			throw new ArgumentException("Path A package must use path-a: provenance (R209).");
		if (pkg.HashScope == NeuMatExDecoderGuard.HashScopeEvalOnly)
			throw new ArgumentException("Path A must not use hash_scope=eval_only (R209).");
		if (!NeuMatExDecoderGuard.IsThreeNetScope(pkg.HashScope))
			throw new ArgumentException("Path A requires a4_three_net or table5_three_net (R209).");
	}

	public static NeuMatExCompileResult Bake(NeuMatExCompileRequest request, NeuMatExThreeNetBackend frozen) =>
		Bake(request, frozen, MvpBakeSteps);

	/// <summary>Extract Path A only: A.4 bind required. CreateTable5 / T10 Table 5 cannot enter this entry.</summary>
	public static NeuMatExCompileResult BakeA4(NeuMatExCompileRequest request, NeuMatExA4Binding binding) {
		if (binding == null)
			return Fail("Path A extract bake requires NeuMatExA4Binding (R208/R209). Table 5 / CreateTable5 MUST NOT enter this entry.");
		if (binding.Decoder == null || binding.Decoder.AlbedoOutputDim != 3 ||
		    binding.HashScope != NeuMatExDecoderGuard.HashScopeA4ThreeNet)
			return Fail("BakeA4 is A.4-only (albedo 3x64, a4_three_net). No Table 5 contamination (R192).");
		return Bake(request, binding.Decoder, MvpBakeSteps);
	}

	/// <summary>Portable Path A: resolve three-net sidecar (R205) then bake. Missing sidecar fails closed.</summary>
	public static NeuMatExCompileResult BakeFromSidecar(NeuMatExCompileRequest request, string sidecarJson) {
		NeuMatExThreeNetSidecarResult sc = NeuMatExThreeNetSidecar.Load(sidecarJson);
		if (!sc.Ok) return Fail(sc.Error);
		return Bake(request, sc.Decoder, MvpBakeSteps);
	}

	/// <summary>Extract Path A from a portable A.4 sidecar. Table 5 sidecars fail closed.</summary>
	public static NeuMatExCompileResult BakeA4FromSidecar(NeuMatExCompileRequest request, string sidecarJson) {
		NeuMatExThreeNetSidecarResult sc = NeuMatExThreeNetSidecar.Load(
			sidecarJson, NeuMatExThreeNetBackend.DecoderLayout);
		if (!sc.Ok) return Fail(sc.Error);
		NeuMatExExtractThreeNetResult bind = NeuMatExA4Binding.TryCreate(sc.Decoder, out NeuMatExA4Binding binding);
		if (!bind.Ok) return Fail(bind.Error);
		return BakeA4(request, binding);
	}

	public static NeuMatExCompileResult Bake(NeuMatExCompileRequest request, NeuMatExThreeNetBackend frozen, int steps) {
		if (request == null) throw new ArgumentNullException(nameof(request));
		if (frozen == null) throw new ArgumentNullException(nameof(frozen));
		if (steps <= 0) return Fail("Path A bake steps must be positive.");
		NeuMatExCompileResult resolved = ResolveSidecar(frozen, out NeuMatExThreeNetBackend portable);
		if (!resolved.Ok) return resolved;
		frozen = portable;
		if (frozen.HashScope != NeuMatExDecoderGuard.HashScopeA4ThreeNet &&
		    frozen.HashScope != NeuMatExDecoderGuard.HashScopeTable5ThreeNet)
			return Fail("Path A requires frozen three-net hash_scope (R209).");

		string fingerprintBefore = frozen.Fingerprint;
		int sampleCallsBefore = frozen.SampleForwardCalls;

		NeuMatExCompileResult gate = NeuMatExCompiler.Compile(CloneRequest(request), frozen.Eval);
		if (!gate.Ok)
			return Fail("Path A source failed white-furnace (R56): " + gate.Error);

		NeuMatExAnalyticalMaterial material;
		try {
			var analytical = request.Analytical.Clone();
			analytical.BaseColor = request.BaseColor;
			material = new NeuMatExAnalyticalMaterial(request.EnhancementType, analytical);
		} catch (ArgumentException e) {
			return Fail(e.Message);
		}

		double[] latent = EncoderInit(request);
		var dirs = SampleDirections();
		for (int s = 0; s < steps; s++)
			CoordinateDescent(frozen, material, latent, dirs);

		if (frozen.Fingerprint != fingerprintBefore)
			return Fail("Path A MUST NOT optimize decoder weights (R208/R209).");
		if (frozen.SampleForwardCalls != sampleCallsBefore)
			return Fail("Path A bake MUST NOT require sampling-decoder terms (R30/R209).");

		NeuMatExVec3 rho = request.BaseColor;
		NeuMatExVec3 nrm = request.Normal;
		var package = new NeuMatExMaterialPackage {
			DecoderId = frozen.DecoderId,
			LatentSpaceId = frozen.DecoderId,
			BaseColor = rho,
			Normal = nrm,
			SpecularLatent = (double[])latent.Clone(),
			EnhancementType = request.EnhancementType,
			Analytical = request.Analytical.Clone(),
			Provenance = PathAProvenancePrefix +
				" frozen A.4 three-net latent fit; steps=" + steps +
				(steps == PaperMaterialOptSteps
					? " (Table 5 100k)"
					: " mvp adaptation not Table 5 100k (R172/R209)") +
				"; decoder untrained (R117); masks=procedural_or_constant; lambdas 0.95/0.04/0.01 (R57)",
			HashScope = frozen.HashScope,
			EvalSeed = null,
			DecoderLayout = frozen.LayoutName,
			BakeSteps = steps,
			WeightsSidecarSchema = NeuMatExThreeNetSidecar.SchemaId
		};
		package.Analytical.BaseColor = rho;

		if (package.BaseColor.X != rho.X || package.Normal.Z != nrm.Z)
			return Fail("Path A must pass through rho_d and normals (R15/R32).");

		string sidecarJson;
		try {
			sidecarJson = NeuMatExThreeNetSidecar.Write(frozen);
		} catch (Exception e) {
			return Fail("Path A MUST populate three-net sidecar (R205): " + e.Message);
		}

		return new NeuMatExCompileResult {
			Ok = true,
			Package = package,
			FurnaceMaxAlbedo = gate.FurnaceMaxAlbedo,
			ThreeNetSidecarJson = sidecarJson
		};
	}

	static double[] EncoderInit(NeuMatExCompileRequest request) {
		if (request.SpecularLatent != null && request.SpecularLatent.Length == NeuMatExLatentBuffer.Channels)
			return (double[])request.SpecularLatent.Clone();
		return new double[NeuMatExLatentBuffer.Channels];
	}

	static void CoordinateDescent(NeuMatExThreeNetBackend frozen, NeuMatExAnalyticalMaterial material,
		double[] latent, DirPair[] dirs) {
		const double eps = 1e-3;
		double baseLoss = CombinedLoss(frozen, material, latent, dirs);
		for (int d = 0; d < latent.Length; d++) {
			double orig = latent[d];
			latent[d] = orig + eps;
			double up = CombinedLoss(frozen, material, latent, dirs);
			latent[d] = orig - eps;
			double down = CombinedLoss(frozen, material, latent, dirs);
			if (up < baseLoss && up <= down) {
				latent[d] = orig + eps;
				baseLoss = up;
			} else if (down < baseLoss) {
				latent[d] = orig - eps;
				baseLoss = down;
			} else {
				latent[d] = orig;
			}
		}
	}

	static double CombinedLoss(NeuMatExThreeNetBackend frozen, NeuMatExAnalyticalMaterial material,
		double[] latent, DirPair[] dirs) {
		double sum = 0.0;
		for (int i = 0; i < dirs.Length; i++) {
			NeuMatExEvalOutput o = frozen.EvalForward(latent, dirs[i].Wi, dirs[i].Wo);
			NeuMatExVec3 fTarget = material.EvaluateSpecular(dirs[i].Wi, dirs[i].Wo);
			double tTarget = TransmissionHat(material, dirs[i].Wo);
			double rTarget = Luminance(fTarget);
			sum += LambdaF * L1(o.FNeu, fTarget);
			sum += LambdaT * Math.Abs(o.TNeu - tTarget);
			sum += LambdaR * Math.Abs(o.RNeu - rTarget);
		}
		return sum / dirs.Length;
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

	static double L1(NeuMatExVec3 a, NeuMatExVec3 b) =>
		Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) + Math.Abs(a.Z - b.Z);

	static double Luminance(NeuMatExVec3 v) => 0.2126 * v.X + 0.7152 * v.Y + 0.0722 * v.Z;

	struct DirPair {
		public NeuMatExVec3 Wi;
		public NeuMatExVec3 Wo;
	}

	static DirPair[] SampleDirections() {
		return new[] {
			Pair(0.0, 0.0, 1.0, 0.0, 0.0, 1.0),
			Pair(0.2, 0.0, 1.0, -0.2, 0.0, 1.0),
			Pair(0.5, 0.1, 0.8, -0.4, 0.2, 0.9),
			Pair(0.0, 0.4, 0.9, 0.3, -0.2, 0.9),
			Pair(0.7, 0.0, 0.7, 0.0, 0.5, 0.85)
		};
	}

	static DirPair Pair(double ix, double iy, double iz, double ox, double oy, double oz) =>
		new DirPair {
			Wi = new NeuMatExVec3(ix, iy, iz).Normalize(),
			Wo = new NeuMatExVec3(ox, oy, oz).Normalize()
		};

	static NeuMatExCompileRequest CloneRequest(NeuMatExCompileRequest r) {
		return new NeuMatExCompileRequest {
			BaseColor = r.BaseColor,
			Normal = r.Normal,
			SpecularLatent = r.SpecularLatent == null ? new double[6] : (double[])r.SpecularLatent.Clone(),
			EnhancementType = r.EnhancementType,
			Analytical = r.Analytical == null ? null : r.Analytical.Clone()
		};
	}

	static NeuMatExCompileResult ResolveSidecar(NeuMatExThreeNetBackend frozen, out NeuMatExThreeNetBackend portable) {
		portable = null;
		string json;
		try {
			json = NeuMatExThreeNetSidecar.Write(frozen);
		} catch (Exception e) {
			return Fail("Path A MUST write a three-net sidecar before bake (R205): " + e.Message);
		}
		NeuMatExThreeNetSidecarResult load = NeuMatExThreeNetSidecar.Load(json, frozen.LayoutName);
		if (!load.Ok) return Fail("Path A MUST resolve three-net sidecar before bake (R205): " + load.Error);
		portable = load.Decoder;
		return new NeuMatExCompileResult { Ok = true };
	}

	static NeuMatExCompileResult Fail(string error) => new NeuMatExCompileResult { Ok = false, Error = error };
}

}
