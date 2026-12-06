using System;
using NUnit.Framework;
using spz.NeuMatEx;

// NeuMatEx_REV T2 contract tests (spec R1, R3, R51, R91; tasks.md T2).
// The decoder is untrained (seeded random weights). These tests prove I/O shape, identity, and fail-loud behaviour,
// NOT decoder accuracy (R117: random weights are not a paper decoder).
public sealed class NeuMatExNeuralBackendContractTests {

	static NeuMatExVec3 Unit(double x, double y, double z) => new NeuMatExVec3(x, y, z).Normalize();

	[Test]
	public void DecoderVersionId_IsSetAsContentHash() {
		var dec = new NeuMatExEvalDecoder(1234);
		Assert.That(dec.DecoderId, Does.StartWith("sha256:"));
		Assert.That(dec.DecoderId.Length, Is.EqualTo("sha256:".Length + 64));
		Assert.That(dec.DecoderId, Is.Not.EqualTo("latest"));
	}

	[Test]
	public void DecoderVersionId_IsDeterministicForSeed_AndDiffersAcrossSeeds() {
		var a = new NeuMatExEvalDecoder(42);
		var b = new NeuMatExEvalDecoder(42);
		var c = new NeuMatExEvalDecoder(43);
		Assert.That(a.DecoderId, Is.EqualTo(b.DecoderId));
		Assert.That(a.DecoderId, Is.Not.EqualTo(c.DecoderId));
	}

