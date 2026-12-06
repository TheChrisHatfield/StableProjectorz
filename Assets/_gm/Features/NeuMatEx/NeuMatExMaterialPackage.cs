using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

// NeuMatEx_REV T3 - compiled material package, compiler, serialize/reload (spec R15, R19, R20, R33, R56, R112).
//
// Fidelity labels (R9 / R65):
//  - Package fields base_color, normal (passthrough), specular_latent (two RGB maps), decoder_id, latent_space_id:
//    paper-specified contract (R15, R32, R33, R51). Fields are adaptation-encoded as JSON for this slice; the byte
//    layout, mip policy and color-space tags are UNRESOLVED (R15) and this is the slice's adaptation.
//  - coord_frame = "tangent_local_z_up": adaptation (R16 requires ONE named convention per package).
//  - profile = "mvp": R46 profile label (this is NOT the paper profile).
//  - specular_latent is a PLACEHOLDER payload, not an encoder fit. R55 says shipping encoder output is a fail, and R20
//    requires a frozen-decoder latent fit that is NOT implemented in this slice. Relight therefore uses the analytical
//    parameters stored alongside (adaptation, R7 "analytical or neural backend"). The neural decoder is not used.
//  - Compile gate: unit-environment furnace on the analytical composite (R56). Tolerance is an adaptation for
//    quadrature error. After T1b the composite uses S.5–S.6 analytical layering (R171); T_neu (R52) remains deferred.
//  - Load gate: latent_space_id must equal decoder_id (R19), decoder_id must be a usable content id (R51), and the
//    package must match the loading decoder (R1 / R91). Any mismatch fails closed.

namespace spz.NeuMatEx {

public sealed class NeuMatExMaterialPackage {
	public const string SchemaId = "neumatex.material.slice.v0";
	public const string LatentLayout = "two_rgb_v0";
	public const string CoordFrame = "tangent_local_z_up";
	public const string Profile = "mvp";
	public const string SliceProvenance =
		"t3-slice: synthetic; specular_latent is a placeholder (R55, not an encoder fit); render uses analytical params (R7)";

	public string DecoderId;
	public string LatentSpaceId;
	public NeuMatExVec3 BaseColor;
	public NeuMatExVec3 Normal;
	/// <summary>Six values: map A (l0..2) then map B (l3..5). R33.</summary>
	public double[] SpecularLatent;
	public int EnhancementType;
	public NeuMatExAnalyticalParams Analytical;
	public string Provenance;
	/// <summary>R205: bytes hashed into decoder_id. Missing on slice.v0 ⇒ eval_only.</summary>
	public string HashScope;
	/// <summary>Optional T2 stub seed so another process can rebuild eval-only weights (R205).</summary>
	public int? EvalSeed;
	/// <summary>R202: a4_extract / table5_trm_basis / mvp_eval_only. Path A persist.</summary>
	public string DecoderLayout;
	/// <summary>Path A opt steps actually run (mvp adaptation if not 100000).</summary>
	public int? BakeSteps;
	/// <summary>R46 profile persisted for path_c Generate (default serialize mvp).</summary>
	public string JobProfile;
	/// <summary>R205 pointer only. Three-net bytes live in neumatex.weights.three_net.v0, never in slice.v0.</summary>
	public string WeightsSidecarSchema;
}

public sealed class NeuMatExCompileRequest {
	public NeuMatExVec3 BaseColor;
	public NeuMatExVec3 Normal = new NeuMatExVec3(0.0, 0.0, 1.0);
	public double[] SpecularLatent = new double[NeuMatExLatentBuffer.Channels];
	public int EnhancementType;
	public NeuMatExAnalyticalParams Analytical;
}

public sealed class NeuMatExCompileResult {
	public bool Ok;
	public string Error = string.Empty;
	public NeuMatExMaterialPackage Package;
	public double FurnaceMaxAlbedo;
	public string ThreeNetSidecarJson;
}

public static class NeuMatExCompiler {
	public const double FurnaceTolerance = 0.02;             // adaptation: quadrature tolerance (R56)
	public const int FurnaceNTheta = 128;                    // adaptation: quadrature resolution
	public const int FurnaceNPhi = 256;
	static readonly double[] FurnaceThetaDeg = { 0.0, 30.0, 60.0, 80.0, 85.0 };

