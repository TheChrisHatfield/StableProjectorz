using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using spz.NeuMatEx;

// NeuMatEx_REV T1 contract tests (spec R2, R43, R92, R93; tasks.md T1).
// Numeric gates use midpoint quadrature. Tolerance is an adaptation (see the Tol constant).
public sealed class NeuMatExAnalyticalLobeContractTests {

	const int NTheta = 96;
	const int NPhi = 192;
	const double Tol = 0.02; // adaptation: quadrature tolerance on albedo gates

	static readonly string EvaluatorPath = Path.Combine(
		Directory.GetCurrentDirectory(), "Assets", "_gm", "Features", "NeuMatEx", "NeuMatExAnalytical8Lobe.cs");

	static NeuMatExVec3 Dir(double thetaDeg, double phiDeg) {
		double t = thetaDeg * Math.PI / 180.0;
		double p = phiDeg * Math.PI / 180.0;
		return new NeuMatExVec3(Math.Sin(t) * Math.Cos(p), Math.Sin(t) * Math.Sin(p), Math.Cos(t));
	}

	static NeuMatExAnalyticalParams Params(double roughness = 0.4, double metalness = 0.0) {
		return new NeuMatExAnalyticalParams { Roughness = roughness, Metalness = metalness };
	}

	// ---- Registry: cartridge-transcribed type table (adaptation, see evaluator header) ----

	[Test]
	public void EnhancementRegistry_TypeLobeCounts_MatchTable() {
		// Pre-lock lobe lists. Type 0 = core+haze (4 lobes incl. conductor). Type 5 = all eight.
		Assert.That(NeuMatExEnhancementRegistry.LobesForType(0).Count, Is.EqualTo(4));
		Assert.That(NeuMatExEnhancementRegistry.LobesForType(1).Count, Is.EqualTo(5));
		Assert.That(NeuMatExEnhancementRegistry.LobesForType(2).Count, Is.EqualTo(5));
		Assert.That(NeuMatExEnhancementRegistry.LobesForType(3).Count, Is.EqualTo(6));
		Assert.That(NeuMatExEnhancementRegistry.LobesForType(4).Count, Is.EqualTo(7));
		Assert.That(NeuMatExEnhancementRegistry.LobesForType(5).Count, Is.EqualTo(8));
	}

	[Test]
	public void EnhancementRegistry_EveryTypeIncludesCoreAndHaze() {
		for (int t = 0; t < NeuMatExEnhancementRegistry.TypeCount; t++) {
			var lobes = NeuMatExEnhancementRegistry.LobesForType(t);
			Assert.That(lobes, Contains.Item(NeuMatExLobe.DielectricCore), "type " + t);
			Assert.That(lobes, Contains.Item(NeuMatExLobe.DielectricHaze), "type " + t);
		}
	}

	[Test]
	public void EnhancementRegistry_DecoratorsPerType_MatchCartridgeTable() {
		Assert.That(NeuMatExEnhancementRegistry.LobesForType(1), Contains.Item(NeuMatExLobe.Sheen));
		Assert.That(NeuMatExEnhancementRegistry.LobesForType(1), Has.No.Member(NeuMatExLobe.Coat));
		Assert.That(NeuMatExEnhancementRegistry.LobesForType(2), Contains.Item(NeuMatExLobe.Coat));
		Assert.That(NeuMatExEnhancementRegistry.LobesForType(2), Has.No.Member(NeuMatExLobe.Sheen));
		Assert.That(NeuMatExEnhancementRegistry.LobesForType(3), Contains.Item(NeuMatExLobe.Sheen));
		Assert.That(NeuMatExEnhancementRegistry.LobesForType(3), Contains.Item(NeuMatExLobe.Coat));
		Assert.That(NeuMatExEnhancementRegistry.LobesForType(4), Contains.Item(NeuMatExLobe.InnerScatter));
		Assert.That(NeuMatExEnhancementRegistry.LobesForType(4), Contains.Item(NeuMatExLobe.Subscatter));
		Assert.That(NeuMatExEnhancementRegistry.LobesForType(4), Has.No.Member(NeuMatExLobe.Coat));
	}

