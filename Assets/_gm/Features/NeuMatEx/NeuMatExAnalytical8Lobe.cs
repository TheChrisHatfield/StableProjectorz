using System;
using System.Collections.Generic;

// NeuMatEx_REV T1 - analytical eight-lobe reference evaluator (spec R2, R43, R92, R93).
//
// Independence (R93): pure C#. No UnityEngine, no Wan, no LMRM, no neural backend types.
//
// Fidelity labels (R9 / R65):
//  - GGX D and Smith-separable G1 (Walter et al. 2007): paper-specified (spec R43; TRM intro + sec. 3).
//  - Core/haze roughness form alpha_core = r^p, alpha_haze = s * r^q with p>2, q<2, s>1: paper-specified form
//    (spec R2; TRM eq. 1, sec. 3.2). The VALUES of p, q, s are adaptation defaults; the tables are UNRESOLVED (R64).
//  - Enhancement type -> lobe enable table: adaptation (cartridge-transcribed registry, spec R92; TRM Fig. 4-5 sec. 3.2
//    is the pointer, figure not re-read in this slice). Types 4-5 dielectric lock: paper-specified (R2, R92).
//  - Conductor branch: complex Fresnel from an explicit (eta, k) pair: equivalent. The Gulbrandsen base-color -> IOR
//    mapping (R42) is NOT implemented here; eta/k are caller inputs (adaptation placeholders by default).
//  - Dielectric Fresnel: standard unpolarized Fresnel; dielectric IOR is an adaptation default (R42: range unresolved).
//  - Sheen (dust / fuzz configurations of one lobe): Charlie sheen (Estevez & Kulla 2017) with alpha = SheenRoughness.
//    adaptation: TRM fuzz lobe tables unresolved (R44, R64). Not Kulla-Conty and not claimed as TRM fuzz.
//  - Coat / dust layering: supplement S.5–S.6 (R171). Coat GGX plus (1-w_clear A_clear) f_base; dust sheen
//    plus (1-w_dust A_dust) f_clear. w_clear is binary (R176). paper-specified. No Weidlich parity.
//  - Inner scatter and subcutaneous scatter: UNRESOLVED stubs that contribute zero (no source math, R64). They are
//    reported as stubs by StatusOf so they cannot be counted as implemented.
//  - Spatial masks (R31) and microscale (R126) are NOT part of this evaluator.

namespace spz.NeuMatEx {

/// <summary>Minimal 3-vector for the pure analytical core (double precision).</summary>
public struct NeuMatExVec3 {
	public readonly double X;
	public readonly double Y;
	public readonly double Z;

	public NeuMatExVec3(double x, double y, double z) {
		X = x;
		Y = y;
		Z = z;
	}

	public static NeuMatExVec3 Zero => new NeuMatExVec3(0.0, 0.0, 0.0);

	public static NeuMatExVec3 operator +(NeuMatExVec3 a, NeuMatExVec3 b) => new NeuMatExVec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
	public static NeuMatExVec3 operator -(NeuMatExVec3 a, NeuMatExVec3 b) => new NeuMatExVec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
	public static NeuMatExVec3 operator *(NeuMatExVec3 a, double s) => new NeuMatExVec3(a.X * s, a.Y * s, a.Z * s);
	public static NeuMatExVec3 operator *(double s, NeuMatExVec3 a) => new NeuMatExVec3(a.X * s, a.Y * s, a.Z * s);
	public static NeuMatExVec3 operator /(NeuMatExVec3 a, double s) => new NeuMatExVec3(a.X / s, a.Y / s, a.Z / s);

	public static NeuMatExVec3 One => new NeuMatExVec3(1.0, 1.0, 1.0);

	public static NeuMatExVec3 Mul(NeuMatExVec3 a, NeuMatExVec3 b) => new NeuMatExVec3(a.X * b.X, a.Y * b.Y, a.Z * b.Z);

	public NeuMatExVec3 Clamp01() => new NeuMatExVec3(Clamp01(X), Clamp01(Y), Clamp01(Z));

	static double Clamp01(double v) {
		if (v < 0.0) return 0.0;
		if (v > 1.0) return 1.0;
		return v;
	}