	/// <summary>Compile is the only writer of packages (R20). On any failure no package is returned (R112).</summary>
	public static NeuMatExCompileResult Compile(NeuMatExCompileRequest request, NeuMatExEvalDecoder decoder) {
		if (request == null) throw new ArgumentNullException(nameof(request));
		if (decoder == null) throw new ArgumentNullException(nameof(decoder));

		try {
			NeuMatExDecoderGuard.RequireUsableId(decoder.DecoderId);
		} catch (ArgumentException e) {
			return Fail(e.Message);
		}

		if (request.SpecularLatent == null || request.SpecularLatent.Length != NeuMatExLatentBuffer.Channels)
			return Fail("specular_latent must hold 6 values (two RGB maps, R33).");
		// Loop 16 fix: a NaN or Inf latent passed Compile and round-tripped through Deserialize. Reject it at the gate.
		foreach (double v in request.SpecularLatent) {
			if (!double.IsFinite(v)) return Fail("specular_latent must be finite (R33).");
		}
		if (!request.Normal.IsFinite || request.Normal.Length <= 0.0)
			return Fail("normal must be finite and nonzero (R32 passthrough).");
		if (!request.BaseColor.IsFinite)
			return Fail("base_color must be finite.");

		if (request.Analytical == null)
			return Fail("analytical parameters are required (slice render source, R7).");

		// Parameters are cloned so later caller edits cannot change the compiled package.
		var analytical = request.Analytical.Clone();
		analytical.BaseColor = request.BaseColor;

		NeuMatExAnalyticalMaterial material;
		try {
			material = new NeuMatExAnalyticalMaterial(request.EnhancementType, analytical);
		} catch (ArgumentException e) {
			return Fail("analytical parameters rejected: " + e.Message);
		}

		double furnaceMax = 0.0;
		foreach (double deg in FurnaceThetaDeg) {
			double t = deg * Math.PI / 180.0;
			var wo = new NeuMatExVec3(Math.Sin(t), 0.0, Math.Cos(t));
			NeuMatExVec3 a = material.CompositeAlbedo(wo, FurnaceNTheta, FurnaceNPhi);
			furnaceMax = Math.Max(furnaceMax, a.MaxComponent);
		}
		if (furnaceMax > 1.0 + FurnaceTolerance) {
			return new NeuMatExCompileResult {
				Ok = false,
				FurnaceMaxAlbedo = furnaceMax,
				Error = $"white-furnace gate failed: composite albedo {furnaceMax:F4} > 1 (R56). " +
				        "Package not written; S.5–S.6 analytical layering (R171) still exceeded the unit furnace (not R52 T_neu)."
			};
		}

		var package = new NeuMatExMaterialPackage {
			DecoderId = decoder.DecoderId,
			LatentSpaceId = decoder.DecoderId,
			BaseColor = request.BaseColor,
			Normal = request.Normal,
			SpecularLatent = (double[])request.SpecularLatent.Clone(),
			EnhancementType = request.EnhancementType,
			Analytical = analytical,
			Provenance = NeuMatExMaterialPackage.SliceProvenance,
			HashScope = decoder.HashScope,
			EvalSeed = decoder.Seed
		};
		return new NeuMatExCompileResult { Ok = true, Package = package, FurnaceMaxAlbedo = furnaceMax };
	}

	static NeuMatExCompileResult Fail(string error) => new NeuMatExCompileResult { Ok = false, Error = error };

