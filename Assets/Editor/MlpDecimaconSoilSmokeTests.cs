using NUnit.Framework;
using spz;
using spz.MlpDecimacon;
using UnityEngine;

/// <summary>
/// Pass D smoke: soil Decimacon LAVD → RoutePlan → body depth → value heads (not MultiHead).
/// </summary>
public sealed class MlpDecimaconSoilSmokeTests {

	[Test]
	public void Topology_Locks_5x96x4x12() {
		var body = new TransformerLiteBody();
		Assert.That(body.Layers, Is.EqualTo(5));
		Assert.That(body.Width, Is.EqualTo(96));
		Assert.That(body.Heads, Is.EqualTo(4));
		Assert.That(body.Window, Is.EqualTo(12));
	}

	[Test]
	public void RoutingWeights_RejectMissingMiddleLayer() {
		var dto = new RoutingHeadMlpWeightsDto {
			net_0_weight = new float[64 * 50],
			net_0_bias = new float[64],
			net_4_weight = new float[5 * 64],
			net_4_bias = new float[5],
		};
		Assert.That(dto.Validate(out string err), Is.False);
		Assert.That(err, Does.Contain("net_2_weight"));

		dto.net_2_weight = new float[64 * 64];
		dto.net_2_bias = new float[64];
		dto.net_2_weight[3] = float.NaN;
		Assert.That(dto.Validate(out err), Is.False);
		Assert.That(err, Does.Contain("non-finite"));

		dto.net_2_weight[3] = 0f;
		Assert.That(dto.Validate(out err), Is.True, err);
	}

	[Test]
	public void RoutingHead_Loads_AndEmits_RoutePlan() {
		Assert.That(RoutingHeadRuntime.TryCreate(out var head, out string err), Is.True, err);
		var sched = new LavadSmartScheduler(seed: 3);
		var signal = sched.Dispatch(TelemetrySnapshot.ForPropose(0f));
		var plan = head.Plan(signal.EncodedSchedulerState, signal, 0.3f, 0.5f);
		Assert.That(plan.MaxNodes, Is.GreaterThanOrEqualTo(1));
		Assert.That(plan.MaxStages, Is.InRange(1, 3));
		Assert.That(plan.Stages.Count, Is.EqualTo(plan.MaxStages));
		Assert.That(plan.ActivationSparsityBudget, Is.InRange(0f, 1f));
	}

	[Test]
	public void Lavd_SigmaEncode_Q16_AndSaDepthTable() {
		var s = new LavadSmartScheduler(seed: 9);
		var pkt = s.Dispatch(TelemetrySnapshot.ForLive(0f));
		Assert.That(pkt.EncodedSchedulerState, Is.Not.Null);
		Assert.That(pkt.EncodedSchedulerState.Length, Is.EqualTo(16));
		Assert.That(ExtraLavdArmMap.SaDepthForArm(BanditArm.EnergyBalance), Is.EqualTo(1));
		Assert.That(ExtraLavdArmMap.SaDepthForArm(BanditArm.Throughput), Is.EqualTo(3));
		Assert.That(ExtraLavdArmMap.SaDepthForArm(BanditArm.LatencyCritical), Is.EqualTo(5));
	}

	[Test]
	public void Runtime_Forward_Produces_RoutePlan_And_Body() {
		Assert.That(MlpDecimaconRuntime.TryCreate(out var rt, out string err), Is.True, err);
		float[] feat = { 0.5f, 0.2f, 0.2f, 0.2f, 0.2f, 0.2f, 0.1f };
		var fr = rt.Forward(TelemetrySnapshot.ForPropose(0f), feat);
		Assert.That(fr.Plan, Is.Not.Null);
		Assert.That(fr.BodyVector, Is.Not.Null);
		Assert.That(fr.BodyVector.Length, Is.EqualTo(96));
		Assert.That(fr.ActiveLayers, Is.InRange(1, 5));
		Assert.That(fr.Stage.StagesRun, Is.GreaterThanOrEqualTo(1));
	}

	[Test]
	public void Factory_Neural_Prefers_MlpDecimacon_NotMultiHead() {
		var assist = ValuePaintAssistFactory.Create(preferNeural: true, out string which);
		Assert.That(which, Does.Not.Contain("MlpValuePaintAssist"), which);
		Assert.That(which, Does.Not.Contain("MultiHead"), which);
		if (MlpDecimaconPaintAssist.TryCreate(out _, out _)) {
			Assert.That(which, Does.Contain("MlpDecimaconPaintAssist"), which);
			Assert.That(assist, Is.InstanceOf<MlpDecimaconPaintAssist>());
			var p = assist.ProposeFromLuminance(0.5f);
			Assert.That(p.Source, Does.StartWith("mlp_decimacon"));
		} else {
			Assert.That(assist, Is.InstanceOf<DeterministicValuePaintAssist>());
		}
	}