	public double Dot(NeuMatExVec3 o) => X * o.X + Y * o.Y + Z * o.Z;

	public double Length => Math.Sqrt(Dot(this));

	public NeuMatExVec3 Normalize() {
		double l = Length;
		return l > 0.0 ? this / l : this;
	}

	public double MaxComponent => Math.Max(X, Math.Max(Y, Z));

	public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);

	public override string ToString() => string.Format(System.Globalization.CultureInfo.InvariantCulture, "({0:G6}, {1:G6}, {2:G6})", X, Y, Z);
}

/// <summary>The eight lobes of the analytical reference (spec R2 / TRM sec. 3.1). Lambertian diffuse is separate.</summary>
public enum NeuMatExLobe {
	DielectricCore = 0,
	DielectricHaze = 1,
	ConductorCore = 2,
	ConductorHaze = 3,
	Sheen = 4,          // dust or fuzz configuration of the same sheen lobe (cartridge registry)
	Coat = 5,           // clearcoat slot (S.5, R171 / R176)
	InnerScatter = 6,   // UNRESOLVED stub (R64)
	Subscatter = 7      // UNRESOLVED stub (R64)
}

public enum NeuMatExLobeStatus {
	Implemented,
	AdaptationStub,
	UnresolvedStub
}

public enum NeuMatExSheenConfig {
	None,
	Dust,
	Fuzz
}

/// <summary>Enhancement type registry (spec R92; type table adaptation, see file header).</summary>
public static class NeuMatExEnhancementRegistry {
	public const int TypeCount = 6;

	static readonly NeuMatExLobe[] BaseLobes = {
		NeuMatExLobe.DielectricCore,
		NeuMatExLobe.DielectricHaze,
		NeuMatExLobe.ConductorCore,
		NeuMatExLobe.ConductorHaze
	};

	public static void ValidateType(int enhancementType) {
		if (enhancementType < 0 || enhancementType >= TypeCount)
			throw new ArgumentOutOfRangeException(nameof(enhancementType),
				enhancementType, "Enhancement type must be 0..5 (spec R92).");
	}

	/// <summary>Lobes enabled by a type BEFORE the dielectric lock. Type 0 = core + haze on all materials (R2).</summary>
	public static IReadOnlyList<NeuMatExLobe> LobesForType(int enhancementType) {
		ValidateType(enhancementType);
		var list = new List<NeuMatExLobe>(BaseLobes);
		switch (enhancementType) {
			case 0:
				break;
			case 1:
				list.Add(NeuMatExLobe.Sheen);
				break;
			case 2:
				list.Add(NeuMatExLobe.Coat);
				break;
			case 3:
				list.Add(NeuMatExLobe.Sheen);
				list.Add(NeuMatExLobe.Coat);
				break;
			case 4:
				list.Add(NeuMatExLobe.Sheen);
				list.Add(NeuMatExLobe.InnerScatter);
				list.Add(NeuMatExLobe.Subscatter);
				break;
			case 5:
				list.Add(NeuMatExLobe.Coat);
				list.Add(NeuMatExLobe.Sheen);
				list.Add(NeuMatExLobe.InnerScatter);
				list.Add(NeuMatExLobe.Subscatter);
				break;
		}
		return list;
	}

	public static NeuMatExSheenConfig SheenConfigForType(int enhancementType) {
		ValidateType(enhancementType);
		switch (enhancementType) {
			case 1:
			case 3:
				return NeuMatExSheenConfig.Dust;
			case 4:
			case 5:
				return NeuMatExSheenConfig.Fuzz;
			default:
				return NeuMatExSheenConfig.None;
		}
	}

	/// <summary>Types 4 and 5 are dielectric-only (spec R2, R92).</summary>
	public static bool IsDielectricOnly(int enhancementType) {
		ValidateType(enhancementType);
		return enhancementType == 4 || enhancementType == 5;
	}

	public static bool IsConductorLobe(NeuMatExLobe lobe) =>
		lobe == NeuMatExLobe.ConductorCore || lobe == NeuMatExLobe.ConductorHaze;