	public static string Serialize(NeuMatExMaterialPackage pkg) {
		if (pkg == null) throw new ArgumentNullException(nameof(pkg));
		var latent = new JArray();
		foreach (double v in pkg.SpecularLatent) latent.Add(v);
		var weights = new JArray();
		foreach (double v in pkg.Analytical.LobeWeights) weights.Add(v);

		var json = new JObject {
			["schema"] = NeuMatExMaterialPackage.SchemaId,
			["profile"] = string.IsNullOrEmpty(pkg.JobProfile)
				? NeuMatExMaterialPackage.Profile
				: pkg.JobProfile,
			["decoder_id"] = pkg.DecoderId,
			["latent_space_id"] = pkg.LatentSpaceId,
			["latent_layout"] = NeuMatExMaterialPackage.LatentLayout,
			["coord_frame"] = NeuMatExMaterialPackage.CoordFrame,
			["hash_scope"] = string.IsNullOrEmpty(pkg.HashScope)
				? NeuMatExDecoderGuard.HashScopeEvalOnly
				: pkg.HashScope,
			["provenance"] = pkg.Provenance,
			["enhancement_type"] = pkg.EnhancementType,
			["base_color"] = Vec(pkg.BaseColor),
			["normal"] = Vec(pkg.Normal),
			["specular_latent"] = latent,
			["analytical"] = new JObject {
				["roughness"] = pkg.Analytical.Roughness,
				["metalness"] = pkg.Analytical.Metalness,
				["p"] = pkg.Analytical.P,
				["q"] = pkg.Analytical.Q,
				["s"] = pkg.Analytical.S,
				["dielectric_ior"] = pkg.Analytical.DielectricIor,
				["conductor_eta"] = Vec(pkg.Analytical.ConductorEta),
				["conductor_k"] = Vec(pkg.Analytical.ConductorK),
				["sheen_roughness"] = pkg.Analytical.SheenRoughness,
				["coat_roughness"] = pkg.Analytical.CoatRoughness,
				["coat_ior"] = pkg.Analytical.CoatIor,
				["lobe_weights"] = weights
			}
		};
		string scope = (string)json["hash_scope"];
		if (scope == NeuMatExDecoderGuard.HashScopeEvalOnly && pkg.EvalSeed.HasValue)
			json["eval_seed"] = pkg.EvalSeed.Value;
		if (!string.IsNullOrEmpty(pkg.DecoderLayout))
			json["decoder_layout"] = pkg.DecoderLayout;
		if (pkg.BakeSteps.HasValue)
			json["bake_steps"] = pkg.BakeSteps.Value;
		if (NeuMatExDecoderGuard.IsThreeNetScope(scope) &&
		    string.IsNullOrEmpty(pkg.WeightsSidecarSchema))
			throw new ArgumentException(
				"three-net slice.v0 MUST point at " + NeuMatExThreeNetSidecar.SchemaId +
				" (R205). Eval bytes are not in slice.v0.");
		if (!string.IsNullOrEmpty(pkg.WeightsSidecarSchema))
			json["weights_sidecar_schema"] = pkg.WeightsSidecarSchema;
		return json.ToString(Newtonsoft.Json.Formatting.Indented);
	}

	/// <summary>
	/// Reload a package. Fails closed on schema, empty/"latest" ids (R51), latent_space_id != decoder_id (R19),
	/// and any decoder_id that differs from the loading decoder (R1 / R91).
	/// </summary>
	public static NeuMatExMaterialPackage Deserialize(string text, INeuMatExBoundDecoder decoder) =>
		Deserialize(text, decoder, fullLoad: false);

	/// <summary>T3b/T7 full load (R201/R205). T3 slice Deserialize stays the default.</summary>
	public static NeuMatExMaterialPackage DeserializeFull(string text, INeuMatExBoundDecoder decoder) =>
		Deserialize(text, decoder, fullLoad: true);