	[Test]
	public void EnhancementRegistry_InvalidType_Throws() {
		Assert.Throws<ArgumentOutOfRangeException>(() => NeuMatExEnhancementRegistry.LobesForType(6));
		Assert.Throws<ArgumentOutOfRangeException>(() => new NeuMatExAnalyticalMaterial(-1, Params()));
	}

	// ---- Dielectric lock (types 4-5) ----

	[Test]
	public void DielectricLock_Types4And5_ForceConductorOffEvenAtFullMetalness() {
		foreach (int t in new[] { 4, 5 }) {
			var m = new NeuMatExAnalyticalMaterial(t, Params(0.4, 1.0));
			Assert.That(m.DielectricLocked, Is.True, "type " + t);
			Assert.That(m.EffectiveMetalness, Is.EqualTo(0.0), "type " + t);
			Assert.That(m.IsLobeEnabled(NeuMatExLobe.ConductorCore), Is.False, "type " + t);
			Assert.That(m.IsLobeEnabled(NeuMatExLobe.ConductorHaze), Is.False, "type " + t);
			NeuMatExVec3 wi = Dir(30, 0), wo = Dir(40, 90);
			Assert.That(m.EvaluateLobe(NeuMatExLobe.ConductorCore, wi, wo).MaxComponent, Is.EqualTo(0.0));
			Assert.That(m.EvaluateLobe(NeuMatExLobe.ConductorHaze, wi, wo).MaxComponent, Is.EqualTo(0.0));
		}
	}

	[Test]
	public void DielectricLock_Types0To3_KeepConductorBranchAtFullMetalness() {
		foreach (int t in new[] { 0, 1, 2, 3 }) {
			var m = new NeuMatExAnalyticalMaterial(t, Params(0.4, 1.0));
			Assert.That(m.DielectricLocked, Is.False, "type " + t);
			Assert.That(m.EffectiveMetalness, Is.EqualTo(1.0));
			Assert.That(m.IsLobeEnabled(NeuMatExLobe.ConductorCore), Is.True, "type " + t);
			double c = m.EvaluateLobe(NeuMatExLobe.ConductorCore, Dir(10, 0), Dir(10, 0)).MaxComponent;
			Assert.That(c, Is.GreaterThan(0.0), "type " + t);
		}
	}

	// ---- Disabled-lobe behaviour ----

	[Test]
	public void Type0_DecoratorLobes_AreInactive() {
		var m = new NeuMatExAnalyticalMaterial(0, Params());
		NeuMatExVec3 wi = Dir(20, 30), wo = Dir(35, 120);
		foreach (NeuMatExLobe l in new[] { NeuMatExLobe.Sheen, NeuMatExLobe.Coat, NeuMatExLobe.InnerScatter, NeuMatExLobe.Subscatter }) {
			Assert.That(m.IsLobeEnabled(l), Is.False, l.ToString());
			Assert.That(m.EvaluateLobe(l, wi, wo).MaxComponent, Is.EqualTo(0.0), l.ToString());
		}
	}

	[Test]
	public void ZeroLobeWeight_RemovesThatLobeExactly() {
		var p = Params();
		p.LobeWeights[(int)NeuMatExLobe.Coat] = 0.0;
		var coatOff = new NeuMatExAnalyticalMaterial(2, p);

		var pOn = Params();
		var coatOn = new NeuMatExAnalyticalMaterial(2, pOn);

		NeuMatExVec3 wi = Dir(25, 10), wo = Dir(30, 200);
		NeuMatExVec3 withoutCoat = coatOff.EvaluateSpecular(wi, wo);
		NeuMatExVec3 sumOfOthers = NeuMatExVec3.Zero;
		foreach (NeuMatExLobe l in coatOn.ActiveLobes()) {
			if (l == NeuMatExLobe.Coat) continue;
			sumOfOthers = sumOfOthers + coatOn.EvaluateLobe(l, wi, wo);
		}
		Assert.That(withoutCoat.X, Is.EqualTo(sumOfOthers.X).Within(1e-15));
		Assert.That(withoutCoat.Y, Is.EqualTo(sumOfOthers.Y).Within(1e-15));
		Assert.That(withoutCoat.Z, Is.EqualTo(sumOfOthers.Z).Within(1e-15));
		Assert.That(coatOff.ActiveLobes(), Has.No.Member(NeuMatExLobe.Coat));
	}