	public static NeuMatExLobeStatus StatusOf(NeuMatExLobe lobe) {
		switch (lobe) {
			case NeuMatExLobe.InnerScatter:
			case NeuMatExLobe.Subscatter:
				return NeuMatExLobeStatus.UnresolvedStub;
			default:
				return NeuMatExLobeStatus.Implemented;
		}
	}
}

/// <summary>Parameters of the analytical reference. Every non-PBR default is labeled in its comment (R9 / R65).</summary>
public sealed class NeuMatExAnalyticalParams {
	public const int LobeCount = 8;

	// PBR-side inputs.
	public NeuMatExVec3 BaseColor = new NeuMatExVec3(0.8, 0.8, 0.8);   // Lambertian albedo in [0,1] (paper-specified input, R2)
	public double Roughness = 0.4;                                      // PBR roughness r in [0,1]
	public double Metalness = 0.0;                                      // in [0,1]; mixes conductor vs dielectric (R2)

	// Correlated roughness exponents (R2, TRM eq. 1). Form is paper-specified; these VALUES are adaptation defaults.
	public double P = 2.5;   // must be > 2
	public double Q = 1.5;   // must be < 2
	public double S = 1.5;   // must be > 1

	// Dielectric and conductor optics.
	public double DielectricIor = 1.5;                                                      // adaptation (R42: sampled range unresolved)
	public NeuMatExVec3 ConductorEta = new NeuMatExVec3(0.143, 0.374, 1.442);               // adaptation placeholder, not Gulbrandsen (R42)
	public NeuMatExVec3 ConductorK = new NeuMatExVec3(3.983, 2.385, 1.603);                 // adaptation placeholder, not Gulbrandsen (R42)

	// Decorator lobes.
	public double SheenRoughness = 0.5;   // adaptation (R44)
	public double CoatRoughness = 0.1;    // T1 default; paper-profile α_clear is 0.005 (R176) — caller may set it
	public double CoatIor = 1.5;          // independent η_clear (R176); range Table 2

	/// <summary>Per-lobe weight, indexed by <see cref="NeuMatExLobe"/>. Default 1. adaptation for combination.</summary>
	public double[] LobeWeights = { 1, 1, 1, 1, 1, 1, 1, 1 };

	public NeuMatExAnalyticalParams Clone() {
		return new NeuMatExAnalyticalParams {
			BaseColor = BaseColor,
			Roughness = Roughness,
			Metalness = Metalness,
			P = P,
			Q = Q,
			S = S,
			DielectricIor = DielectricIor,
			ConductorEta = ConductorEta,
			ConductorK = ConductorK,
			SheenRoughness = SheenRoughness,
			CoatRoughness = CoatRoughness,
			CoatIor = CoatIor,
			LobeWeights = (double[])LobeWeights.Clone()
		};
	}

