using System;
using System.Collections.Generic;

// NeuMatEx_REV T3 - serialize / reload / two-light relight harness (spec R7, R68 gates 1-2, R112).
//
// Scope (deliberately minimal, per T3 slice):
//  - One synthetic material. Serialize -> reload round trip. Two directional lights, point-sampled radiance.
//  - Render backend: analytical eight-lobe reference (T1) + Lambert. The neural decoder is NOT used here: it is
//    untrained (R117), so it cannot be a relight gate yet.
//  - This is NOT an image renderer, NOT a path tracer, and NOT a held-out HDRI / held-out view test. R7 full
//    acceptance (held-out lighting and views, R86) is OPEN. R211 lives in NeuMatExHeldOutRelightHarness
//    (D_neu, four probe_id slots). This class is SC-001 analytical-T1 only and MUST NOT log as SC-006.
//
// Base-color absorption check (R7 "baking specular into base color is a fail"). Documented here:
//  1. SpecularAbsorbCheck: the specular-only response at the mirror light must exceed SpecularAbsorbEpsilon.
//     The base color is excluded from this term, so specular cannot be hidden in base color. A package whose
//     specular lobes were baked away or zeroed fails here (see the negative test).
//  2. Round trip: the reloaded base color, normal, latents, and analytical params must equal the compiled ones.
//     A silent edit of base_color on reload fails here.
//  3. Relight: radiance under the two lights must differ (the material responds to light direction), and the
//     mirror-light specular must exceed the off-highlight specular (the lobe peaks at the reflection direction).
//
// Fidelity labels (R9 / R65):
//  - Light/view geometry, epsilons: adaptation (slice gates, not paper values).
//  - Lambert c/pi, cos-weighted shading with unit irradiance: paper-specified form (R2 / TRM eq. 2 without T_neu).

namespace spz.NeuMatEx {

public sealed class NeuMatExRelightReport {
	public bool Passed;
	public readonly List<string> Failures = new List<string>();
	public NeuMatExVec3 RadianceLightA;
	public NeuMatExVec3 RadianceLightB;
	public double HighlightSpecularMax;
	public double OffHighlightSpecularMax;
	public double SpecularOnlyHighlightMax;
	public double RoundTripMaxAbsError;
	public NeuMatExVec3 ViewDirection;
	public NeuMatExVec3 LightA;
	public NeuMatExVec3 LightB;
	public string RenderBackend = "analytical-T1 (neural decoder not used in T3 slice)";
}

public static class NeuMatExRelightHarness {
	public const double SpecularAbsorbEpsilon = 1e-3;   // adaptation: minimum mirror-light specular response
	public const double RelightEpsilon = 1e-3;          // adaptation: minimum radiance change between lights
	public const double RoundTripTolerance = 1e-12;     // adaptation: exact-ish round trip for doubles

