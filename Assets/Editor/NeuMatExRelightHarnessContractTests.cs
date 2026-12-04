using System;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV T3 contract tests (spec R7, R15, R16, R17, R18, R19, R20; tasks.md T3).
// Slice scope: one synthetic material, compile -> serialize -> reload -> two-light relight.
// This is NOT a held-out HDRI / held-out view acceptance test (R7 full gate stays OPEN).
public sealed class NeuMatExRelightHarnessContractTests {

	[Test]
	public void Compile_SyntheticMaterial_Succeeds_AndFurnaceIsReported() {
		var dec = new NeuMatExEvalDecoder(11);
		NeuMatExCompileResult r = NeuMatExCompiler.Compile(NeuMatExRelightHarness.CreateSyntheticRequest(), dec);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.FurnaceMaxAlbedo, Is.LessThanOrEqualTo(1.0 + NeuMatExCompiler.FurnaceTolerance));
		Assert.That(r.Package.Normal.Z, Is.EqualTo(1.0));
	}

	[Test]
	public void Compile_EnergyGainMaterial_FailsFurnace_AndWritesNoPackage() {
		var req = NeuMatExRelightHarness.CreateSyntheticRequest();
		req.BaseColor = new NeuMatExVec3(0.95, 0.95, 0.95); // diffuse alone is near 1 under a unit environment
		NeuMatExCompileResult r = NeuMatExCompiler.Compile(req, new NeuMatExEvalDecoder(11));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Package, Is.Null, "no package may be written on furnace failure (R112)");
		Assert.That(r.Error, Does.Contain("furnace"));
	}

	[Test]
	public void Compile_BaseColor030WithCoat_PassesFurnaceAfterS5() {
		// T1b: rho_d=0.30 + coat MUST pass the R56 unit-furnace after S.5 (or fail closed).
		var req = NeuMatExRelightHarness.CreateSyntheticRequest();
		req.BaseColor = new NeuMatExVec3(0.30, 0.25, 0.20);
		NeuMatExCompileResult r = NeuMatExCompiler.Compile(req, new NeuMatExEvalDecoder(11));
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.FurnaceMaxAlbedo, Is.LessThanOrEqualTo(1.0 + NeuMatExCompiler.FurnaceTolerance));
	}

	[Test]
	public void Compile_WrongLatentLayout_Fails() {
		var dec = new NeuMatExEvalDecoder(11);
		var req = NeuMatExRelightHarness.CreateSyntheticRequest();
		req.SpecularLatent = new double[5]; // wrong layout (R33)
		Assert.That(NeuMatExCompiler.Compile(req, dec).Ok, Is.False);
	}

	[Test]
	public void SerializeReload_RoundTrip_PreservesEveryField() {
		var dec = new NeuMatExEvalDecoder(21);
		NeuMatExCompileResult c = NeuMatExCompiler.Compile(NeuMatExRelightHarness.CreateSyntheticRequest(), dec);
		Assert.That(c.Ok, Is.True, c.Error);

		string json = NeuMatExCompiler.Serialize(c.Package);
		NeuMatExMaterialPackage back = NeuMatExCompiler.Deserialize(json, dec);

		Assert.That(back.DecoderId, Is.EqualTo(c.Package.DecoderId));
		Assert.That(back.LatentSpaceId, Is.EqualTo(c.Package.LatentSpaceId));
		Assert.That(back.BaseColor.X, Is.EqualTo(c.Package.BaseColor.X).Within(1e-12));
		Assert.That(back.BaseColor.Y, Is.EqualTo(c.Package.BaseColor.Y).Within(1e-12));
		Assert.That(back.BaseColor.Z, Is.EqualTo(c.Package.BaseColor.Z).Within(1e-12));
		Assert.That(back.Normal.Z, Is.EqualTo(1.0));
		for (int i = 0; i < 6; i++)
			Assert.That(back.SpecularLatent[i], Is.EqualTo(c.Package.SpecularLatent[i]).Within(1e-12));
		Assert.That(back.Analytical.Roughness, Is.EqualTo(c.Package.Analytical.Roughness).Within(1e-12));
		Assert.That(back.Analytical.BaseColor.X, Is.EqualTo(c.Package.BaseColor.X).Within(1e-12));
		Assert.That(back.EnhancementType, Is.EqualTo(c.Package.EnhancementType));
	}

	[Test]
	public void Reload_LatentSpaceIdMismatch_FailsClosed() {
		var dec = new NeuMatExEvalDecoder(21);
		NeuMatExCompileResult c = NeuMatExCompiler.Compile(NeuMatExRelightHarness.CreateSyntheticRequest(), dec);
		var j = JObject.Parse(NeuMatExCompiler.Serialize(c.Package));
		j["latent_space_id"] = "sha256:" + new string('0', 64);
		Assert.Throws<NeuMatExDecoderMismatchException>(() => NeuMatExCompiler.Deserialize(j.ToString(), dec));
	}

	[Test]
	public void Reload_IntoDifferentDecoder_FailsClosed() {
		var decA = new NeuMatExEvalDecoder(21);
		var decB = new NeuMatExEvalDecoder(22);
		NeuMatExCompileResult c = NeuMatExCompiler.Compile(NeuMatExRelightHarness.CreateSyntheticRequest(), decA);
		string json = NeuMatExCompiler.Serialize(c.Package);
		Assert.Throws<NeuMatExDecoderMismatchException>(() => NeuMatExCompiler.Deserialize(json, decB));
	}

	[Test]
	public void Reload_LatestOrEmptyDecoderId_FailsLoad() {
		var dec = new NeuMatExEvalDecoder(21);
		NeuMatExCompileResult c = NeuMatExCompiler.Compile(NeuMatExRelightHarness.CreateSyntheticRequest(), dec);
		var j = JObject.Parse(NeuMatExCompiler.Serialize(c.Package));
		j["decoder_id"] = "latest";
		j["latent_space_id"] = "latest";
		Assert.Throws<ArgumentException>(() => NeuMatExCompiler.Deserialize(j.ToString(), dec));
	}

	[Test]
	public void Relight_TwoLights_PassesHarness_WithSpecularNotAbsorbed() {
		var dec = new NeuMatExEvalDecoder(31);
		NeuMatExCompileResult c = NeuMatExCompiler.Compile(NeuMatExRelightHarness.CreateSyntheticRequest(), dec);
		Assert.That(c.Ok, Is.True, c.Error);

		NeuMatExRelightReport report = NeuMatExRelightHarness.Run(c.Package, dec);
		Assert.That(report.Passed, Is.True, string.Join("; ", report.Failures));
		Assert.That(report.SpecularOnlyHighlightMax, Is.GreaterThan(NeuMatExRelightHarness.SpecularAbsorbEpsilon));
		Assert.That(report.HighlightSpecularMax, Is.GreaterThan(report.OffHighlightSpecularMax));
		Assert.That(report.RoundTripMaxAbsError, Is.LessThanOrEqualTo(NeuMatExRelightHarness.RoundTripTolerance));
	}

	[Test]
	public void Relight_BakedSpecularAbsorbedIntoBaseColor_FailsHarness() {
		// Negative case: specular lobes zeroed, i.e. the look was baked away. The harness must report a failure.
		var dec = new NeuMatExEvalDecoder(31);
		var req = NeuMatExRelightHarness.CreateSyntheticRequest();
		req.Analytical.LobeWeights = new double[] { 0, 0, 0, 0, 0, 0, 0, 0 };
		NeuMatExCompileResult c = NeuMatExCompiler.Compile(req, dec);
		Assert.That(c.Ok, Is.True, c.Error);

		NeuMatExRelightReport report = NeuMatExRelightHarness.Run(c.Package, dec);
		Assert.That(report.Passed, Is.False);
		Assert.That(string.Join(" ", report.Failures), Does.Contain("absorbed"));
	}

	[Test]
	public void Pipeline_CompileSerializeReloadRelight_EndToEnd() {
		// Integration-level evidence for the chain: compile -> package JSON -> reload -> render -> gates.
		var dec = new NeuMatExEvalDecoder(77);
		NeuMatExCompileResult c = NeuMatExCompiler.Compile(NeuMatExRelightHarness.CreateSyntheticRequest(), dec);
		Assert.That(c.Ok, Is.True, c.Error);
		string json = NeuMatExCompiler.Serialize(c.Package);
		Assert.That(json, Does.Contain(NeuMatExMaterialPackage.SchemaId));
		Assert.That(json, Does.Contain(dec.DecoderId));

		NeuMatExRelightReport report = NeuMatExRelightHarness.Run(NeuMatExCompiler.Deserialize(json, dec), dec);
		Assert.That(report.Passed, Is.True, string.Join("; ", report.Failures));
		Assert.That(report.RenderBackend, Does.Contain("analytical"));
	}
}