	/// <summary>Fail loudly on any parameter that breaks the R2 / R43 contract.</summary>
	public void Validate() {
		if (!IsUnit(Roughness)) throw new ArgumentOutOfRangeException(nameof(Roughness), Roughness, "Roughness must be in [0,1].");
		if (!IsUnit(Metalness)) throw new ArgumentOutOfRangeException(nameof(Metalness), Metalness, "Metalness must be in [0,1].");
		if (!(P > 2.0) || !double.IsFinite(P)) throw new ArgumentOutOfRangeException(nameof(P), P, "R2 requires p > 2.");
		if (!(Q < 2.0) || !double.IsFinite(Q)) throw new ArgumentOutOfRangeException(nameof(Q), Q, "R2 requires q < 2.");
		if (!(S > 1.0) || !double.IsFinite(S)) throw new ArgumentOutOfRangeException(nameof(S), S, "R2 requires s > 1.");
		if (!(DielectricIor > 1.0) || !double.IsFinite(DielectricIor)) throw new ArgumentOutOfRangeException(nameof(DielectricIor), DielectricIor, "Dielectric IOR must be > 1.");
		if (!(CoatIor > 1.0) || !double.IsFinite(CoatIor)) throw new ArgumentOutOfRangeException(nameof(CoatIor), CoatIor, "Coat IOR must be > 1.");
		if (!IsUnit(SheenRoughness) || SheenRoughness == 0.0) throw new ArgumentOutOfRangeException(nameof(SheenRoughness), SheenRoughness, "Sheen roughness must be in (0,1].");
		if (!IsUnit(CoatRoughness)) throw new ArgumentOutOfRangeException(nameof(CoatRoughness), CoatRoughness, "Coat roughness must be in [0,1].");
		if (!IsUnit(BaseColor.X) || !IsUnit(BaseColor.Y) || !IsUnit(BaseColor.Z))
			throw new ArgumentOutOfRangeException(nameof(BaseColor), BaseColor, "Base color (Lambertian albedo) must be in [0,1] per channel.");
		if (!ConductorEta.IsFinite || !ConductorK.IsFinite)
			throw new ArgumentException("Conductor eta/k must be finite.");
		if (ConductorEta.X <= 0 || ConductorEta.Y <= 0 || ConductorEta.Z <= 0 || ConductorK.X < 0 || ConductorK.Y < 0 || ConductorK.Z < 0)
			throw new ArgumentOutOfRangeException(nameof(ConductorEta), "Conductor eta must be > 0 and k >= 0.");
		if (LobeWeights == null || LobeWeights.Length != LobeCount)
			throw new ArgumentException("LobeWeights must have exactly 8 entries (one per lobe).");
		for (int i = 0; i < LobeCount; i++) {
			if (!(LobeWeights[i] >= 0.0) || !double.IsFinite(LobeWeights[i]))
				throw new ArgumentOutOfRangeException(nameof(LobeWeights), LobeWeights[i], "Lobe weights must be finite and >= 0.");
		}
	}

	static bool IsUnit(double v) => v >= 0.0 && v <= 1.0;
}

/// <summary>Fresnel terms. Unpolarized; cosI is the cosine to the normal of the incident side.</summary>
public static class NeuMatExFresnel {
	/// <summary>Dielectric Fresnel, air (n=1) to eta. paper-specified standard form; eta is adaptation.</summary>
	public static double Dielectric(double cosI, double eta) {
		double c = Math.Min(1.0, Math.Abs(cosI));
		double s2 = (1.0 - c * c) / (eta * eta);
		if (s2 >= 1.0) return 1.0;
		double ct = Math.Sqrt(1.0 - s2);
		double rs = (c - eta * ct) / (c + eta * ct);
		double rp = (eta * c - ct) / (eta * c + ct);
		return 0.5 * (rs * rs + rp * rp);
	}

	/// <summary>Conductor Fresnel from complex IOR eta + i k (equivalent form; reduces to Dielectric when k = 0).</summary>
	public static double Conductor(double cosI, double eta, double k) {
		double c = Math.Min(1.0, Math.Abs(cosI));
		var z = new NeuMatExComplex(eta, k);
		var sin2 = new NeuMatExComplex(1.0 - c * c, 0.0);
		var cosT = NeuMatExComplex.One - sin2 / (z * z);
		cosT = cosT.Sqrt();
		var cc = new NeuMatExComplex(c, 0.0);
		var zc = z * c;
		var denomS = cc + z * cosT;
		var denomP = zc + cosT;
		if (denomS.Abs2 < 1e-30 || denomP.Abs2 < 1e-30) return 1.0;
		var rs = (cc - z * cosT) / denomS;
		var rp = (zc - cosT) / denomP;
		return 0.5 * (rs.Abs2 + rp.Abs2);
	}
}

/// <summary>GGX (Walter et al. 2007) and Charlie sheen (Estevez & Kulla 2017) geometry terms. Local frame n = +Z.</summary>
public static class NeuMatExMicrofacet {
	public const double MinAlpha = 1e-3;     // adaptation numeric guard (avoids division by zero at r = 0)
	const double MinCos = 1e-6;              // adaptation numeric guard for grazing

	/// <summary>GGX normal distribution, Walter et al. 2007 (paper-specified form, R43).</summary>
	public static double GgxD(double alpha, double nh) {
		double a2 = alpha * alpha;
		double d = nh * nh * (a2 - 1.0) + 1.0;
		return a2 / (Math.PI * d * d);
	}