	[Test]
	public void InnerAndSubscatter_AreReportedAsUnresolvedStubs_ContributeZero() {
		Assert.That(NeuMatExEnhancementRegistry.StatusOf(NeuMatExLobe.InnerScatter), Is.EqualTo(NeuMatExLobeStatus.UnresolvedStub));
		Assert.That(NeuMatExEnhancementRegistry.StatusOf(NeuMatExLobe.Subscatter), Is.EqualTo(NeuMatExLobeStatus.UnresolvedStub));
		Assert.That(NeuMatExEnhancementRegistry.StatusOf(NeuMatExLobe.Coat), Is.EqualTo(NeuMatExLobeStatus.Implemented));
		var m = new NeuMatExAnalyticalMaterial(5, Params());
		NeuMatExVec3 wi = Dir(30, 0), wo = Dir(30, 0);
		Assert.That(m.EvaluateLobe(NeuMatExLobe.InnerScatter, wi, wo).MaxComponent, Is.EqualTo(0.0));
		Assert.That(m.EvaluateLobe(NeuMatExLobe.Subscatter, wi, wo).MaxComponent, Is.EqualTo(0.0));
	}

	// ---- Energy, non-negativity, grazing, reciprocity ----

	[Test]
	public void Energy_EachLobeDirectionalAlbedo_NonNegativeAndBoundedByOne() {
		double[] roughness = { 0.05, 0.3, 0.7, 1.0 };
		double[] thetas = { 0, 30, 60, 85 };
		foreach (int type in new[] { 1, 2, 4, 5 }) {
			foreach (double r in roughness) {
				var m = new NeuMatExAnalyticalMaterial(type, Params(r, 0.0));
				foreach (NeuMatExLobe lobe in m.ActiveLobes()) {
					if (NeuMatExEnhancementRegistry.StatusOf(lobe) == NeuMatExLobeStatus.UnresolvedStub) continue;
					foreach (double th in thetas) {
						NeuMatExVec3 a = m.HemisphericalAlbedo(lobe, Dir(th, 0), NTheta, NPhi);
						string ctx = $"type {type} lobe {lobe} r {r} theta {th}";
						Assert.That(a.IsFinite, Is.True, ctx);
						Assert.That(a.MaxComponent, Is.LessThanOrEqualTo(1.0 + Tol), ctx);
						Assert.That(a.X, Is.GreaterThanOrEqualTo(0.0), ctx);
					}
				}
			}
		}
	}

	[Test]
	public void Energy_ConductorBranch_ChannelAlbedoBounded() {
		var m = new NeuMatExAnalyticalMaterial(0, Params(0.3, 1.0));
		foreach (NeuMatExLobe lobe in new[] { NeuMatExLobe.ConductorCore, NeuMatExLobe.ConductorHaze }) {
			NeuMatExVec3 a = m.HemisphericalAlbedo(lobe, Dir(20, 0), NTheta, NPhi);
			Assert.That(a.MaxComponent, Is.LessThanOrEqualTo(1.0 + Tol), lobe.ToString());
			Assert.That(a.X, Is.GreaterThan(0.0), lobe.ToString());
		}
	}