	[Test]
	public void PaintBoundary_Refuses_Dto_Fields() {
		Assert.DoesNotThrow(() => LavdPaintBoundary.RefuseBanditToPaintDto());
		Assert.Throws<LavdPaintBoundary.LavdPaintBoundaryException>(
			() => LavdPaintBoundary.RefuseBanditToPaintDto("DesiredBin"));
	}

	[Test]
	public void LiveSkip_UsesAllocatedPacketBudget() {
		DecimaconProductGate.ResetForTests(2);
		DecimaconProductGate.Scheduler.ForceArmForTests = BanditArm.EnergyBalance;
		try {
			// Hitch in (12, 16] leaves ForLive's own budget at 50, but queued work clamps
			// the packet to 10 whenever E-cores are reported. The skip must follow that
			// allocated budget. Checking the pre-clamp telemetry left the MLP running
			// on an ultra-lean packet.
			for (int i = 0; i < 4; i++)
				DecimaconProductGate.Scheduler.ObserveHitchMs(14f);
			float hitch = DecimaconProductGate.Scheduler.HitchEwmaMs;
			Assert.That(hitch, Is.GreaterThan(12f).And.LessThanOrEqualTo(16f));
			var live = DecimaconProductGate.BeginLive();
			if (live.LatencyBudget > 10f)
				Assert.Ignore("this host did not clamp the live budget");
			Assert.That(DecimaconProductGate.LastRunForward, Is.False);
			Assert.That(DecimaconProductGate.LastSkipReason, Is.EqualTo("ultra_lean_budget"));
		} finally {
			DecimaconProductGate.Scheduler.ForceArmForTests = null;
		}
	}

	[Test]
	public void ProductGate_ForwardConfidence_DoesNotPoisonBandit() {
		DecimaconProductGate.ResetForTests(5);
		var d = DecimaconProductGate.BeginPropose();
		Assert.That(DecimaconProductGate.LastRunForward, Is.True);
		float a0 = DecimaconProductGate.Scheduler.GetAlpha(d.SelectedArm);
		float b0 = DecimaconProductGate.Scheduler.GetBeta(d.SelectedArm);
		DecimaconProductGate.ReportForwardQuality(routeConfidence01: 0.9f, headConfidence01: 0.85f);
		DecimaconProductGate.EndInference(d, elapsedMs: 2f, ranForward: true);
		Assert.That(DecimaconProductGate.Scheduler.GetAlpha(d.SelectedArm), Is.EqualTo(a0).Within(1e-6f));
		Assert.That(DecimaconProductGate.Scheduler.GetBeta(d.SelectedArm), Is.EqualTo(b0).Within(1e-6f));
	}

	[Test]
	public void ProductGate_ExplicitMiss_IncreasesBetaOnly() {
		DecimaconProductGate.ResetForTests(5);
		var d = DecimaconProductGate.BeginPropose();
		float a0 = DecimaconProductGate.Scheduler.GetAlpha(d.SelectedArm);
		float b0 = DecimaconProductGate.Scheduler.GetBeta(d.SelectedArm);
		DecimaconProductGate.EndInference(d, elapsedMs: 2f, ranForward: true, accuracy: 0.4f);
		Assert.That(DecimaconProductGate.Scheduler.GetAlpha(d.SelectedArm), Is.EqualTo(a0).Within(1e-6f));
		Assert.That(DecimaconProductGate.Scheduler.GetBeta(d.SelectedArm), Is.GreaterThan(b0));
	}

	[Test]
	public void ProductGate_UserOutcome_Updates_Bandit_Without_Hardcoded_Accuracy() {
		DecimaconProductGate.ResetForTests(11);
		var d = DecimaconProductGate.BeginPropose();
		DecimaconProductGate.ReportForwardQuality(0.7f, 0.6f);
		Assert.That(DecimaconProductGate.LastForwardQuality, Is.InRange(0.2f, 0.99f));
		Assert.That(DecimaconProductGate.LastForwardQuality, Is.Not.EqualTo(0.99f));
		float a0 = DecimaconProductGate.Scheduler.GetAlpha(d.SelectedArm);
		DecimaconProductGate.ReportUserOutcome(accepted: true);
		Assert.That(DecimaconProductGate.Scheduler.GetAlpha(d.SelectedArm), Is.GreaterThanOrEqualTo(a0));
		DecimaconProductGate.ReportUserOutcome(accepted: false);
	}