	public static NeuMatExMaterialPackage Deserialize(string text, INeuMatExBoundDecoder decoder, bool fullLoad) {
		if (decoder == null) throw new ArgumentNullException(nameof(decoder));
		JObject j = JObject.Parse(text);

		string schema = (string)j["schema"];
		if (schema != NeuMatExMaterialPackage.SchemaId)
			throw new ArgumentException($"Unknown package schema '{schema}'.");

		string decoderId = (string)j["decoder_id"];
		string latentSpaceId = (string)j["latent_space_id"];
		if (fullLoad) {
			NeuMatExDecoderGuard.RequireSha256ContentId(decoderId);
			NeuMatExDecoderGuard.RequireSha256ContentId(latentSpaceId);
		} else {
			NeuMatExDecoderGuard.RequireUsableId(decoderId);
			NeuMatExDecoderGuard.RequireUsableId(latentSpaceId);
		}
		NeuMatExDecoderGuard.RequireSameId(decoderId, latentSpaceId, "Package load (latent_space_id vs decoder_id, R19)");
		NeuMatExDecoderGuard.RequireSameId(decoder.DecoderId, decoderId, "Package load (loading decoder, R1/R91)");

		if ((string)j["latent_layout"] != NeuMatExMaterialPackage.LatentLayout)
			throw new ArgumentException("Unsupported latent_layout (R33).");

		double[] latent = ReadDoubles(j["specular_latent"]);
		if (latent.Length != NeuMatExLatentBuffer.Channels)
			throw new ArgumentException("specular_latent must hold 6 values.");
		// Loop 16 fix: Compile refuses a non-finite latent, so a load must refuse it too.
		foreach (double v in latent) {
			if (!double.IsFinite(v)) throw new ArgumentException("specular_latent must be finite (R33).");
		}
		// Loop 16 fix: the normal gate matches Compile (finite and nonzero, R32).
		NeuMatExVec3 normal = ReadVec(j["normal"]);
		if (!normal.IsFinite || normal.Length <= 0.0)
			throw new ArgumentException("normal must be finite and nonzero (R32).");

		JObject a = (JObject)j["analytical"];
		NeuMatExVec3 baseColor = ReadVec(j["base_color"]);
		var analytical = new NeuMatExAnalyticalParams {
			BaseColor = baseColor,
			Roughness = (double)a["roughness"],
			Metalness = (double)a["metalness"],
			P = (double)a["p"],
			Q = (double)a["q"],
			S = (double)a["s"],
			DielectricIor = (double)a["dielectric_ior"],
			ConductorEta = ReadVec(a["conductor_eta"]),
			ConductorK = ReadVec(a["conductor_k"]),
			SheenRoughness = (double)a["sheen_roughness"],
			CoatRoughness = (double)a["coat_roughness"],
			CoatIor = (double)a["coat_ior"],
			LobeWeights = ReadDoubles(a["lobe_weights"])
		};

		int type = (int)j["enhancement_type"];
		string hashScope = ((string)j["hash_scope"] ?? "").Trim();
		if (string.IsNullOrEmpty(hashScope))
			hashScope = NeuMatExDecoderGuard.HashScopeEvalOnly;
		string profile = j["profile"] == null || j["profile"].Type == JTokenType.Null
			? null
			: ((string)j["profile"] ?? "").Trim();
		if (string.IsNullOrEmpty(profile))
			profile = null;

		if (fullLoad) {
			string coord = (string)j["coord_frame"];
			if (coord != NeuMatExMaterialPackage.CoordFrame)
				throw new ArgumentException("coord_frame mismatch (R16/R205). Full load must fail.");
			if (NeuMatExDecoderGuard.IsThreeNetScope(hashScope) && profile == null)
				throw new ArgumentException("profile is required when hash_scope is a three-net (R201).");
			if (hashScope == NeuMatExDecoderGuard.HashScopeEvalOnly &&
			    string.Equals(profile, "paper", StringComparison.Ordinal))
				throw new ArgumentException("profile=paper must not load on eval_only (R201/R202).");
			if (hashScope != decoder.HashScope)
				throw new NeuMatExDecoderMismatchException(
					$"hash_scope '{hashScope}' does not match decoder '{decoder.HashScope}' (R205).");
		}

		int? evalSeed = null;
		if (j["eval_seed"] != null && j["eval_seed"].Type != JTokenType.Null)
			evalSeed = (int)j["eval_seed"];

		int? bakeSteps = null;
		if (j["bake_steps"] != null && j["bake_steps"].Type != JTokenType.Null)
			bakeSteps = (int)j["bake_steps"];
		string decoderLayout = (string)j["decoder_layout"];
		string weightsSidecar = (string)j["weights_sidecar_schema"];
		if (fullLoad && NeuMatExDecoderGuard.IsThreeNetScope(hashScope)) {
			if (string.IsNullOrEmpty(weightsSidecar))
				throw new ArgumentException(
					"full load of a three-net package requires weights_sidecar_schema (R205). slice.v0 has no eval bytes.");
			if (weightsSidecar != NeuMatExThreeNetSidecar.SchemaId)
				throw new ArgumentException(
					"weights_sidecar_schema must be " + NeuMatExThreeNetSidecar.SchemaId + " (R205).");
		}

		var package = new NeuMatExMaterialPackage {
			DecoderId = decoderId,
			LatentSpaceId = latentSpaceId,
			BaseColor = baseColor,
			Normal = normal,
			SpecularLatent = latent,
			EnhancementType = type,
			Analytical = analytical,
			Provenance = (string)j["provenance"],
			HashScope = hashScope,
			EvalSeed = evalSeed,
			DecoderLayout = decoderLayout,
			BakeSteps = bakeSteps,
			JobProfile = profile,
			WeightsSidecarSchema = weightsSidecar
		};

		// Re-validate through the same path compile uses. Throws on invalid parameters.
		_ = new NeuMatExAnalyticalMaterial(type, analytical);
		return package;
	}

	static JArray Vec(NeuMatExVec3 v) => new JArray(v.X, v.Y, v.Z);

	static NeuMatExVec3 ReadVec(JToken t) {
		double[] d = ReadDoubles(t);
		if (d.Length != 3) throw new ArgumentException("Expected a 3-vector.");
		return new NeuMatExVec3(d[0], d[1], d[2]);
	}

	static double[] ReadDoubles(JToken t) {
		var arr = t as JArray;
		if (arr == null) throw new ArgumentException("Expected a JSON array of numbers.");
		return arr.Select(x => (double)x).ToArray();
	}
}

}
