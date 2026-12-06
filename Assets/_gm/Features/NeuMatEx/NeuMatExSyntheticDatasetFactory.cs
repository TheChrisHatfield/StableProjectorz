using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV T4 - tiny own-basis synthetic set (R29, R117, R180–R190, R202).
//
// Fidelity labels (R9 / R65):
//  - Types 0–5 on named known geo/cams/lights: adaptation scene; not a PNG dump (US2 Independent Test).
//  - Enhancement draws: paper-specified experiment ranges (R180–R185) labeled as TRM enhancement-experiment
//    settings, not universal-MLP Table 1 (R173) and not a paper decoder.
//  - Masks: procedural/constant substitutes (R202). Seven dust PNGs and three coat textures are UNRESOLVED.
//  - metal_pool=random_color_only: adaptation (R187 / R201); common-metal list not invented.
//  - license=unknown_synthetic_own_basis (R202). Yu/LMRM weights absent → own-basis (R117), never paper labels.
//  - decoder_layout must match hash_scope BEFORE decoder_id is hashed (R202 / R205).

namespace spz.NeuMatEx {

public static class NeuMatExDecoderLayout {
	public const string MvpEvalOnly = "mvp_eval_only";
	public const string A4Extract = "a4_extract";
	public const string Table5TrmBasis = "table5_trm_basis";
	/// <summary>T5 reduced image→triplane (R47.3). Not D_neu A.4 / Table 5 and not Wan 1.3B (R5).</summary>
	public const string MvpLmrm = "mvp_lmrm";

	public static string HashScopeFor(string decoderLayout) {
		if (decoderLayout == MvpEvalOnly) return NeuMatExDecoderGuard.HashScopeEvalOnly;
		if (decoderLayout == A4Extract) return NeuMatExDecoderGuard.HashScopeA4ThreeNet;
		if (decoderLayout == Table5TrmBasis) return NeuMatExDecoderGuard.HashScopeTable5ThreeNet;
		if (decoderLayout == MvpLmrm) return NeuMatExDecoderGuard.HashScopeMvpLmrm;
		throw new ArgumentException("Unknown decoder_layout '" + decoderLayout + "' (R202).");
	}

	public static void RequireLayoutMatchesScope(string decoderLayout, string hashScope) {
		if (string.IsNullOrWhiteSpace(decoderLayout))
			throw new ArgumentException("decoder_layout must be named before hashing (R202/R205).");
		string expected = HashScopeFor(decoderLayout);
		if (hashScope != expected)
			throw new ArgumentException(
				"hash_scope '" + hashScope + "' does not match decoder_layout '" + decoderLayout +
				"' (expected " + expected + ") (R202/R205). Refusing to hash.");
	}
}

public sealed class NeuMatExDatasetRow {
	public int EnhancementType;
	public NeuMatExMaterialPackage Package;
	public JObject Provenance;
}

public sealed class NeuMatExDatasetManifest {
	public string DatasetName;
	public string License;
	public string DecoderLayout;
	public string HashScope;
	public bool YuWeightsPresent;
	public bool ClaimsPaperDecoder;
	public string Geometry;
	public string[] Cameras;
	public string[] Lights;
	public string LightingProbeId;
	public readonly List<NeuMatExDatasetRow> Rows = new List<NeuMatExDatasetRow>();
}

public static class NeuMatExSyntheticDatasetFactory {
	public const string DatasetName = "neumatex.own_basis.known_geo.v0";
	public const string License = "unknown_synthetic_own_basis";
	public const string Geometry = "unit_sphere";
	public const string LightingProbeId = "synthetic_known_light_v0";
	public static readonly string[] Cameras = { "cam_front", "cam_oblique" };
	public static readonly string[] Lights = { "dir_key", "dir_fill" };
	public const string Masks = "procedural_or_constant";
	public const string MetalPool = "random_color_only";
	public const string YuCheckpointFileName = "yu_eval.safetensors";

	/// <summary>v1: Yu weights are absent unless this file exists. Missing MUST NOT skip the job (R117).</summary>
	public static bool YuWeightsPresent(string searchDirectory) {
		if (string.IsNullOrEmpty(searchDirectory)) return false;
		return File.Exists(Path.Combine(searchDirectory, YuCheckpointFileName));
	}