	[Test]
	public void AcceptDismiss_PassStoredProposeElapsed_Source() {
		string panel = System.IO.File.ReadAllText(System.IO.Path.Combine(
			Application.dataPath, "_gm", "Features", "Paint", "PaintTab",
			"PaintTab_ValueAssistPanel_UI.cs"));
		Assert.That(panel, Does.Contain("ReportUserOutcome(accepted: true, _proposalSignal, _proposalElapsedMs)"));
		Assert.That(panel, Does.Contain("ReportUserOutcome(accepted: false, _proposalSignal, _proposalElapsedMs)"));
	}

	[Test]
	public void UserAccept_ScoresProposeElapsed_NotLaterHitchEwma() {
		DecimaconProductGate.ResetForTests(3);
		DecimaconProductGate.Scheduler.ForceArmForTests = BanditArm.Throughput;
		try {
			for (int i = 0; i < 10; i++)
				DecimaconProductGate.Scheduler.ObserveHitchMs(80f);
			var proposed = DecimaconProductGate.BeginPropose();
			Assert.That(DecimaconProductGate.Scheduler.HitchEwmaMs, Is.GreaterThan(proposed.LatencyBudget),
				"fixture must put hitch EWMA above the propose budget or the bug cannot show");
			float alpha0 = DecimaconProductGate.Scheduler.GetAlpha(proposed.SelectedArm);
			float beta0 = DecimaconProductGate.Scheduler.GetBeta(proposed.SelectedArm);
			DecimaconProductGate.ReportUserOutcome(accepted: true, proposed, elapsedMs: 2f);
			Assert.That(DecimaconProductGate.Scheduler.GetAlpha(proposed.SelectedArm), Is.GreaterThan(alpha0));
			Assert.That(DecimaconProductGate.Scheduler.GetBeta(proposed.SelectedArm), Is.EqualTo(beta0).Within(1e-4f));
		} finally {
			DecimaconProductGate.Scheduler.ForceArmForTests = null;
		}
	}

	[Test]
	public void UserOutcome_ScoresCapturedProposeArm_NotALaterLiveDispatch() {
		DecimaconProductGate.ResetForTests(3);
		DecimaconProductGate.Scheduler.ForceArmForTests = BanditArm.Throughput;
		var proposed = DecimaconProductGate.BeginPropose();
		DecimaconProductGate.Scheduler.ForceArmForTests = BanditArm.EnergyBalance;
		var later = DecimaconProductGate.BeginLive();
		Assert.That(later.SelectedArm, Is.Not.EqualTo(proposed.SelectedArm));
		float proposedAlpha = DecimaconProductGate.Scheduler.GetAlpha(proposed.SelectedArm);
		float laterAlpha = DecimaconProductGate.Scheduler.GetAlpha(later.SelectedArm);
		DecimaconProductGate.ReportUserOutcome(accepted: true, proposed);
		Assert.That(DecimaconProductGate.Scheduler.GetAlpha(proposed.SelectedArm), Is.GreaterThan(proposedAlpha));
		Assert.That(DecimaconProductGate.Scheduler.GetAlpha(later.SelectedArm), Is.EqualTo(laterAlpha).Within(1e-6f));
	}

	[Test]
	public void Body_Prefers_WarmStart_When_Artifact_Present() {
		var body = TransformerLiteBody.CreatePreferWarmStart();
		string path = System.IO.Path.Combine(Application.streamingAssetsPath, TransformerBodyWeightsDto.StreamingRelative.Replace('/', System.IO.Path.DirectorySeparatorChar));
		if (System.IO.File.Exists(path))
			Assert.That(body.IsWarmStarted, Is.True, path);
	}

	[Test]
	public void NoPaintUndo_In_Decimacon_Sources() {
		string root = Application.dataPath + "/_gm/Features/Paint/SmartValuePaint/MlpDecimacon";
		foreach (var file in System.IO.Directory.GetFiles(root, "*.cs")) {
			string text = System.IO.File.ReadAllText(file);
			Assert.That(text, Does.Not.Contain("PaintUndo_Scheduler"), file);
		}
	}
}