	[Test]
	public void CompiledMaterial_CarriesDecoderVersionId() {
		var dec = new NeuMatExEvalDecoder(7);
		NeuMatExCompileResult r = NeuMatExCompiler.Compile(NeuMatExRelightHarness.CreateSyntheticRequest(), dec);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.Package.DecoderId, Is.EqualTo(dec.DecoderId));
		Assert.That(r.Package.LatentSpaceId, Is.EqualTo(dec.DecoderId));
	}

	[Test]
	public void EvalForward_ShapesMatchTrmEvalIO_FNeuTNeuRNeu() {
		Assert.That(NeuMatExEvalDecoder.InputDim, Is.EqualTo(12), "latent 6 + wi 3 + wo 3");
		Assert.That(NeuMatExEvalDecoder.OutputDim, Is.EqualTo(5), "f_rgb 3 + T 1 + R 1");
		var dec = new NeuMatExEvalDecoder(99);
		double[] latent = { 0.1, -0.2, 0.3, 0.05, 0.0, -0.1 };
		NeuMatExEvalOutput o = dec.Forward(latent, Unit(0.2, 0.1, 1.0), Unit(-0.3, 0.4, 0.9));
		Assert.That(o.FNeu.IsFinite, Is.True);
		Assert.That(double.IsFinite(o.TNeu), Is.True);
		Assert.That(double.IsFinite(o.RNeu), Is.True);
		Assert.That(o.FNeu.X, Is.GreaterThanOrEqualTo(0.0));
		Assert.That(o.TNeu, Is.GreaterThanOrEqualTo(0.0));
		Assert.That(o.RNeu, Is.GreaterThanOrEqualTo(0.0));
	}

	[Test]
	public void EvalForward_RejectsNonUnitDirections() {
		var dec = new NeuMatExEvalDecoder(3);
		double[] latent = { 0.1, 0.2, 0.3, 0.4, 0.5, 0.6 };
		Assert.Throws<ArgumentException>(() => dec.Forward(latent, new NeuMatExVec3(0, 0, 2), Unit(0, 0, 1)));
	}

	[Test]
	public void EvalForward_RejectsWrongInputLength() {
		var dec = new NeuMatExEvalDecoder(3);
		Assert.Throws<ArgumentException>(() => dec.Forward(new double[11]));
		Assert.Throws<ArgumentException>(() => dec.Forward(new double[5], Unit(0, 0, 1), Unit(0, 0, 1)));
	}

	[Test]
	public void EvalForward_StaysFiniteOverRandomInputs_WithRandomWeights() {
		var dec = new NeuMatExEvalDecoder(2024);
		var rng = new Random(5);
		for (int i = 0; i < 500; i++) {
			double[] latent = new double[6];
			for (int k = 0; k < 6; k++) latent[k] = rng.NextDouble() * 0.2 - 0.1; // jitter-scale latents (R90)
			NeuMatExVec3 wi = Unit(rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() + 0.05);
			NeuMatExVec3 wo = Unit(rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() + 0.05);
			NeuMatExEvalOutput o = dec.Forward(latent, wi, wo);
			Assert.That(o.FNeu.IsFinite, Is.True, "sample " + i);
			Assert.That(double.IsFinite(o.TNeu), Is.True, "sample " + i);
			Assert.That(double.IsFinite(o.RNeu), Is.True, "sample " + i);
		}
	}

	[Test]
	public void EvalTexel_ReadsLatentBufferBoundToSameDecoder() {
		var dec = new NeuMatExEvalDecoder(5);
		var buf = new NeuMatExLatentBuffer(dec.DecoderId, new double[] { 0.1, 0.2, 0.3, 0.4, 0.5, 0.6, -0.1, 0, 0.1, 0.2, 0.3, 0.4 });
		Assert.That(buf.TexelCount, Is.EqualTo(2));
		NeuMatExEvalOutput fromBuffer = dec.EvaluateTexel(buf, 0, Unit(0, 0, 1), Unit(0.3, 0, 1));
		NeuMatExEvalOutput direct = dec.Forward(new double[] { 0.1, 0.2, 0.3, 0.4, 0.5, 0.6 }, Unit(0, 0, 1), Unit(0.3, 0, 1));
		Assert.That(fromBuffer.FNeu.X, Is.EqualTo(direct.FNeu.X).Within(1e-12));
		Assert.That(fromBuffer.TNeu, Is.EqualTo(direct.TNeu).Within(1e-12));
	}

	[Test]
	public void MixingLatentBuffers_AcrossDecoderIds_Throws() {
		var decA = new NeuMatExEvalDecoder(1);
		var decB = new NeuMatExEvalDecoder(2);
		var a = new NeuMatExLatentBuffer(decA.DecoderId, new double[6]);
		var b = new NeuMatExLatentBuffer(decB.DecoderId, new double[6]);
		Assert.Throws<NeuMatExDecoderMismatchException>(() => NeuMatExLatentBuffer.Blend(a, b, 0.5, 0.5));
	}

	[Test]
	public void EvaluatingBufferFromAnotherDecoder_Throws() {
		var decA = new NeuMatExEvalDecoder(1);
		var decB = new NeuMatExEvalDecoder(2);
		var bufB = new NeuMatExLatentBuffer(decB.DecoderId, new double[6]);
		Assert.Throws<NeuMatExDecoderMismatchException>(() =>
			decA.EvaluateTexel(bufB, 0, Unit(0, 0, 1), Unit(0, 0, 1)));
	}

	[Test]
	public void BlendSameDecoderId_Succeeds() {
		var dec = new NeuMatExEvalDecoder(1);
		var a = new NeuMatExLatentBuffer(dec.DecoderId, new double[] { 1, 1, 1, 1, 1, 1 });
		var b = new NeuMatExLatentBuffer(dec.DecoderId, new double[] { 3, 3, 3, 3, 3, 3 });
		NeuMatExLatentBuffer m = NeuMatExLatentBuffer.Blend(a, b, 0.5, 0.5);
		Assert.That(m.DecoderId, Is.EqualTo(dec.DecoderId));
		Assert.That(m.ReadTexel(0)[0], Is.EqualTo(2.0).Within(1e-12));
	}

	[Test]
	public void DecoderId_EmptyOrLatest_FailsLoud() {
		Assert.Throws<ArgumentException>(() => NeuMatExDecoderGuard.RequireUsableId(string.Empty));
		Assert.Throws<ArgumentException>(() => NeuMatExDecoderGuard.RequireUsableId("  "));
		Assert.Throws<ArgumentException>(() => NeuMatExDecoderGuard.RequireUsableId("latest"));
		Assert.Throws<ArgumentException>(() => new NeuMatExLatentBuffer("latest", new double[6]));
	}

	// Loop 18 (b9): a non-finite latent must not come back as a NaN radiance, and must not enter a buffer.
	[Test]
	public void Q_Loop18_Forward_RefusesNonFiniteLatent() {
		var net = new NeuMatExEvalDecoder(21);
		var latent = new double[6];
		latent[3] = double.NaN;
		var wi = new NeuMatExVec3(0.0, 0.0, 1.0);
		Assert.Throws<ArgumentException>(() => net.Forward(latent, wi, wi));
	}

	[Test]
	public void Q_Loop18_LatentBuffer_RefusesNonFiniteTexel() {
		var values = new double[6];
		values[0] = double.PositiveInfinity;
		Assert.Throws<ArgumentException>(() => new NeuMatExLatentBuffer("sha256:" + new string('a', 64), values));
	}

	[Test]
	public void Q_Loop18_Forward_FiniteLatent_StillEvaluates() {
		var net = new NeuMatExEvalDecoder(21);
		var latent = new double[6];
		var wi = new NeuMatExVec3(0.0, 0.0, 1.0);
		NeuMatExEvalOutput o = net.Forward(latent, wi, wi);
		Assert.That(double.IsFinite(o.FNeu.X), Is.True);
	}

	// Loop 34 (b9): a failed sidecar load must not leave new eval weights under the old DecoderId.
	[Test]
	public void Q_Loop34_LoadExported_BadAlbedo_RollsBackEvalAndKeepsDecoderId() {
		var target = new NeuMatExThreeNetBackend(41);
		var donor = new NeuMatExThreeNetBackend(42);
		string idBefore = target.DecoderId;
		var latent = new double[] { 0.1, 0.2, 0.3, 0.4, 0.5, 0.6 };
		var wi = new NeuMatExVec3(0.0, 0.0, 1.0);
		NeuMatExEvalOutput before = target.EvalForward(latent, wi, wi);

		donor.CopyEvalWeights(out double[][] evalW, out double[][] evalB);
		donor.CopySampleWeights(out double[][] sW, out double[][] sB);
		donor.CopyAlbedoWeights(out double[][] aW, out double[][] aB);
		var truncated = new double[aW.Length - 1][];
		Array.Copy(aW, truncated, truncated.Length);

		Assert.Throws<ArgumentException>(() => target.LoadExported(evalW, evalB, sW, sB, truncated, aB));
		Assert.That(target.DecoderId, Is.EqualTo(idBefore));
		NeuMatExEvalOutput after = target.EvalForward(latent, wi, wi);
		Assert.That(after.FNeu.X, Is.EqualTo(before.FNeu.X));
		Assert.That(after.TNeu, Is.EqualTo(before.TNeu));
	}

	// Loop 34 (b9): a short or non-finite three-net input must fail loud, not read the weight matrix with a wrong stride.
	[Test]
	public void Q_Loop34_ThreeNetForward_BadInput_Throws() {
		var net = new NeuMatExThreeNetBackend(43);
		Assert.Throws<ArgumentException>(() => net.AlbedoForward(new double[5]));
		Assert.Throws<ArgumentException>(() => net.SampleForward(new double[13]));
		var nan = new double[NeuMatExEvalDecoder.InputDim];
		nan[2] = double.NaN;
		Assert.Throws<ArgumentException>(() => net.AlbedoForward(nan));
		Assert.That(net.AlbedoForward(new double[NeuMatExEvalDecoder.InputDim]).Length, Is.EqualTo(3));
	}
}