	/// <summary>Smith G1 for GGX, Walter et al. 2007.</summary>
	public static double GgxG1(double alpha, double n) {
		double a2 = alpha * alpha;
		return 2.0 * n / (n + Math.Sqrt(a2 + (1.0 - a2) * n * n));
	}

	/// <summary>
	/// GGX D * G / (4 nl nv), without Fresnel. Returns vdh (view dot half) for the caller's Fresnel.
	/// wi and wo must lie in the upper hemisphere.
	/// </summary>
	public static double GgxDgOverFourNlNv(double alpha, NeuMatExVec3 wi, NeuMatExVec3 wo, out double vdh) {
		double nl = Math.Max(wi.Z, MinCos);
		double nv = Math.Max(wo.Z, MinCos);
		NeuMatExVec3 h = (wi + wo).Normalize();
		double nh = Math.Max(0.0, h.Z);
		vdh = Math.Max(0.0, wo.Dot(h));
		double a = Math.Max(alpha, MinAlpha);
		double d = GgxD(a, nh);
		double g = GgxG1(a, nl) * GgxG1(a, nv);
		return d * g / (4.0 * nl * nv);
	}

	/// <summary>Charlie sheen BRDF (Estevez & Kulla 2017), visibility from the Neubelt-Pettineo form. adaptation (R44).</summary>
	public static double CharlieSheen(double alpha, NeuMatExVec3 wi, NeuMatExVec3 wo) {
		double nl = Math.Max(wi.Z, MinCos);
		double nv = Math.Max(wo.Z, MinCos);
		NeuMatExVec3 h = (wi + wo).Normalize();
		double nh = Math.Min(1.0, Math.Max(0.0, h.Z));
		double a = Math.Max(alpha, MinAlpha);
		double sinH = Math.Sqrt(Math.Max(0.0, 1.0 - nh * nh));
		double d = (2.0 + 1.0 / a) * Math.Pow(sinH, 1.0 / a) / (2.0 * Math.PI);
		double v = 1.0 / (4.0 * (nl + nv - nl * nv));
		return d * v;
	}
}

/// <summary>
/// The analytical eight-lobe reference for one enhancement type. Lambertian diffuse is NOT included in
/// EvaluateSpecular; it is base color / pi (paper-specified, R2 "unmodified").
/// </summary>
public sealed class NeuMatExAnalyticalMaterial {
	public const int LobeCount = NeuMatExAnalyticalParams.LobeCount;

	public int EnhancementType { get; }
	public bool DielectricLocked { get; }
	public double EffectiveMetalness { get; }
	public NeuMatExSheenConfig SheenConfig { get; }
	public NeuMatExAnalyticalParams Params { get; }
	public double AlphaCore { get; }
	public double AlphaHaze { get; }

	readonly bool[] enabled = new bool[LobeCount];

	public NeuMatExAnalyticalMaterial(int enhancementType, NeuMatExAnalyticalParams parameters) {
		if (parameters == null) throw new ArgumentNullException(nameof(parameters));
		NeuMatExEnhancementRegistry.ValidateType(enhancementType);
		parameters.Validate();

		EnhancementType = enhancementType;
		Params = parameters;
		DielectricLocked = NeuMatExEnhancementRegistry.IsDielectricOnly(enhancementType);
		EffectiveMetalness = DielectricLocked ? 0.0 : parameters.Metalness;
		SheenConfig = NeuMatExEnhancementRegistry.SheenConfigForType(enhancementType);

		foreach (NeuMatExLobe lobe in NeuMatExEnhancementRegistry.LobesForType(enhancementType)) {
			if (DielectricLocked && NeuMatExEnhancementRegistry.IsConductorLobe(lobe)) continue;
			enabled[(int)lobe] = true;
		}

		AlphaCore = CoreAlpha(parameters.Roughness, parameters.P);
		AlphaHaze = HazeAlpha(parameters.Roughness, parameters.S, parameters.Q);
	}

