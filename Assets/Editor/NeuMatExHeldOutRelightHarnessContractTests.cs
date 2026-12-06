using System;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV R211 held-out relight harness. Not T3 SC-001 analytical two-light.
public sealed class NeuMatExHeldOutRelightHarnessContractTests {

	static string[] FourOpaqueProbes() => new[] {
		"held_out_slot_0", "held_out_slot_1", "held_out_slot_2", "held_out_slot_3"
	};

	static NeuMatExHeldOutRelightJob PathAJob(NeuMatExThreeNetBackend net, string profile = "paper") {
		NeuMatExCompileResult bake = NeuMatExPathABaker.Bake(NeuMatExRelightHarness.CreateSyntheticRequest(), net);
		Assert.That(bake.Ok, Is.True, bake.Error);
		return new NeuMatExHeldOutRelightJob {
			Package = bake.Package,
			Decoder = net,
			Profile = profile,
			ProbeIds = FourOpaqueProbes(),
			TtoTrainingProbeId = "tto_train_light",
			RequestedRenderBackend = NeuMatExHeldOutRelightHarness.RenderBackendDNeu
		};
	}

	[Test]
	public void EvalOnlyPackage_FailsClosed() {
		var eval = new NeuMatExEvalDecoder(11);
		NeuMatExCompileResult c = NeuMatExCompiler.Compile(NeuMatExRelightHarness.CreateSyntheticRequest(), eval);
		Assert.That(c.Ok, Is.True, c.Error);
		var net = new NeuMatExThreeNetBackend(11);
		var job = new NeuMatExHeldOutRelightJob {
			Package = c.Package,
			Decoder = net,
			Profile = "paper",
			ProbeIds = FourOpaqueProbes()
		};
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("eval_only"));
		Assert.That(r.LoggedAsSc006, Is.False);
	}

	[Test]
	public void MissingDecoder_FailsClosed() {
		var net = new NeuMatExThreeNetBackend(21);
		NeuMatExHeldOutRelightJob job = PathAJob(net);
		job.Decoder = null;
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("D_neu"));
	}

	[Test]
	public void A4ThreeNet_Paper_RequiresFourProbeSlots_NoInventedHdri() {
		var net = new NeuMatExThreeNetBackend(21);
		NeuMatExHeldOutRelightJob job = PathAJob(net, "paper");
		job.ProbeIds = null;
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("probe_id"));
		Assert.That(r.Error, Does.Contain("MUST NOT invent"));
		Assert.That(r.Error, Does.Not.Contain(".hdr"));
		Assert.That(r.RenderBackend, Is.EqualTo(NeuMatExHeldOutRelightHarness.RenderBackendDNeu));
	}

	[Test]
	public void ThreeProbeSlots_Fails() {
		var net = new NeuMatExThreeNetBackend(21);
		NeuMatExHeldOutRelightJob job = PathAJob(net);
		job.ProbeIds = new[] { "held_out_slot_0", "held_out_slot_1", "held_out_slot_2" };
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("four"));
	}

	[Test]
	public void InventedHdriFilename_FailsClosed() {
		var net = new NeuMatExThreeNetBackend(21);
		NeuMatExHeldOutRelightJob job = PathAJob(net);
		job.ProbeIds = new[] { "held_out_slot_0", "boiler_room.hdr", "held_out_slot_2", "held_out_slot_3" };
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("invent"));
	}

	[Test]
	public void TtoTrainingLight_AsHeldOut_Fails() {
		var net = new NeuMatExThreeNetBackend(21);
		NeuMatExHeldOutRelightJob job = PathAJob(net);
		job.TtoTrainingProbeId = "held_out_slot_1";
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("TTO"));
	}

	[Test]
	public void SixLiveViews_AsTab1_Fails() {
		var net = new NeuMatExThreeNetBackend(21);
		NeuMatExHeldOutRelightJob job = PathAJob(net);
		job.ViewPolicy = "six_live";
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("Tab. 1"));
	}

	[Test]
	public void AnalyticalT1Backend_Fails() {
		var net = new NeuMatExThreeNetBackend(21);
		NeuMatExHeldOutRelightJob job = PathAJob(net, "mvp");
		job.TwoLightMvpDiagnostic = true;
		job.RequestedRenderBackend = "analytical-T1";
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("D_neu"));
		Assert.That(r.Error, Does.Contain("analytical-T1"));
	}

	[Test]
	public void UseAnalyticalComposite_Fails() {
		var net = new NeuMatExThreeNetBackend(21);
		NeuMatExHeldOutRelightJob job = PathAJob(net, "mvp");
		job.TwoLightMvpDiagnostic = true;
		job.UseAnalyticalT1Composite = true;
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("analytical"));
	}

	[Test]
	public void Table5LayoutMismatch_FailsClosed() {
		var net = NeuMatExThreeNetBackend.CreateTable5(33);
		NeuMatExCompileResult bake = NeuMatExPathABaker.Bake(NeuMatExRelightHarness.CreateSyntheticRequest(), net);
		Assert.That(bake.Ok, Is.True, bake.Error);
		// Real mismatch: the package names a different layout than the bound Table 5 decoder.
		// (Before this, layouts matched, so the test reached the HDRI gate and never exercised decoder_layout.)
		bake.Package.DecoderLayout = NeuMatExDecoderLayout.A4Extract;
		var job = new NeuMatExHeldOutRelightJob {
			Package = bake.Package,
			Decoder = net,
			Profile = "paper",
			ProbeIds = FourOpaqueProbes()
		};
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("decoder_layout"));
	}

	[Test]
	public void Table5ThreeNet_AcceptedAsScope() {
		var net = NeuMatExThreeNetBackend.CreateTable5(33);
		NeuMatExCompileResult bake = NeuMatExPathABaker.Bake(NeuMatExRelightHarness.CreateSyntheticRequest(), net);
		Assert.That(bake.Ok, Is.True, bake.Error);
		bake.Package.DecoderLayout = NeuMatExThreeNetBackend.DecoderLayoutTable5;
		var job = new NeuMatExHeldOutRelightJob {
			Package = bake.Package,
			Decoder = net,
			Profile = "paper",
			ProbeIds = FourOpaqueProbes(),
			TtoTrainingProbeId = "tto_train_light"
		};
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeTable5ThreeNet));
		Assert.That(r.Ok, Is.False, "paper SC-006 must not pass this scaffold");
		Assert.That(r.Error, Does.Contain("UNRESOLVED").Or.Contain("R210").Or.Contain("worker"));
		Assert.That(r.RenderBackend, Is.EqualTo("D_neu"));
		Assert.That(r.LoggedAsSc006, Is.False);
		Assert.That(r.ProbeIds.Count, Is.EqualTo(4));
	}

	[Test]
	public void PaperFourProbes_DoesNotPassSc006_WithoutWorker() {
		var net = new NeuMatExThreeNetBackend(21);
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(PathAJob(net, "paper"));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.LoggedAsSc006, Is.False);
		Assert.That(r.GateLogged, Does.Not.EqualTo(NeuMatExHeldOutRelightHarness.Sc006Gate));
		Assert.That(r.RenderBackend, Is.EqualTo("D_neu"));
		Assert.That(r.ProbeIds.Count, Is.EqualTo(4));
		JObject m = JObject.Parse(r.ManifestJson);
		Assert.That((string)m["RenderBackend"], Is.EqualTo("D_neu"));
		Assert.That((bool)m["logged_as_sc006"], Is.False);
		Assert.That((string)m["hdri_filenames"], Is.EqualTo("UNRESOLVED"));
		Assert.That(((JArray)m["probe_id"]).Count, Is.EqualTo(4));
		Assert.That((string)m["siPSNR"], Is.EqualTo("N/A"));
	}

	// Loop 12 (b9): the mvp diagnostic reports Ok, so its optional probe ids get the same checks as SC-006.
	[Test]
	public void Q_Loop12_Diagnostic_InventedHdriProbeId_Fails() {
		var net = new NeuMatExThreeNetBackend(21);
		NeuMatExHeldOutRelightJob job = PathAJob(net, "mvp");
		job.TwoLightMvpDiagnostic = true;
		job.ProbeIds = new[] { "probe_0", "studio.hdr" };
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("invent"));
	}

	[Test]
	public void Q_Loop12_Diagnostic_DuplicateProbeId_Fails() {
		var net = new NeuMatExThreeNetBackend(21);
		NeuMatExHeldOutRelightJob job = PathAJob(net, "mvp");
		job.TwoLightMvpDiagnostic = true;
		job.ProbeIds = new[] { "probe_0", "probe_0" };
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("distinct"));
	}

	[Test]
	public void Q_Loop12_Diagnostic_ProbeIdEqualsTtoLight_Fails() {
		var net = new NeuMatExThreeNetBackend(21);
		NeuMatExHeldOutRelightJob job = PathAJob(net, "mvp");
		job.TwoLightMvpDiagnostic = true;
		job.ProbeIds = new[] { "probe_0", "probe_1" };
		job.TtoTrainingProbeId = "probe_1";
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("TTO training light"));
	}

	[Test]
	public void Q_Loop12_Diagnostic_ValidOpaqueProbeIds_Pass() {
		var net = new NeuMatExThreeNetBackend(21);
		NeuMatExHeldOutRelightJob job = PathAJob(net, "mvp");
		job.TwoLightMvpDiagnostic = true;
		job.ProbeIds = new[] { "probe_0", "probe_1" };
		job.TtoTrainingProbeId = "tto_light";
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.LoggedAsSc006, Is.False);
	}

	[Test]
	public void MvpTwoLightDneu_PassesDiagnostic_NotLoggedAsSc006() {
		var net = new NeuMatExThreeNetBackend(21);
		NeuMatExHeldOutRelightJob job = PathAJob(net, "mvp");
		job.TwoLightMvpDiagnostic = true;
		job.ProbeIds = null;
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.RenderBackend, Is.EqualTo("D_neu"));
		Assert.That(r.RenderBackend, Does.Not.Contain("analytical"));
		Assert.That(r.LoggedAsSc006, Is.False);
		Assert.That(r.GateLogged, Is.EqualTo(NeuMatExHeldOutRelightHarness.MvpDiagnosticGate));
		Assert.That(r.GateLogged, Does.Not.Contain("SC-006"));
		Assert.That(r.Fidelity, Does.Contain("MUST NOT log as SC-006"));
		JObject m = JObject.Parse(r.ManifestJson);
		Assert.That((bool)m["logged_as_sc006"], Is.False);
		Assert.That((string)m["gate"], Is.Not.EqualTo("SC-006"));
	}

	[Test]
	public void PaperProfile_TwoLightDiagnostic_Fails() {
		var net = new NeuMatExThreeNetBackend(21);
		NeuMatExHeldOutRelightJob job = PathAJob(net, "paper");
		job.TwoLightMvpDiagnostic = true;
		NeuMatExHeldOutRelightReport r = NeuMatExHeldOutRelightHarness.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("mvp"));
		Assert.That(r.LoggedAsSc006, Is.False);
	}

	[Test]
	public void T3AnalyticalHarness_IsNotThisClass() {
		var dec = new NeuMatExEvalDecoder(31);
		NeuMatExCompileResult c = NeuMatExCompiler.Compile(NeuMatExRelightHarness.CreateSyntheticRequest(), dec);
		NeuMatExRelightReport t3 = NeuMatExRelightHarness.Run(c.Package, dec);
		Assert.That(t3.Passed, Is.True, string.Join("; ", t3.Failures));
		Assert.That(t3.RenderBackend, Does.Contain("analytical"));
		Assert.That(t3.RenderBackend, Does.Not.EqualTo("D_neu"));
	}
}
