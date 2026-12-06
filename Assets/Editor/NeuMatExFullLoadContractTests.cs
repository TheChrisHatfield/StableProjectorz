using System;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV T3b full-load gates (R201, R205). MUST NOT reopen T3 as failed.
// Full load refuses bare hex, profile=paper on eval_only, missing profile on three-net,
// coord_frame mismatch, and non-unit omega on neural eval.
public sealed class NeuMatExFullLoadContractTests {

	static JObject CompiledJson(out NeuMatExEvalDecoder dec) {
		dec = new NeuMatExEvalDecoder(21);
		NeuMatExCompileResult c = NeuMatExCompiler.Compile(NeuMatExRelightHarness.CreateSyntheticRequest(), dec);
		Assert.That(c.Ok, Is.True, c.Error);
		return JObject.Parse(NeuMatExCompiler.Serialize(c.Package));
	}

	[Test]
	public void Compile_PersistsHashScopeEvalOnly_AndEvalSeed() {
		var dec = new NeuMatExEvalDecoder(11);
		NeuMatExCompileResult c = NeuMatExCompiler.Compile(NeuMatExRelightHarness.CreateSyntheticRequest(), dec);
		Assert.That(c.Ok, Is.True, c.Error);
		Assert.That(c.Package.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeEvalOnly));
		Assert.That(c.Package.EvalSeed, Is.EqualTo(dec.Seed));
		string json = NeuMatExCompiler.Serialize(c.Package);
		Assert.That(json, Does.Contain("\"hash_scope\""));
		Assert.That(json, Does.Contain("eval_only"));
		Assert.That(json, Does.Contain("eval_seed"));
		NeuMatExMaterialPackage back = NeuMatExCompiler.Deserialize(json, dec);
		Assert.That(back.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeEvalOnly));
		Assert.That(back.EvalSeed, Is.EqualTo(dec.Seed));
	}

	[Test]
	public void SliceLoad_MissingHashScope_DefaultsEvalOnly() {
		JObject j = CompiledJson(out NeuMatExEvalDecoder dec);
		j.Remove("hash_scope");
		j.Remove("eval_seed");
		NeuMatExMaterialPackage p = NeuMatExCompiler.Deserialize(j.ToString(), dec);
		Assert.That(p.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeEvalOnly));
		Assert.That(p.EvalSeed, Is.Null);
	}

	[Test]
	public void FullLoad_HappyPath_Succeeds_AndDoesNotBreakT3SliceDeserialize() {
		// T3b: extra gates after the slice. T3 Deserialize + two-light harness MUST still pass.
		JObject j = CompiledJson(out NeuMatExEvalDecoder dec);
		NeuMatExMaterialPackage full = NeuMatExCompiler.DeserializeFull(j.ToString(), dec);
		NeuMatExMaterialPackage slice = NeuMatExCompiler.Deserialize(j.ToString(), dec);
		Assert.That(full.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeEvalOnly));
		Assert.That(slice.DecoderId, Is.EqualTo(full.DecoderId));
		NeuMatExRelightReport report = NeuMatExRelightHarness.Run(slice, dec);
		Assert.That(report.Passed, Is.True, string.Join("; ", report.Failures));
	}

	[Test]
	public void FullLoad_BareHexDecoderId_Fails() {
		JObject j = CompiledJson(out NeuMatExEvalDecoder dec);
		string hex = dec.DecoderId.Substring("sha256:".Length);
		j["decoder_id"] = hex;
		j["latent_space_id"] = hex;
		Assert.Throws<ArgumentException>(() => NeuMatExCompiler.DeserializeFull(j.ToString(), dec));
	}

	[Test]
	public void FullLoad_ProfilePaperOnEvalOnly_Fails() {
		JObject j = CompiledJson(out NeuMatExEvalDecoder dec);
		j["profile"] = "paper";
		Assert.Throws<ArgumentException>(() => NeuMatExCompiler.DeserializeFull(j.ToString(), dec));
	}

	[Test]
	public void FullLoad_MissingProfileOnThreeNet_Fails() {
		JObject j = CompiledJson(out NeuMatExEvalDecoder dec);
		j["hash_scope"] = NeuMatExDecoderGuard.HashScopeA4ThreeNet;
		j.Remove("profile");
		Assert.Throws<ArgumentException>(() => NeuMatExCompiler.DeserializeFull(j.ToString(), dec));
	}

	[Test]
	public void FullLoad_CoordFrameMismatch_Fails() {
		JObject j = CompiledJson(out NeuMatExEvalDecoder dec);
		j["coord_frame"] = "world_y_up";
		Assert.Throws<ArgumentException>(() => NeuMatExCompiler.DeserializeFull(j.ToString(), dec));
	}

	[Test]
	public void NeuralEval_NonUnitOmega_Fails() {
		var dec = new NeuMatExEvalDecoder(3);
		double[] latent = { 0.1, 0.2, 0.3, 0.4, 0.5, 0.6 };
		var unit = new NeuMatExVec3(0, 0, 1);
		var scaled = new NeuMatExVec3(0, 0, 2);
		Assert.Throws<ArgumentException>(() => dec.Forward(latent, scaled, unit));
		Assert.Throws<ArgumentException>(() => dec.Forward(latent, unit, scaled));
	}

	// Loop 16 (b9): a non-finite specular latent must not pass Compile or Deserialize.
	[Test]
	public void Q_Loop16_CompileRefusesNonFiniteLatent() {
		var dec = new NeuMatExEvalDecoder(21);
		NeuMatExCompileRequest req = NeuMatExRelightHarness.CreateSyntheticRequest();
		req.SpecularLatent[2] = double.NaN;
		NeuMatExCompileResult c = NeuMatExCompiler.Compile(req, dec);
		Assert.That(c.Ok, Is.False);
		Assert.That(c.Package, Is.Null);
		Assert.That(c.Error, Does.Contain("finite"));
	}

	[Test]
	public void Q_Loop16_DeserializeRefusesNonFiniteLatent() {
		JObject j = CompiledJson(out NeuMatExEvalDecoder dec);
		j["specular_latent"][1] = new JValue(double.NaN);
		Assert.Throws<ArgumentException>(() => NeuMatExCompiler.Deserialize(j.ToString(), dec));
	}

	[Test]
	public void Q_Loop16_DeserializeRefusesZeroNormal() {
		JObject j = CompiledJson(out NeuMatExEvalDecoder dec);
		j["normal"] = new JArray(0.0, 0.0, 0.0);
		Assert.Throws<ArgumentException>(() => NeuMatExCompiler.Deserialize(j.ToString(), dec));
	}
}
