using System;
using NUnit.Framework;
using spz.NeuMatEx;

// NeuMatEx_REV T12 / R210. Fail-closed fixture vs worker. No HLSL bit-identity. No Table 5/A.4 mix.
public sealed class NeuMatExShaderBitMatchContractTests {

	static NeuMatExVec3 UnitZ => new NeuMatExVec3(0.0, 0.0, 1.0);

	static NeuMatExShaderBitMatchJob Job(INeuMatExBoundDecoder dec, string dtype = NeuMatExShaderBitMatchFixture.EvalDtypeFp64) {
		return new NeuMatExShaderBitMatchJob {
			Decoder = dec,
			Latent6 = new double[] { 0.1, -0.2, 0.3, 0.05, 0.0, -0.1 },
			Wi = UnitZ,
			Wo = UnitZ,
			EvalDtype = dtype,
			ViewportCaption = NeuMatExShaderBitMatchFixture.ViewportLabel
		};
	}

	[Test]
	public void Run_MissingWorker_FailsClosed_LogsPackingAndIds() {
		var dec = new NeuMatExEvalDecoder(12);
		NeuMatExShaderBitMatchResult r = NeuMatExShaderBitMatchFixture.Run(Job(dec));
		Assert.That(r.Matched, Is.False);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.MayClaimNeuralPathTrace, Is.False);
		Assert.That(r.DecoderId, Is.EqualTo(dec.DecoderId));
		Assert.That(r.CoordFrame, Is.EqualTo(NeuMatExMaterialPackage.CoordFrame));
		Assert.That(r.Packing, Is.EqualTo(NeuMatExShaderBitMatchFixture.PackingLog));
		Assert.That(r.ManifestJson, Does.Contain("decoder_id"));
		Assert.That(r.ManifestJson, Does.Contain("coord_frame"));
		Assert.That(r.ManifestJson, Does.Contain("[l0..l5, wi, wo]"));
		Assert.That(r.ManifestJson, Does.Contain("[fr,fg,fb,T,R]"));
		Assert.That(r.ViewportLabel, Is.EqualTo("worker preview"));
		Assert.That(r.Error, Does.Contain("MUST NOT claim neural path-trace"));
	}

	[Test]
	public void HostSelf_IsNotAWorker_CannotClaimNeuralPathTrace() {
		var dec = new NeuMatExEvalDecoder(12);
		NeuMatExShaderBitMatchJob job = Job(dec);
		job.WorkerKind = NeuMatExShaderBitMatchFixture.WorkerKindHostSelf;
		NeuMatExShaderBitMatchResult r = NeuMatExShaderBitMatchFixture.Run(job);
		Assert.That(r.Matched, Is.False);
		Assert.That(r.MayClaimNeuralPathTrace, Is.False);
		Assert.That(r.Error, Does.Contain("not a worker"));
	}

	[Test]
	public void CudaWorker_WithoutSamples_FailsClosed() {
		var dec = new NeuMatExEvalDecoder(12);
		NeuMatExShaderBitMatchJob job = Job(dec);
		job.WorkerKind = NeuMatExShaderBitMatchFixture.WorkerKindCuda;
		NeuMatExShaderBitMatchResult r = NeuMatExShaderBitMatchFixture.Run(job);
		Assert.That(r.Matched, Is.False);
		Assert.That(r.MayClaimNeuralPathTrace, Is.False);
		Assert.That(r.Error, Does.Contain("WorkerOutput5"));
	}

	[Test]
	public void Fp32_DoesNotReuseT2DoubleDecoderId() {
		var dec = new NeuMatExEvalDecoder(99);
		string fp32 = NeuMatExShaderBitMatchFixture.ComputeFp32AdaptationId(dec.DecoderId, NeuMatExEvalDecoder.ArchTag);
		Assert.That(fp32, Is.Not.EqualTo(dec.DecoderId));
		Assert.DoesNotThrow(() => NeuMatExShaderBitMatchFixture.RequireFp32DoesNotReuseT2Id(fp32, dec.DecoderId));
		Assert.Throws<InvalidOperationException>(
			() => NeuMatExShaderBitMatchFixture.RequireFp32DoesNotReuseT2Id(dec.DecoderId, dec.DecoderId));

		NeuMatExShaderBitMatchResult r = NeuMatExShaderBitMatchFixture.Run(Job(dec, NeuMatExShaderBitMatchFixture.EvalDtypeFp32));
		Assert.That(r.EvalDtype, Is.EqualTo("fp32"));
		Assert.That(r.ArchTag, Does.Contain("fp32"));
		Assert.That(r.DecoderId, Is.Not.EqualTo(dec.DecoderId));
		Assert.That(r.DecoderId, Is.EqualTo(fp32));
		Assert.That(r.MayClaimNeuralPathTrace, Is.False);
	}

	[Test]
	public void ForbiddenCaptions_AreRejected() {
		Assert.That(NeuMatExShaderBitMatchFixture.ContainsForbiddenCaption("neural path-trace"), Is.True);
		Assert.That(NeuMatExShaderBitMatchFixture.ContainsForbiddenCaption("Neural PT"), Is.True);
		Assert.That(NeuMatExShaderBitMatchFixture.ContainsForbiddenCaption("real-time NeuMatEx"), Is.True);
		Assert.That(NeuMatExShaderBitMatchFixture.ContainsForbiddenCaption("RTX path tracer"), Is.True);
		Assert.That(NeuMatExShaderBitMatchFixture.ContainsForbiddenCaption(NeuMatExShaderBitMatchFixture.ViewportLabel), Is.False);
		Assert.Throws<ArgumentException>(() => NeuMatExShaderBitMatchFixture.ViewportCaptionOrFail("neural path-trace"));
		Assert.Throws<ArgumentException>(() => NeuMatExShaderBitMatchFixture.ViewportCaptionOrFail("preview"));
		Assert.That(NeuMatExShaderBitMatchFixture.ViewportCaptionOrFail("worker preview"), Is.EqualTo("worker preview"));
	}

	[Test]
	public void Run_ForbiddenViewportCaption_Fails() {
		var dec = new NeuMatExEvalDecoder(1);
		NeuMatExShaderBitMatchJob job = Job(dec);
		job.ViewportCaption = "neural PT";
		NeuMatExShaderBitMatchResult r = NeuMatExShaderBitMatchFixture.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.MayClaimNeuralPathTrace, Is.False);
		Assert.That(r.Error, Does.Contain("Forbidden"));
	}

	[Test]
	public void Hlsl_ClaimingBitIdentity_Fails() {
		Assert.Throws<InvalidOperationException>(
			() => NeuMatExShaderBitMatchFixture.RefuseHlslBitIdentity("// bit-identical decoder"));
		var dec = new NeuMatExEvalDecoder(2);
		NeuMatExShaderBitMatchJob job = Job(dec);
		job.ProposedHlsl = "float4 main() { return 0; } // bitwise match";
		NeuMatExShaderBitMatchResult r = NeuMatExShaderBitMatchFixture.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("bit-identity"));
	}

	[Test]
	public void MixTable5AndA4_Fails() {
		Assert.Throws<InvalidOperationException>(() =>
			NeuMatExShaderBitMatchFixture.RefuseTable5A4Mix(
				NeuMatExDecoderGuard.HashScopeA4ThreeNet,
				NeuMatExDecoderGuard.HashScopeTable5ThreeNet));
		Assert.DoesNotThrow(() =>
			NeuMatExShaderBitMatchFixture.RefuseTable5A4Mix(
				NeuMatExDecoderGuard.HashScopeTable5ThreeNet,
				NeuMatExDecoderGuard.HashScopeTable5ThreeNet));
	}

	[Test]
	public void Table5Job_DoesNotUseA4Layout() {
		var t5 = NeuMatExThreeNetBackend.CreateTable5(21);
		var a4 = new NeuMatExThreeNetBackend(21);
		Assert.That(t5.DecoderId, Is.Not.EqualTo(a4.DecoderId));
		NeuMatExShaderBitMatchResult r = NeuMatExShaderBitMatchFixture.Run(Job(t5));
		Assert.That(r.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeTable5ThreeNet));
		Assert.That(r.LayoutName, Is.EqualTo(NeuMatExThreeNetBackend.DecoderLayoutTable5));
		Assert.That(r.LayoutName, Is.Not.EqualTo(NeuMatExThreeNetBackend.DecoderLayout));
		Assert.That(r.MayClaimNeuralPathTrace, Is.False);
	}

	[Test]
	public void A4Job_DoesNotUseTable5Layout() {
		var a4 = new NeuMatExThreeNetBackend(21);
		NeuMatExShaderBitMatchResult r = NeuMatExShaderBitMatchFixture.Run(Job(a4));
		Assert.That(r.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeA4ThreeNet));
		Assert.That(r.LayoutName, Is.EqualTo(NeuMatExThreeNetBackend.DecoderLayout));
		Assert.That(r.MayClaimNeuralPathTrace, Is.False);
	}

	[Test]
	public void Manifest_WritesHostAtolRtol_AsUnresolvedPaper() {
		var dec = new NeuMatExEvalDecoder(7);
		NeuMatExShaderBitMatchResult r = NeuMatExShaderBitMatchFixture.Run(Job(dec));
		Assert.That(r.Atol, Is.EqualTo(NeuMatExShaderBitMatchFixture.HostAtol));
		Assert.That(r.Rtol, Is.EqualTo(NeuMatExShaderBitMatchFixture.HostRtol));
		Assert.That(r.ManifestJson, Does.Contain("atol_rtol_source"));
		Assert.That(r.ManifestJson, Does.Contain("unresolved"));
		Assert.That(r.ManifestJson, Does.Contain("may_claim_neural_path_trace\":false"));
	}

	[Test]
	public void InjectedCudaMatch_StillCannotClaimInThisSlice() {
		var dec = new NeuMatExEvalDecoder(12);
		NeuMatExEvalOutput o = dec.Forward(
			new double[] { 0.1, -0.2, 0.3, 0.05, 0.0, -0.1 }, UnitZ, UnitZ);
		NeuMatExShaderBitMatchJob job = Job(dec);
		job.WorkerKind = NeuMatExShaderBitMatchFixture.WorkerKindCuda;
		job.WorkerOutput5 = new[] { o.FNeu.X, o.FNeu.Y, o.FNeu.Z, o.TNeu, o.RNeu };
		NeuMatExShaderBitMatchResult r = NeuMatExShaderBitMatchFixture.Run(job);
		Assert.That(r.MayClaimNeuralPathTrace, Is.False, "no real CUDA worker in this slice");
		Assert.That(r.Error, Does.Contain("CUDA worker"));
	}

	// Loop 30 (b9): NaN wi/wo must fail closed, not be silently replaced by the (0,0,1) default.
	[Test]
	public void Q_Loop30_NonFiniteWi_FailsClosed_NotDefaulted() {
		var dec = new NeuMatExEvalDecoder(12);
		NeuMatExShaderBitMatchJob job = Job(dec);
		job.Wi = new NeuMatExVec3(double.NaN, 0.0, 0.0);
		NeuMatExShaderBitMatchResult r = NeuMatExShaderBitMatchFixture.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("finite"));
		Assert.That(string.IsNullOrEmpty(r.ManifestJson), Is.True, "must not build a result from a substituted direction");
	}

	[Test]
	public void Q_Loop30_NonFiniteWo_FailsClosed_NotDefaulted() {
		var dec = new NeuMatExEvalDecoder(12);
		NeuMatExShaderBitMatchJob job = Job(dec);
		job.Wo = new NeuMatExVec3(0.0, double.PositiveInfinity, 0.0);
		NeuMatExShaderBitMatchResult r = NeuMatExShaderBitMatchFixture.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("finite"));
	}
}