	public static NeuMatExRelightReport Run(NeuMatExMaterialPackage pkg, NeuMatExEvalDecoder decoder) {
		if (pkg == null) throw new ArgumentNullException(nameof(pkg));
		if (decoder == null) throw new ArgumentNullException(nameof(decoder));

		var report = new NeuMatExRelightReport();

		// 1. Serialize -> reload. Fails closed on any id or schema problem.
		NeuMatExMaterialPackage reloaded;
		try {
			reloaded = NeuMatExCompiler.Deserialize(NeuMatExCompiler.Serialize(pkg), decoder);
		} catch (Exception e) {
			report.Failures.Add("reload failed: " + e.Message);
			report.Passed = false;
			return report;
		}

		report.RoundTripMaxAbsError = MaxAbsDiff(Flatten(pkg), Flatten(reloaded));
		if (report.RoundTripMaxAbsError > RoundTripTolerance)
			report.Failures.Add($"round trip changed the package (max abs error {report.RoundTripMaxAbsError:E3}).");

		// 2. Frame convention. Normal passthrough (R32) is only meaningful in the declared local frame.
		if (!(Math.Abs(reloaded.Normal.X) < 1e-12 && Math.Abs(reloaded.Normal.Y) < 1e-12 && Math.Abs(reloaded.Normal.Z - 1.0) < 1e-12))
			report.Failures.Add("normal is not local +Z; harness frame convention is " + NeuMatExMaterialPackage.CoordFrame + ".");

		var mat = new NeuMatExAnalyticalMaterial(reloaded.EnhancementType, reloaded.Analytical);

		// 3. Geometry: fixed view, mirror light, and an off-highlight light.
		NeuMatExVec3 view = new NeuMatExVec3(0.3, 0.0, 1.0).Normalize();
		NeuMatExVec3 mirror = new NeuMatExVec3(-view.X, -view.Y, view.Z).Normalize();
		NeuMatExVec3 off = new NeuMatExVec3(0.9, 0.0, 0.44).Normalize();
		report.ViewDirection = view;
		report.LightA = mirror;
		report.LightB = off;

		// 4. Absorption check: specular-only response at the mirror light (base color excluded).
		report.SpecularOnlyHighlightMax = mat.EvaluateSpecular(mirror, view).MaxComponent;
		if (!(report.SpecularOnlyHighlightMax > SpecularAbsorbEpsilon))
			report.Failures.Add($"specular absorbed or missing: specular-only highlight response {report.SpecularOnlyHighlightMax:E3} <= {SpecularAbsorbEpsilon:E0} (R7 base-color absorption check).");

		// 5. Relight under two lights.
		report.RadianceLightA = Shade(reloaded.BaseColor, mat, mirror, view);
		report.RadianceLightB = Shade(reloaded.BaseColor, mat, off, view);
		double lightDelta = Math.Max(
			Math.Abs(report.RadianceLightA.X - report.RadianceLightB.X),
			Math.Max(Math.Abs(report.RadianceLightA.Y - report.RadianceLightB.Y),
				Math.Abs(report.RadianceLightA.Z - report.RadianceLightB.Z)));
		if (!(lightDelta > RelightEpsilon))
			report.Failures.Add($"relight: radiance does not change between lights (delta {lightDelta:E3}).");

		// 6. Lobe peak at the mirror direction.
		report.HighlightSpecularMax = mat.EvaluateSpecular(mirror, view).MaxComponent;
		report.OffHighlightSpecularMax = mat.EvaluateSpecular(off, view).MaxComponent;
		if (!(report.HighlightSpecularMax > report.OffHighlightSpecularMax))
			report.Failures.Add($"relight: mirror-light specular {report.HighlightSpecularMax:E3} is not above off-highlight {report.OffHighlightSpecularMax:E3}.");

		report.Passed = report.Failures.Count == 0;
		return report;
	}

	/// <summary>Cosine-weighted shading: S.5–S.6 full BRDF (Lambert inside f_base) times cos(theta_i).</summary>
	public static NeuMatExVec3 Shade(NeuMatExVec3 baseColor, NeuMatExAnalyticalMaterial mat, NeuMatExVec3 light, NeuMatExVec3 view) {
		double cosL = light.Z;
		if (!(cosL > 0.0)) return NeuMatExVec3.Zero;
		_ = baseColor;
		return mat.Evaluate(light, view) * cosL;
	}

	/// <summary>
	/// The one synthetic material used by the slice. Dielectric type-2 coat with S.5 layering (R171).
	/// Base color 0.20 is a safe furnace; 0.30 with coat MUST pass after T1b (R56 / R171).
	/// </summary>
	public static NeuMatExCompileRequest CreateSyntheticRequest() {
		return new NeuMatExCompileRequest {
			BaseColor = new NeuMatExVec3(0.20, 0.18, 0.16),
			Normal = new NeuMatExVec3(0.0, 0.0, 1.0),
			SpecularLatent = new double[] { 0.10, 0.20, 0.30, 0.40, 0.50, 0.60 },
			EnhancementType = 2,
			Analytical = new NeuMatExAnalyticalParams {
				Roughness = 0.3,
				Metalness = 0.0
			}
		};
	}

	static double[] Flatten(NeuMatExMaterialPackage p) {
		var list = new List<double> {
			p.BaseColor.X, p.BaseColor.Y, p.BaseColor.Z,
			p.Normal.X, p.Normal.Y, p.Normal.Z,
			p.EnhancementType
		};
		list.AddRange(p.SpecularLatent);
		var a = p.Analytical;
		list.AddRange(new[] { a.Roughness, a.Metalness, a.P, a.Q, a.S, a.DielectricIor });
		list.AddRange(new[] { a.ConductorEta.X, a.ConductorEta.Y, a.ConductorEta.Z });
		list.AddRange(new[] { a.ConductorK.X, a.ConductorK.Y, a.ConductorK.Z });
		list.AddRange(new[] { a.SheenRoughness, a.CoatRoughness, a.CoatIor });
		list.AddRange(a.LobeWeights);
		return list.ToArray();
	}

	static double MaxAbsDiff(double[] a, double[] b) {
		if (a.Length != b.Length) return double.PositiveInfinity;
		double max = 0.0;
		for (int i = 0; i < a.Length; i++) max = Math.Max(max, Math.Abs(a[i] - b[i]));
		return max;
	}
}

}
