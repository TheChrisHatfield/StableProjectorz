using System;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV Path A bake (R20 / R30 / R55 / R57 / R209). Not T3 reopen. Not R208 train.
public sealed class NeuMatExPathABakeContractTests {

	static NeuMatExCompileRequest Req() => NeuMatExRelightHarness.CreateSyntheticRequest();

	[Test]
	public void BakeAgainstEvalOnly_FailsClosed() {
		var eval = new NeuMatExEvalDecoder(11);
		NeuMatExCompileResult r = NeuMatExPathABaker.BakeAgainstEvalOnly(Req(), eval);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Package, Is.Null);
		Assert.That(r.Error, Does.Contain("eval_only"));
	}

	[Test]
	public void EncoderDump_FailsRequirePathA() {
		var net = new NeuMatExThreeNetBackend(21);
		NeuMatExMaterialPackage dump = NeuMatExPathABaker.EncoderDump(Req(), net);
		Assert.That(dump.Provenance, Does.StartWith(NeuMatExPathABaker.EncoderDumpProvenancePrefix));
		Assert.Throws<ArgumentException>(() => NeuMatExPathABaker.RequirePathA(dump));
	}

	[Test]
	public void T3Slice_FailsRequirePathA() {
		var eval = new NeuMatExEvalDecoder(7);
		NeuMatExCompileResult c = NeuMatExCompiler.Compile(Req(), eval);
		Assert.That(c.Ok, Is.True, c.Error);
		Assert.Throws<ArgumentException>(() => NeuMatExPathABaker.RequirePathA(c.Package));
	}

	[Test]
	public void Bake_WritesPathAPackage_FrozenThreeNet_UnchangedRhoAndNormal() {
		var net = new NeuMatExThreeNetBackend(21);
		string id = net.DecoderId;
		string fp = net.Fingerprint;
		NeuMatExCompileRequest req = Req();
		NeuMatExVec3 rho = req.BaseColor;
		NeuMatExVec3 nrm = req.Normal;
		double[] init = (double[])req.SpecularLatent.Clone();

		NeuMatExCompileResult r = NeuMatExPathABaker.Bake(req, net);
		Assert.That(r.Ok, Is.True, r.Error);
		NeuMatExPathABaker.RequirePathA(r.Package);

		Assert.That(r.Package.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeA4ThreeNet));
		Assert.That(r.Package.DecoderLayout, Is.EqualTo(NeuMatExThreeNetBackend.DecoderLayout));
		Assert.That(r.Package.DecoderId, Is.EqualTo(id));
		Assert.That(net.Fingerprint, Is.EqualTo(fp), "decoder weights must stay frozen");
		Assert.That(r.Package.BakeSteps, Is.EqualTo(NeuMatExPathABaker.MvpBakeSteps));
		Assert.That(r.Package.BakeSteps, Is.Not.EqualTo(NeuMatExPathABaker.PaperMaterialOptSteps));
		Assert.That(r.Package.Provenance, Does.Contain("0.95/0.04/0.01"));
		Assert.That(r.Package.Provenance, Does.Contain("adaptation"));
		Assert.That(r.Package.BaseColor.X, Is.EqualTo(rho.X));
		Assert.That(r.Package.BaseColor.Y, Is.EqualTo(rho.Y));
		Assert.That(r.Package.BaseColor.Z, Is.EqualTo(rho.Z));
		Assert.That(r.Package.Normal.X, Is.EqualTo(nrm.X));
		Assert.That(r.Package.Normal.Y, Is.EqualTo(nrm.Y));
		Assert.That(r.Package.Normal.Z, Is.EqualTo(nrm.Z));
		Assert.That(r.FurnaceMaxAlbedo, Is.LessThanOrEqualTo(1.0 + NeuMatExCompiler.FurnaceTolerance));
		Assert.That(net.SampleForwardCalls, Is.EqualTo(0));
		CollectionAssert.AreNotEqual(init, r.Package.SpecularLatent);
	}

	[Test]
	public void Bake_RoundTrip_FullLoad_OnThreeNet() {
		var net = new NeuMatExThreeNetBackend(33);
		NeuMatExCompileResult r = NeuMatExPathABaker.Bake(Req(), net);
		Assert.That(r.Ok, Is.True, r.Error);
		string json = NeuMatExCompiler.Serialize(r.Package);
		JObject j = JObject.Parse(json);
		Assert.That((string)j["hash_scope"], Is.EqualTo("a4_three_net"));
		Assert.That((string)j["decoder_layout"], Is.EqualTo("a4_extract"));
		Assert.That((string)j["profile"], Is.EqualTo("mvp"));
		NeuMatExMaterialPackage back = NeuMatExCompiler.DeserializeFull(json, net);
		NeuMatExPathABaker.RequirePathA(back);
		Assert.That(back.DecoderId, Is.EqualTo(net.DecoderId));
		Assert.That(back.BakeSteps, Is.EqualTo(NeuMatExPathABaker.MvpBakeSteps));
	}

	[Test]
	public void ThreeNet_DecoderId_DiffersFromEvalOnlySameSeed() {
		var eval = new NeuMatExEvalDecoder(21);
		var net = new NeuMatExThreeNetBackend(21);
		Assert.That(net.DecoderId, Is.Not.EqualTo(eval.DecoderId));
		Assert.That(net.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeA4ThreeNet));
		Assert.That(eval.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeEvalOnly));
	}

	[Test]
	public void BakeA4_NullBinding_Fails_NoTable5() {
		NeuMatExCompileResult r = NeuMatExPathABaker.BakeA4(Req(), null);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("A4Binding"));
		Assert.That(r.Error, Does.Contain("Table 5"));
	}

	[Test]
	public void BakeA4_CreateTable5_CannotObtainA4Binding() {
		var t5 = NeuMatExThreeNetBackend.CreateTable5(21);
		NeuMatExExtractThreeNetResult bind = NeuMatExExtractThreeNetTrain.BindA4(t5);
		Assert.That(bind.Ok, Is.False);
		Assert.That(bind.Binding, Is.Null);
		NeuMatExCompileResult r = NeuMatExPathABaker.BakeA4(Req(), bind.Binding);
		Assert.That(r.Ok, Is.False);
	}

	[Test]
	public void Lambdas_MatchR57() {
		Assert.That(NeuMatExPathABaker.LambdaF, Is.EqualTo(0.95).Within(1e-12));
		Assert.That(NeuMatExPathABaker.LambdaT, Is.EqualTo(0.04).Within(1e-12));
		Assert.That(NeuMatExPathABaker.LambdaR, Is.EqualTo(0.01).Within(1e-12));
	}
}