	public static NeuMatExDatasetManifest Build(
		int seed,
		string decoderLayout = NeuMatExDecoderLayout.MvpEvalOnly,
		string hashScope = null,
		string yuSearchDirectory = null) {
		if (hashScope == null)
			hashScope = NeuMatExDecoderLayout.HashScopeFor(decoderLayout);
		NeuMatExDecoderLayout.RequireLayoutMatchesScope(decoderLayout, hashScope);

		bool yu = YuWeightsPresent(yuSearchDirectory);
		if (yu)
			throw new InvalidOperationException("Yu checkpoint present is out of this T4 own-basis path (R117).");
		if (decoderLayout != NeuMatExDecoderLayout.MvpEvalOnly)
			throw new ArgumentException("T4 own-basis uses mvp_eval_only until three-net train exists (R117/R203).");

		var rng = new SplitMix32((uint)seed);
		var decoder = new NeuMatExEvalDecoder(seed);
		if (decoder.HashScope != hashScope)
			throw new InvalidOperationException("Stub decoder hash_scope drifted before hashing (R205).");

		var manifest = new NeuMatExDatasetManifest {
			DatasetName = DatasetName,
			License = License,
			DecoderLayout = decoderLayout,
			HashScope = hashScope,
			YuWeightsPresent = false,
			ClaimsPaperDecoder = false,
			Geometry = Geometry,
			Cameras = (string[])Cameras.Clone(),
			Lights = (string[])Lights.Clone(),
			LightingProbeId = LightingProbeId
		};

		for (int type = 0; type < NeuMatExEnhancementRegistry.TypeCount; type++) {
			NeuMatExCompileResult compiled = CompileTypeWithRetries(type, rng, decoder);
			if (!compiled.Ok)
				throw new InvalidOperationException("Factory compile failed for type " + type + ": " + compiled.Error);
			manifest.Rows.Add(new NeuMatExDatasetRow {
				EnhancementType = type,
				Package = compiled.Package,
				Provenance = ProvenanceFor(type, compiled.Package, decoderLayout, hashScope)
			});
		}
		return manifest;
	}

	public static string SerializeManifest(NeuMatExDatasetManifest m) {
		if (m == null) throw new ArgumentNullException(nameof(m));
		var rows = new JArray();
		foreach (NeuMatExDatasetRow row in m.Rows) {
			rows.Add(new JObject {
				["enhancement_type"] = row.EnhancementType,
				["package"] = JObject.Parse(NeuMatExCompiler.Serialize(row.Package)),
				["provenance"] = row.Provenance
			});
		}
		var json = new JObject {
			["dataset_name"] = m.DatasetName,
			["license"] = m.License,
			["decoder_layout"] = m.DecoderLayout,
			["hash_scope"] = m.HashScope,
			["yu_weights_present"] = m.YuWeightsPresent,
			["claims_paper_decoder"] = m.ClaimsPaperDecoder,
			["geometry"] = m.Geometry,
			["cameras"] = new JArray(m.Cameras),
			["lights"] = new JArray(m.Lights),
			["lighting_probe_id"] = m.LightingProbeId,
			["split"] = "train",
			["fidelity"] = "adaptation: TRM enhancement-experiment draws (R180–R185); not a paper decoder (R117)",
			["rows"] = rows
		};
		return json.ToString(Newtonsoft.Json.Formatting.Indented);
	}

	static NeuMatExCompileResult CompileTypeWithRetries(int type, SplitMix32 rng, NeuMatExEvalDecoder decoder) {
		NeuMatExCompileResult last = null;
		for (int attempt = 0; attempt < 6; attempt++) {
			var req = SampleRequest(type, rng, albedoScale: Math.Pow(0.85, attempt));
			last = NeuMatExCompiler.Compile(req, decoder);
			if (last.Ok) return last;
		}
		return last;
	}