	/// <summary>alpha_core = r^p (spec R2, TRM eq. 1). Clamped to MinAlpha only as a numeric guard.</summary>
	public static double CoreAlpha(double roughness, double p) =>
		Math.Max(Math.Pow(roughness, p), NeuMatExMicrofacet.MinAlpha);

	/// <summary>alpha_haze = s * r^q (spec R2, TRM eq. 1). Clamped to MinAlpha only as a numeric guard.</summary>
	public static double HazeAlpha(double roughness, double s, double q) =>
		Math.Max(s * Math.Pow(roughness, q), NeuMatExMicrofacet.MinAlpha);

	public bool IsLobeEnabled(NeuMatExLobe lobe) => enabled[(int)lobe];

	/// <summary>Lobes enabled after the dielectric lock and with nonzero weight.</summary>
	public IReadOnlyList<NeuMatExLobe> ActiveLobes() {
		var list = new List<NeuMatExLobe>();
		for (int i = 0; i < LobeCount; i++) {
			if (enabled[i] && Params.LobeWeights[i] > 0.0) list.Add((NeuMatExLobe)i);
		}
		return list;
	}

	/// <summary>Evaluate one lobe, returning RGB radiance-per-irradiance BRDF value. Zero if disabled or outside upper hemisphere.</summary>
	public NeuMatExVec3 EvaluateLobe(NeuMatExLobe lobe, NeuMatExVec3 wi, NeuMatExVec3 wo) {
		int idx = (int)lobe;
		if (!enabled[idx]) return NeuMatExVec3.Zero;
		double w = Params.LobeWeights[idx];
		if (w == 0.0) return NeuMatExVec3.Zero;
		if (!(wi.Z > 0.0) || !(wo.Z > 0.0)) return NeuMatExVec3.Zero;

		double vdh;
		switch (lobe) {
			case NeuMatExLobe.DielectricCore: {
				double dg = NeuMatExMicrofacet.GgxDgOverFourNlNv(AlphaCore, wi, wo, out vdh);
				double f = NeuMatExFresnel.Dielectric(vdh, Params.DielectricIor);
				return Gray(w * (1.0 - EffectiveMetalness) * dg * f);
			}
			case NeuMatExLobe.DielectricHaze: {
				double dg = NeuMatExMicrofacet.GgxDgOverFourNlNv(AlphaHaze, wi, wo, out vdh);
				double f = NeuMatExFresnel.Dielectric(vdh, Params.DielectricIor);
				return Gray(w * (1.0 - EffectiveMetalness) * dg * f);
			}
			case NeuMatExLobe.ConductorCore: {
				double dg = NeuMatExMicrofacet.GgxDgOverFourNlNv(AlphaCore, wi, wo, out vdh);
				return ConductorRgb(w * EffectiveMetalness * dg, vdh);
			}
			case NeuMatExLobe.ConductorHaze: {
				double dg = NeuMatExMicrofacet.GgxDgOverFourNlNv(AlphaHaze, wi, wo, out vdh);
				return ConductorRgb(w * EffectiveMetalness * dg, vdh);
			}
			case NeuMatExLobe.Sheen:
				return Gray(w * NeuMatExMicrofacet.CharlieSheen(Params.SheenRoughness, wi, wo));
			case NeuMatExLobe.Coat: {
				double dg = NeuMatExMicrofacet.GgxDgOverFourNlNv(Params.CoatRoughness, wi, wo, out vdh);
				double f = NeuMatExFresnel.Dielectric(vdh, Params.CoatIor);
				return Gray(w * dg * f);
			}
			default:
				// InnerScatter / Subscatter: UNRESOLVED stubs (R64). Contribute zero by design.
				return NeuMatExVec3.Zero;
		}
	}

	NeuMatExVec3 EvaluateBaseSpecular(NeuMatExVec3 wi, NeuMatExVec3 wo) {
		NeuMatExVec3 f = NeuMatExVec3.Zero;
		for (int i = 0; i < LobeCount; i++) {
			if (!enabled[i]) continue;
			var lobe = (NeuMatExLobe)i;
			if (lobe == NeuMatExLobe.Coat || lobe == NeuMatExLobe.Sheen) continue;
			f = f + EvaluateLobe(lobe, wi, wo);
		}
		return f;
	}

