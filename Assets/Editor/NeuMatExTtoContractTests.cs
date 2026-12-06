using System;
using NUnit.Framework;
using spz.NeuMatEx;

// NeuMatEx_REV T6 TTO freeze map (R6, R8, R97, R202). EditMode stub. Not NVDiffRecMC. Not R208/R212 train.

public sealed class NeuMatExTtoContractTests {

	[TearDown]
	public void ReleaseSlot() {
		NeuMatExTto.ReleaseHeavy();
		NeuMatExExtractRegistry.ClearAll();
	}

	// Fixture "extract output" bytes. The fingerprint is sha256 of these bytes and is registered as if an extract
	// produced them. These are test fixtures, not real G-buffers.
	static readonly byte[] FixtureExtractBytes = System.Text.Encoding.UTF8.GetBytes("fixture-extract-output-v1");
	static string FixtureExtractFp => NeuMatExExtractRegistry.Fingerprint(FixtureExtractBytes);

	[SetUp]
	public void RegisterFixtureExtract() {
		NeuMatExExtractRegistry.ClearAll();
		NeuMatExExtractRegistry.Register(FixtureExtractFp);
	}

	static NeuMatExTtoJob MvpJob(string arm = NeuMatExTto.ArmUncertaintyGuided) {
		var dec = new NeuMatExThreeNetBackend(21);
		return new NeuMatExTtoJob {
			Kind = NeuMatExTto.KindTto,
			Profile = "mvp",
			TtoArm = arm,
			DecoderLayout = NeuMatExThreeNetBackend.DecoderLayout,
			FrozenDecoder = dec,
			LambdaReg = NeuMatExTto.PaperLambdaReg,
			Mis = NeuMatExTto.MisMvpAdaptation,
			ViewPolicy = NeuMatExTto.ViewPolicySixLive,
			CachedLmrmPrior = arm == NeuMatExTto.ArmUncertaintyGuided,
			CachedLmrmFingerprint = FixtureExtractFp,
			Spp = 8,
			AdamLr = NeuMatExTto.PaperAdamLr
		};
	}

	static NeuMatExTtoJob PaperJob() {
		var job = MvpJob();
		job.Profile = "paper";
		job.Mis = NeuMatExTto.MisPaper;
		job.ViewPolicy = NeuMatExTto.ViewPolicyPaper176;
		job.ProbeId = "held_in_tto_probe_a";
		job.Spp = NeuMatExTto.PaperSpp;
		job.CachedLmrmPrior = true;
		return job;
	}