	static NeuMatExCompileRequest SampleRequest(int type, SplitMix32 rng, double albedoScale) {
		double r = rng.NextOpen01() * 0.8 + 0.1;
		// Types 4–5 dielectric-only (R2). Others: 30% conductor-dominant / 70% dielectric (R187).
		// Do NOT map R180 m_ch onto metalness: m_ch is core/haze mix, not m_dc.
		double metal = 0.0;
		if (type < 4 && rng.NextOpen01() < 0.30)
			metal = 1.0;
		double lo = metal > 0.5 ? 0.04 : (type == 0 ? 0.06 : 0.10);
		double span = metal > 0.5 ? 0.06 : 0.10;
		var baseColor = new NeuMatExVec3(
			Clamp01((lo + rng.NextOpen01() * span) * albedoScale),
			Clamp01((lo + rng.NextOpen01() * span) * albedoScale),
			Clamp01((lo + rng.NextOpen01() * span) * albedoScale));

		var p = new NeuMatExAnalyticalParams {
			BaseColor = baseColor,
			Roughness = r,
			Metalness = metal,
			P = 2.8 + rng.NextOpen01() * 0.4,
			S = 1.2 + rng.NextOpen01() * 0.4,
			Q = 1.4 + rng.NextOpen01() * 0.2,
			DielectricIor = Math.Max(1.05, rng.NextGaussian(1.5, 0.2)),
			CoatRoughness = 0.005,
			CoatIor = Math.Max(1.05, rng.NextGaussian(1.5, 0.08)),
			SheenRoughness = Math.Max(0.05, Math.Min(1.0, rng.NextOpen01())),
			LobeWeights = new double[] { 1, 1, 1, 1, 1, 1, 1, 1 }
		};

		ApplyDecoratorWeights(type, p, rng);

		var latent = new double[6];
		for (int i = 0; i < 6; i++) latent[i] = rng.NextOpen01() * 0.2 - 0.1;

		return new NeuMatExCompileRequest {
			BaseColor = baseColor,
			Normal = new NeuMatExVec3(0.0, 0.0, 1.0),
			SpecularLatent = latent,
			EnhancementType = type,
			Analytical = p
		};
	}

	static void ApplyDecoratorWeights(int type, NeuMatExAnalyticalParams p, SplitMix32 rng) {
		p.LobeWeights[(int)NeuMatExLobe.Sheen] = 0.0;
		p.LobeWeights[(int)NeuMatExLobe.Coat] = 0.0;
		p.LobeWeights[(int)NeuMatExLobe.InnerScatter] = 0.0;
		p.LobeWeights[(int)NeuMatExLobe.Subscatter] = 0.0;

		bool dust = type == 1 || type == 3 || type == 4 || type == 5;
		bool coat = type == 2 || type == 3 || type == 5;
		bool scatter = type == 4 || type == 5;

		if (dust) {
			if (type == 4 || type == 5)
				p.LobeWeights[(int)NeuMatExLobe.Sheen] = 0.5 + rng.NextOpen01() * 0.5; // R184 w_dust
			else {
				double ny = 1.0; // unit_sphere top pole as the named known-geo sample (procedural, R202)
				p.LobeWeights[(int)NeuMatExLobe.Sheen] = Math.Max(0.0, ny);
			}
		}
		if (coat)
			p.LobeWeights[(int)NeuMatExLobe.Coat] = rng.NextOpen01() < 0.70 ? 1.0 : 0.0; // R183 70% constant
		if (scatter) {
			p.LobeWeights[(int)NeuMatExLobe.InnerScatter] = 0.5 + rng.NextOpen01() * 0.5;
			p.LobeWeights[(int)NeuMatExLobe.Subscatter] = 1.0;
		}
	}

	static JObject ProvenanceFor(int type, NeuMatExMaterialPackage pkg, string layout, string scope) {
		return new JObject {
			["source_dataset"] = DatasetName,
			["license"] = License,
			// Loop 32 (b9): the license is literally "unknown_synthetic_own_basis", so it is unresolved. The flag was false,
			// which marks the license as settled for any consumer that reads it.
			["license_unresolved"] = true,
			["split"] = "train",
			["enhancement_type"] = type,
			["lighting_probe_id"] = LightingProbeId,
			["decoder_id"] = pkg.DecoderId,
			["decoder_layout"] = layout,
			["hash_scope"] = scope,
			["masks"] = Masks,
			["metal_pool"] = MetalPool,
			["geometry"] = Geometry,
			["cameras"] = new JArray(Cameras),
			["lights"] = new JArray(Lights),
			["yu_weights"] = "absent",
			["paper_decoder"] = false,
			["fidelity"] = "TRM enhancement-experiment settings (R180–R185); adaptation vs paper decoder (R117)"
		};
	}

	static double Clamp01(double v) {
		if (v < 0.0) return 0.0;
		if (v > 1.0) return 1.0;
		return v;
	}

	sealed class SplitMix32 {
		uint state;
		public SplitMix32(uint seed) { state = seed == 0 ? 0xA341316Cu : seed; }

		uint NextU32() {
			state += 0x9E3779B9u;
			uint z = state;
			z = (z ^ (z >> 16)) * 0x85EBCA6Bu;
			z = (z ^ (z >> 13)) * 0xC2B2AE35u;
			return z ^ (z >> 16);
		}

		public double NextOpen01() {
			return (NextU32() >> 8) * (1.0 / 16777216.0);
		}

		public double NextGaussian(double mean, double std) {
			double u1 = Math.Max(1e-12, NextOpen01());
			double u2 = NextOpen01();
			double n = Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
			return mean + std * n;
		}
	}
}

}