	/// <summary>Specular BRDF with S.5–S.6 layering (no Lambertian). Coat/dust are not summed on top of the base.</summary>
	public NeuMatExVec3 EvaluateSpecular(NeuMatExVec3 wi, NeuMatExVec3 wo) {
		return LayerDust(LayerCoat(EvaluateBaseSpecular(wi, wo), wi, wo), wi, wo);
	}

	/// <summary>Full BRDF: Lambert is inside f_base before S.5–S.6 (R171).</summary>
	public NeuMatExVec3 Evaluate(NeuMatExVec3 wi, NeuMatExVec3 wo) {
		return LayerDust(LayerCoat(EvaluateDiffuse() + EvaluateBaseSpecular(wi, wo), wi, wo), wi, wo);
	}

	/// <summary>S.5: f_clear = f_coat + (1 - w_clear A_clear) f_base. w_clear is binary (R176).</summary>
	NeuMatExVec3 LayerCoat(NeuMatExVec3 fBase, NeuMatExVec3 wi, NeuMatExVec3 wo) {
		if (!enabled[(int)NeuMatExLobe.Coat] || Params.LobeWeights[(int)NeuMatExLobe.Coat] <= 0.0)
			return fBase;
		double wClear = 1.0;
		double aClear = Math.Min(1.0, wClear * NeuMatExFresnel.Dielectric(wo.Z, Params.CoatIor));
		return EvaluateLobe(NeuMatExLobe.Coat, wi, wo) + fBase * (1.0 - aClear);
	}

	/// <summary>S.6: f_dust = f_sheen + (1 - w_dust A_dust) f_clear. A_dust uses Fresnel at wo (adaptation vs full sheen albedo).</summary>
	NeuMatExVec3 LayerDust(NeuMatExVec3 fClear, NeuMatExVec3 wi, NeuMatExVec3 wo) {
		if (!enabled[(int)NeuMatExLobe.Sheen] || Params.LobeWeights[(int)NeuMatExLobe.Sheen] <= 0.0)
			return fClear;
		double wDust = Params.LobeWeights[(int)NeuMatExLobe.Sheen];
		double aDust = Math.Min(1.0, wDust * NeuMatExFresnel.Dielectric(wo.Z, 1.5));
		return EvaluateLobe(NeuMatExLobe.Sheen, wi, wo) + fClear * (1.0 - aDust);
	}

	/// <summary>Lambertian diffuse, base color / pi (paper-specified, R2 "unmodified").</summary>
	public NeuMatExVec3 EvaluateDiffuse() => Params.BaseColor / Math.PI;

	/// <summary>
	/// Directional albedo of one lobe at wo: integral of f * cos over the upper hemisphere, midpoint quadrature.
	/// Used for numeric energy gates; accuracy depends on nTheta / nPhi (peaks need finer grids at low roughness).
	/// </summary>
	public NeuMatExVec3 HemisphericalAlbedo(NeuMatExLobe lobe, NeuMatExVec3 wo, int nTheta, int nPhi) {
		double dTheta = (Math.PI / 2.0) / nTheta;
		double dPhi = (2.0 * Math.PI) / nPhi;
		NeuMatExVec3 sum = NeuMatExVec3.Zero;
		for (int i = 0; i < nTheta; i++) {
			double th = (i + 0.5) * dTheta;
			double st = Math.Sin(th);
			double ct = Math.Cos(th);
			for (int j = 0; j < nPhi; j++) {
				double ph = (j + 0.5) * dPhi;
				var wi = new NeuMatExVec3(st * Math.Cos(ph), st * Math.Sin(ph), ct);
				NeuMatExVec3 f = EvaluateLobe(lobe, wi, wo);
				sum = sum + f * (ct * st * dTheta * dPhi);
			}
		}
		return sum;
	}