	[Test]
	public void NonNegativity_AndNoNaN_OnRandomDirections() {
		var rng = new Random(7);
		var m = new NeuMatExAnalyticalMaterial(5, Params(0.25, 0.5));
		for (int i = 0; i < 2000; i++) {
			NeuMatExVec3 wi = RandomUpper(rng), wo = RandomUpper(rng);
			NeuMatExVec3 f = m.EvaluateSpecular(wi, wo);
			Assert.That(f.IsFinite, Is.True);
			Assert.That(f.X, Is.GreaterThanOrEqualTo(0.0));
			Assert.That(f.Y, Is.GreaterThanOrEqualTo(0.0));
			Assert.That(f.Z, Is.GreaterThanOrEqualTo(0.0));
		}
	}

	[Test]
	public void GrazingStability_NoNaNOrInfinityNearHorizon() {
		foreach (int type in new[] { 0, 2, 5 }) {
			var m = new NeuMatExAnalyticalMaterial(type, Params(0.2, 0.5));
			foreach (double grazing in new[] { 89.0, 89.9, 89.999 }) {
				NeuMatExVec3 wo = Dir(grazing, 0);
				NeuMatExVec3 wi = Dir(grazing, 45);
				NeuMatExVec3 f = m.EvaluateSpecular(wi, wo);
				Assert.That(f.IsFinite, Is.True, $"type {type} grazing {grazing}");
			}
		}
	}

	[Test]
	public void Reciprocity_ImplementedLobes_AreSymmetricInWiAndWo() {
		var rng = new Random(11);
		var m = new NeuMatExAnalyticalMaterial(5, Params(0.35, 0.5));
		foreach (NeuMatExLobe lobe in m.ActiveLobes()) {
			if (NeuMatExEnhancementRegistry.StatusOf(lobe) == NeuMatExLobeStatus.UnresolvedStub) continue;
			for (int i = 0; i < 200; i++) {
				NeuMatExVec3 a = RandomUpper(rng), b = RandomUpper(rng);
				NeuMatExVec3 fab = m.EvaluateLobe(lobe, a, b);
				NeuMatExVec3 fba = m.EvaluateLobe(lobe, b, a);
				Assert.That(fab.X, Is.EqualTo(fba.X).Within(1e-9 * Math.Max(1.0, Math.Abs(fab.X))), lobe.ToString());
				Assert.That(fab.Z, Is.EqualTo(fba.Z).Within(1e-9 * Math.Max(1.0, Math.Abs(fab.Z))), lobe.ToString());
			}
		}
	}

	// ---- GGX (Walter 2007) and Fresnel ----

	[Test]
	public void Ggx_NormalDistribution_IsNormalized() {
		double alpha = 0.3;
		int n = 4000;
		double sum = 0.0;
		for (int i = 0; i < n; i++) {
			double th = (i + 0.5) * (Math.PI / 2.0) / n;
			sum += NeuMatExMicrofacet.GgxD(alpha, Math.Cos(th)) * Math.Cos(th) * Math.Sin(th) * (Math.PI / 2.0 / n) * 2.0 * Math.PI;
		}
		Assert.That(sum, Is.EqualTo(1.0).Within(1e-3));
	}

	[Test]
	public void Fresnel_DielectricF0_MatchesClosedForm() {
		double eta = 1.5;
		Assert.That(NeuMatExFresnel.Dielectric(1.0, eta), Is.EqualTo(((eta - 1) / (eta + 1)) * ((eta - 1) / (eta + 1))).Within(1e-12));
	}

	[Test]
	public void Fresnel_ConductorNormalIncidence_MatchesComplexClosedForm() {
		double eta = 1.2, k = 3.0;
		double expected = ((eta - 1) * (eta - 1) + k * k) / ((eta + 1) * (eta + 1) + k * k);
		Assert.That(NeuMatExFresnel.Conductor(1.0, eta, k), Is.EqualTo(expected).Within(1e-10));
	}