	[Test]
	public void Run_MvpUncertaintyGuided_FreezesDecoder_OptimizesTriplaneStub() {
		var job = MvpJob();
		string id = job.FrozenDecoder.DecoderId;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.Stage, Is.EqualTo(NeuMatExTto.StageTto));
		Assert.That(r.TtoArm, Is.EqualTo(NeuMatExTto.ArmUncertaintyGuided));
		Assert.That(r.DecoderId, Is.EqualTo(id));
		Assert.That(r.FrozenDecoderIdAfter, Is.EqualTo(id));
		Assert.That(r.StepsRun, Is.EqualTo(NeuMatExTto.EditModeStubSteps));
		Assert.That(r.StepsScheduledPaper, Is.EqualTo(NeuMatExTto.PaperTtoSteps));
		Assert.That(r.Triplane, Is.Not.Null);
		Assert.That(r.Triplane.Length, Is.EqualTo(NeuMatExTto.TriplaneStubDim));
		Assert.That(r.ManifestJson, Does.Contain("\"lambda_reg\":2.0"));
		Assert.That(r.ManifestJson, Does.Contain("ggx_proxy_adaptation"));
		Assert.That(r.ManifestJson, Does.Contain("\"paper_complete\":false"));
		Assert.That(job.FrozenDecoder.DecoderId, Is.EqualTo(id));
	}

	[Test]
	public void Run_MissingTtoArm_FailsClosed() {
		var job = MvpJob();
		job.TtoArm = null;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("tto_arm"));
		Assert.That(r.Error, Does.Contain("MUST NOT default"));
	}

	[Test]
	public void Run_UnknownTtoArm_Fails() {
		var job = MvpJob();
		job.TtoArm = "oracle_gt";
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("tto_arm"));
	}

	[Test]
	public void Run_EachAllowedArm_Ok() {
		string[] arms = {
			NeuMatExTto.ArmPbrOnly, NeuMatExTto.ArmNeuralOnly,
			NeuMatExTto.ArmUnregularized, NeuMatExTto.ArmUncertaintyGuided
		};
		foreach (string arm in arms) {
			NeuMatExTtoResult r = NeuMatExTto.Run(MvpJob(arm));
			Assert.That(r.Ok, Is.True, arm + ": " + r.Error);
			Assert.That(r.TtoArm, Is.EqualTo(arm));
		}
	}

	[Test]
	public void Run_MvpLmrmLayout_Fails() {
		var job = MvpJob();
		job.DecoderLayout = NeuMatExDecoderLayout.MvpLmrm;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("mvp_lmrm"));
	}

	[Test]
	public void Run_EvalOnly_Fails() {
		var job = MvpJob();
		job.DecoderLayout = NeuMatExDecoderLayout.MvpEvalOnly;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("eval_only"));
	}

	[Test]
	public void Run_MissingDecoder_Fails() {
		var job = MvpJob();
		job.FrozenDecoder = null;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("frozen decoder_id"));
	}

	[Test]
	public void Run_MixedA4LayoutOnTable5_Fails() {
		var job = MvpJob();
		job.FrozenDecoder = NeuMatExThreeNetBackend.CreateTable5(21);
		job.DecoderLayout = NeuMatExThreeNetBackend.DecoderLayout;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("mix").IgnoreCase);
	}

	[Test]
	public void Run_Table5Frozen_Ok() {
		var job = MvpJob();
		job.FrozenDecoder = NeuMatExThreeNetBackend.CreateTable5(7);
		job.DecoderLayout = NeuMatExThreeNetBackend.DecoderLayoutTable5;
		string id = job.FrozenDecoder.DecoderId;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeTable5ThreeNet));
		Assert.That(r.DecoderId, Is.EqualTo(id));
	}

	[Test]
	public void Run_TouchDecoderWeights_FailsR208R212() {
		var job = MvpJob();
		job.TouchDecoderWeights = true;
		string id = job.FrozenDecoder.DecoderId;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("R208"));
		Assert.That(r.Error, Does.Contain("R212"));
		Assert.That(job.FrozenDecoder.DecoderId, Is.EqualTo(id));
	}

	[Test]
	public void Run_LmrmAndTracerResident_FailsR8() {
		var job = MvpJob();
		job.LmrmResident = true;
		job.TtoTracerResident = true;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("R8"));
	}

	[Test]
	public void Run_WanStillResident_FailsUnload() {
		var job = MvpJob();
		job.WanResident = true;
		job.TtoTracerResident = true;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("unload"));
	}

	[Test]
	public void Run_HdrpTracer_Fails() {
		var job = MvpJob();
		job.UseUnityHdrpTracer = true;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("HDRP"));
	}

	[Test]
	public void Run_AttachedIs_Fails() {
		var job = MvpJob();
		job.DetachedImportanceSampling = false;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("detached"));
	}

	[Test]
	public void Run_PaperMissingProbe_Fails() {
		var job = PaperJob();
		job.ProbeId = null;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("probe_id"));
	}

	[Test]
	public void Run_PaperLambdaNot2_Fails() {
		var job = PaperJob();
		job.LambdaReg = 0.5;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("lambda_reg=2.0"));
	}

	[Test]
	public void Run_PaperMisUnnamed_Fails() {
		var job = PaperJob();
		job.Mis = NeuMatExTto.MisMvpAdaptation;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("cosine_two_ggx_balance"));
	}

	[Test]
	public void Run_PaperSixLive_Fails() {
		var job = PaperJob();
		job.ViewPolicy = NeuMatExTto.ViewPolicySixLive;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("17+6"));
	}

	[Test]
	public void Run_PaperClaimComplete_FailsFakeSuccess() {
		var job = PaperJob();
		job.ClaimPaperComplete = true;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("fake-success"));
	}

	[Test]
	public void Run_PaperOk_RecordsLambda2AndMis() {
		NeuMatExTtoResult r = NeuMatExTto.Run(PaperJob());
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.LambdaReg, Is.EqualTo(2.0));
		Assert.That(r.Mis, Is.EqualTo(NeuMatExTto.MisPaper));
		Assert.That(r.ManifestJson, Does.Contain("\"claims_paper_tto\":false"));
	}

	[Test]
	public void Run_PathC_Fails() {
		var job = MvpJob();
		job.Profile = "path_c";
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("path_c"));
	}

	[Test]
	public void Run_UncertaintyWithoutCachedPrior_Fails() {
		var job = MvpJob();
		job.CachedLmrmPrior = false;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("cached LMRM"));
	}

	[Test]
	public void Run_PeerExtractInFlight_Fails() {
		var job = MvpJob();
		job.PeerHeavyJobInFlight = true;
		job.PeerHeavyKind = "extract";
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("in flight"));
	}

	[Test]
	public void HeavySlot_SecondTto_Fails() {
		Assert.That(NeuMatExTto.TryAcquireHeavy("extract", out _), Is.True);
		NeuMatExTtoResult r = NeuMatExTto.Run(MvpJob());
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("extract"));
		NeuMatExTto.ReleaseHeavy();
		NeuMatExTtoResult ok = NeuMatExTto.Run(MvpJob());
		Assert.That(ok.Ok, Is.True, ok.Error);
	}

	[Test]
	public void Run_MvpUnlabeledMis_Fails() {
		var job = MvpJob();
		job.Mis = "";
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("ggx_proxy_adaptation"));
	}

	// cmp-28 / R59: cached LMRM G-buffers need a named extract fingerprint. No buffers are invented.
	[Test]
	public void CachedPrior_NoFingerprint_Refused() {
		var job = MvpJob();
		job.CachedLmrmFingerprint = string.Empty;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("named extract fingerprint"));
	}

	[Test]
	public void CachedPrior_BareHexFingerprint_Refused() {
		var job = MvpJob();
		job.CachedLmrmFingerprint = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("sha256:<64 hex>"));
	}

	[Test]
	public void CachedPrior_ShortHexFingerprint_Refused() {
		var job = MvpJob();
		job.CachedLmrmFingerprint = "sha256:abc";
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("named extract fingerprint"));
	}

	[Test]
	public void NonCachedArm_NoPrior_NoFingerprintNeeded() {
		var job = MvpJob(NeuMatExTto.ArmPbrOnly);
		job.CachedLmrmPrior = false;
		job.CachedLmrmFingerprint = string.Empty;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.True, r.Error);
	}

	[Test]
	public void CachedPrior_OnPbrArm_WithoutFingerprint_Refused() {
		var job = MvpJob(NeuMatExTto.ArmPbrOnly);
		job.CachedLmrmPrior = true;
		job.CachedLmrmFingerprint = string.Empty;
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("named extract fingerprint"));
	}

	[Test]
	public void CachedPrior_FormatValidButUnregistered_Refused() {
		var job = MvpJob();
		job.CachedLmrmFingerprint = NeuMatExExtractRegistry.Fingerprint(new byte[] { 0x01, 0x02 });
		NeuMatExTtoResult r = NeuMatExTto.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("registered extract"));
	}

	[Test]
	public void CachedPrior_AfterRegistryCleared_Refused() {
		NeuMatExExtractRegistry.ClearAll();
		NeuMatExTtoResult r = NeuMatExTto.Run(MvpJob());
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("registered extract"));
	}

	[Test]
	public void Manifest_RecordsNamedFingerprint() {
		NeuMatExTtoResult r = NeuMatExTto.Run(MvpJob());
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.ManifestJson, Does.Contain(FixtureExtractFp));
	}
}