	/// <summary>
	/// Unit-environment albedo with S.5–S.6 layering (R171). Base = Lambert + core/haze (+ inner/sub stubs).
	/// Coat then dust attenuate the layer below; they are not added unattenuated. Not R52 T_neu.
	/// </summary>
	public NeuMatExVec3 CompositeAlbedo(NeuMatExVec3 wo, int nTheta, int nPhi) {
		NeuMatExVec3 a = Params.BaseColor;
		foreach (NeuMatExLobe lobe in ActiveLobes()) {
			if (lobe == NeuMatExLobe.Coat || lobe == NeuMatExLobe.Sheen) continue;
			a = a + HemisphericalAlbedo(lobe, wo, nTheta, nPhi);
		}
		if (enabled[(int)NeuMatExLobe.Coat] && Params.LobeWeights[(int)NeuMatExLobe.Coat] > 0.0) {
			NeuMatExVec3 aClear = HemisphericalAlbedo(NeuMatExLobe.Coat, wo, nTheta, nPhi).Clamp01();
			a = aClear + NeuMatExVec3.Mul(NeuMatExVec3.One - aClear, a);
		}
		if (enabled[(int)NeuMatExLobe.Sheen] && Params.LobeWeights[(int)NeuMatExLobe.Sheen] > 0.0) {
			NeuMatExVec3 aDust = HemisphericalAlbedo(NeuMatExLobe.Sheen, wo, nTheta, nPhi).Clamp01();
			a = aDust + NeuMatExVec3.Mul(NeuMatExVec3.One - aDust, a);
		}
		return a;
	}

	static NeuMatExVec3 Gray(double v) => new NeuMatExVec3(v, v, v);

	NeuMatExVec3 ConductorRgb(double scaledDg, double vdh) {
		var eta = Params.ConductorEta;
		var k = Params.ConductorK;
		double fr = NeuMatExFresnel.Conductor(vdh, eta.X, k.X);
		double fg = NeuMatExFresnel.Conductor(vdh, eta.Y, k.Y);
		double fb = NeuMatExFresnel.Conductor(vdh, eta.Z, k.Z);
		return new NeuMatExVec3(scaledDg * fr, scaledDg * fg, scaledDg * fb);
	}
}

/// <summary>Complex arithmetic for the conductor Fresnel term. Internal to the analytical core.</summary>
internal readonly struct NeuMatExComplex {
	public readonly double Re;
	public readonly double Im;

	public NeuMatExComplex(double re, double im) {
		Re = re;
		Im = im;
	}

	public static NeuMatExComplex One => new NeuMatExComplex(1.0, 0.0);

	public double Abs2 => Re * Re + Im * Im;

	public static NeuMatExComplex operator +(NeuMatExComplex a, NeuMatExComplex b) => new NeuMatExComplex(a.Re + b.Re, a.Im + b.Im);
	public static NeuMatExComplex operator -(NeuMatExComplex a, NeuMatExComplex b) => new NeuMatExComplex(a.Re - b.Re, a.Im - b.Im);
	public static NeuMatExComplex operator *(NeuMatExComplex a, NeuMatExComplex b) =>
		new NeuMatExComplex(a.Re * b.Re - a.Im * b.Im, a.Re * b.Im + a.Im * b.Re);
	public static NeuMatExComplex operator *(NeuMatExComplex a, double s) => new NeuMatExComplex(a.Re * s, a.Im * s);
	public static NeuMatExComplex operator /(NeuMatExComplex a, NeuMatExComplex b) {
		double d = b.Re * b.Re + b.Im * b.Im;
		return new NeuMatExComplex((a.Re * b.Re + a.Im * b.Im) / d, (a.Im * b.Re - a.Re * b.Im) / d);
	}

	/// <summary>Principal square root.</summary>
	public NeuMatExComplex Sqrt() {
		double m = Math.Sqrt(Abs2);
		double t = Math.Sqrt((m + Math.Abs(Re)) / 2.0);
		if (t == 0.0) return new NeuMatExComplex(0.0, 0.0);
		if (Re >= 0.0) return new NeuMatExComplex(t, Im / (2.0 * t));
		return new NeuMatExComplex(Math.Abs(Im) / (2.0 * t), Im >= 0.0 ? t : -t);
	}
}

}