	[Test]
	public void Fresnel_ConductorWithZeroK_ReducesToDielectric() {
		for (int i = 1; i <= 9; i++) {
			double c = i / 10.0;
			Assert.That(NeuMatExFresnel.Conductor(c, 1.5, 0.0), Is.EqualTo(NeuMatExFresnel.Dielectric(c, 1.5)).Within(1e-9), "cos " + c);
		}
	}

	// ---- Haze roughness relation (R2, TRM eq. 1) ----

	[Test]
	public void HazeRoughness_CoreAndHaze_FollowPSAsParameters() {
		Assert.That(NeuMatExAnalyticalMaterial.CoreAlpha(0.5, 3.0), Is.EqualTo(Math.Pow(0.5, 3.0)).Within(1e-12));
		Assert.That(NeuMatExAnalyticalMaterial.HazeAlpha(0.5, 2.0, 1.0), Is.EqualTo(2.0 * 0.5).Within(1e-12));

		var p = Params(0.5);
		p.P = 3.0; p.S = 2.0; p.Q = 1.0;
		var m = new NeuMatExAnalyticalMaterial(0, p);
		Assert.That(m.AlphaCore, Is.EqualTo(Math.Pow(0.5, 3.0)).Within(1e-12));
		Assert.That(m.AlphaHaze, Is.EqualTo(2.0 * Math.Pow(0.5, 1.0)).Within(1e-12));
	}

	[Test]
	public void HazeRoughness_DefaultAdaptationValues_SatisfyR2Constraints_AndHazeIsBroader() {
		var d = new NeuMatExAnalyticalParams();
		Assert.That(d.P, Is.GreaterThan(2.0));
		Assert.That(d.Q, Is.LessThan(2.0));
		Assert.That(d.S, Is.GreaterThan(1.0));
		foreach (double r in new[] { 0.2, 0.5, 0.8 }) {
			double core = NeuMatExAnalyticalMaterial.CoreAlpha(r, d.P);
			double haze = NeuMatExAnalyticalMaterial.HazeAlpha(r, d.S, d.Q);
			Assert.That(haze, Is.GreaterThan(core), "r " + r);
		}
	}

	[Test]
	public void HazeRoughness_ConstraintViolations_Throw() {
		var p = Params(); p.P = 2.0;
		Assert.Throws<ArgumentOutOfRangeException>(() => p.Validate());
		p = Params(); p.Q = 2.0;
		Assert.Throws<ArgumentOutOfRangeException>(() => p.Validate());
		p = Params(); p.S = 1.0;
		Assert.Throws<ArgumentOutOfRangeException>(() => p.Validate());
	}

	[Test]
	public void Parameters_OutOfRangeInputs_Throw() {
		var p = Params(); p.Roughness = 1.5;
		Assert.Throws<ArgumentOutOfRangeException>(() => new NeuMatExAnalyticalMaterial(0, p));
		p = Params(); p.LobeWeights = new double[] { 1, 1, 1 };
		Assert.Throws<ArgumentException>(() => new NeuMatExAnalyticalMaterial(0, p));
		p = Params(); p.LobeWeights[3] = -0.1;
		Assert.Throws<ArgumentOutOfRangeException>(() => new NeuMatExAnalyticalMaterial(0, p));
	}

	// ---- Independence (R93) ----

	[Test]
	public void Independence_EvaluatorSource_HasNoWanOrLmrmOrNeuralBackendDependency() {
		Assert.That(File.Exists(EvaluatorPath), Is.True, EvaluatorPath);
		string src = File.ReadAllText(EvaluatorPath);
		string code = Regex.Replace(src, @"//[^\n]*", string.Empty); // strip comments; headers name Wan on purpose
		Assert.That(Regex.IsMatch(code, @"\b(Wan|LMRM|Lmrm|NeuMatExEvalDecoder|NeuMatExLatentBuffer|NeuMatExCompiler)\b"), Is.False,
			"T1 evaluator must not depend on Wan, LMRM, or the neural backend (R93).");
		Assert.That(code, Does.Not.Contain("UnityEngine"), "T1 evaluator must stay pure C#.");
	}

	[Test]
	public void CoatSlot_Types235_Enabled_Type4DielectricOnly() {
		// T1b: types 2/3/5 keep the coat slot; 4–5 stay dielectric-only; binary w_clear is CoatLayering_BinaryWClear.
		Assert.That(new NeuMatExAnalyticalMaterial(2, Params()).IsLobeEnabled(NeuMatExLobe.Coat), Is.True);
		Assert.That(new NeuMatExAnalyticalMaterial(3, Params()).IsLobeEnabled(NeuMatExLobe.Coat), Is.True);
		Assert.That(new NeuMatExAnalyticalMaterial(5, Params()).IsLobeEnabled(NeuMatExLobe.Coat), Is.True);
		Assert.That(new NeuMatExAnalyticalMaterial(4, Params()).IsLobeEnabled(NeuMatExLobe.Coat), Is.False);
		Assert.That(new NeuMatExAnalyticalMaterial(4, Params()).DielectricLocked, Is.True);
		Assert.That(new NeuMatExAnalyticalMaterial(5, Params()).DielectricLocked, Is.True);
	}

	[Test]
	public void CoatLayering_BinaryWClear_FractionalWeightDoesNotChangeBaseAttenuation() {
		NeuMatExVec3 wi = Dir(25, 10), wo = Dir(30, 200);
		var pOff = Params();
		pOff.LobeWeights[(int)NeuMatExLobe.Coat] = 0.0;
		var pFrac = Params();
		pFrac.LobeWeights[(int)NeuMatExLobe.Coat] = 0.3;
		var pFull = Params();
		pFull.LobeWeights[(int)NeuMatExLobe.Coat] = 1.0;
		var off = new NeuMatExAnalyticalMaterial(2, pOff);
		var frac = new NeuMatExAnalyticalMaterial(2, pFrac);
		var full = new NeuMatExAnalyticalMaterial(2, pFull);
		NeuMatExVec3 fBase = off.EvaluateSpecular(wi, wo);
		NeuMatExVec3 residualFrac = frac.EvaluateSpecular(wi, wo) - frac.EvaluateLobe(NeuMatExLobe.Coat, wi, wo);
		NeuMatExVec3 residualFull = full.EvaluateSpecular(wi, wo) - full.EvaluateLobe(NeuMatExLobe.Coat, wi, wo);
		Assert.That(residualFrac.X, Is.EqualTo(residualFull.X).Within(1e-12));
		Assert.That(residualFrac.Y, Is.EqualTo(residualFull.Y).Within(1e-12));
		Assert.That(residualFrac.Z, Is.EqualTo(residualFull.Z).Within(1e-12));
		Assert.That(residualFrac.MaxComponent, Is.LessThan(fBase.MaxComponent));
	}

	[Test]
	public void CoatLayering_S5_FurnaceAtRhoD030_StaysAtMostOne() {
		var p = Params(0.3, 0.0);
		p.BaseColor = new NeuMatExVec3(0.30, 0.30, 0.30);
		var m = new NeuMatExAnalyticalMaterial(2, p);
		Assert.That(m.IsLobeEnabled(NeuMatExLobe.Coat), Is.True);
		double[] thetas = { 0, 30, 60, 80, 85 };
		foreach (double th in thetas) {
			NeuMatExVec3 a = m.CompositeAlbedo(Dir(th, 0), NTheta, NPhi);
			Assert.That(a.MaxComponent, Is.LessThanOrEqualTo(1.0 + Tol), "theta " + th);
		}
	}

	static NeuMatExVec3 RandomUpper(Random rng) {
		double z = rng.NextDouble() * 0.98 + 0.02;
		double phi = rng.NextDouble() * 2.0 * Math.PI;
		double s = Math.Sqrt(1.0 - z * z);
		return new NeuMatExVec3(s * Math.Cos(phi), s * Math.Sin(phi), z);
	}
}
