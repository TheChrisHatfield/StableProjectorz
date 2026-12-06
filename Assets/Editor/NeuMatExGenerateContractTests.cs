using System;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV T11 Generate (R207 / R213 / R214). Binds T10 Table 5. Not Cosmos DiT. Not Path A.
public sealed class NeuMatExGenerateContractTests {

	static NeuMatExGenerateJob Job(NeuMatExThreeNetBackend t10, string profile = "path_c") {
		var req = NeuMatExRelightHarness.CreateSyntheticRequest();
		return new NeuMatExGenerateJob {
			Kind = NeuMatExGenerate.KindGenerate,
			Profile = profile,
			T10 = t10,
			CosmosWeightsPresent = false,
			Analytical = req.Analytical,
			BaseColor = req.BaseColor,
			Normal = req.Normal,
			EnhancementType = req.EnhancementType,
			AtlasWidth = 16,
			AtlasHeight = 16,
			Views = NeuMatExGenerate.MakeSyntheticViews(16, 16, 4, req.SpecularLatent)
		};
	}

	[Test]
	public void Run_MissingCosmosWeights_FailsClosed() {
		var t10 = NeuMatExThreeNetBackend.CreateTable5(21);
		NeuMatExGenerateJob job = Job(t10);
		Assert.That(NeuMatExGenerate.HasNamedCosmosCheckpoints(job), Is.False);
		Assert.That(NeuMatExGenerate.CosmosDitWired, Is.False);
		NeuMatExGenerateResult r = NeuMatExGenerate.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Package, Is.Null);
		Assert.That(r.Error, Does.Contain("Cosmos"));
		Assert.That(r.Error, Does.Contain("fail closed"));
		Assert.That(r.Stage, Is.EqualTo("error"));
	}

	[Test]
	public void Run_NamedCheckpointWithoutDit_StillFailsClosed() {
		var t10 = NeuMatExThreeNetBackend.CreateTable5(21);
		NeuMatExGenerateJob job = Job(t10);
		job.CosmosWeightsPresent = true;
		job.CosmosCheckpointId = NeuMatExGenerate.CosmosModelId;
		NeuMatExGenerateResult r = NeuMatExGenerate.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Package, Is.Null);
		Assert.That(r.Error, Does.Contain("not wired"));
		Assert.That(NeuMatExGenerate.CosmosDitWired, Is.False);
	}

	[Test]
	public void Run_WeightsFlagWithoutNamedCheckpointId_FailsClosed() {
		var t10 = NeuMatExThreeNetBackend.CreateTable5(21);
		NeuMatExGenerateJob job = Job(t10);
		job.CosmosWeightsPresent = true;
		job.CosmosCheckpointId = "";
		NeuMatExGenerateResult r = NeuMatExGenerate.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("checkpoint"));
	}

	[Test]
	public void Run_PaperGenerateOnArtist16Gb_Fails() {
		var t10 = NeuMatExThreeNetBackend.CreateTable5(21);
		NeuMatExGenerateJob job = Job(t10);
		job.Artist16GbDevice = true;
		job.ClaimPaperGenerateSuccessOnArtist16Gb = true;
		NeuMatExGenerateResult r = NeuMatExGenerate.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("16 GB"));
	}

	[Test]
	public void Run_ForbiddenCaption_Fails() {
		var t10 = NeuMatExThreeNetBackend.CreateTable5(21);
		NeuMatExGenerateJob job = Job(t10);
		job.Caption = "NeuMatEx generate";
		NeuMatExGenerateResult r = NeuMatExGenerate.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("NeuMatEx generate"));
	}

	[Test]
	public void Run_WanModelId_Fails() {
		var t10 = NeuMatExThreeNetBackend.CreateTable5(21);
		NeuMatExGenerateJob job = Job(t10);
		job.CosmosModelId = "Wan2.1 1.3B";
		NeuMatExGenerateResult r = NeuMatExGenerate.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("LMRM"));
	}

	[Test]
	public void Run_A4ExtractAsT10_Fails() {
		var a4 = new NeuMatExThreeNetBackend(21);
		NeuMatExGenerateResult r = NeuMatExGenerate.Run(Job(a4));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("a4"));
		Assert.That(r.Package, Is.Null);
	}

	[Test]
	public void RequireNamedCosmosJob_CanonicalFields_Ok() {
		NeuMatExGenerateJob job = Job(NeuMatExThreeNetBackend.CreateTable5(21));
		NeuMatExGenerateResult r = NeuMatExGenerate.RequireNamedCosmosJob(job);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(job.CosmosModelId, Is.EqualTo(NeuMatExGenerate.CosmosModelId));
		Assert.That(job.CosmosJobKind, Is.EqualTo(NeuMatExGenerate.CosmosJobKindVideo2World));
		Assert.That(job.CosmosPaperGpuCount, Is.EqualTo(64));
		Assert.That(job.CosmosPaperTrainSteps, Is.EqualTo(20000));
	}

	[Test]
	public void Run_MvpProfile_Fails() {
		var t10 = NeuMatExThreeNetBackend.CreateTable5(21);
		NeuMatExGenerateResult r = NeuMatExGenerate.Run(Job(t10, "mvp"));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("path_c"));
	}

	[Test]
	public void BindT10_Table5_Succeeds_AndExposesDecoderId() {
		var t10 = NeuMatExThreeNetBackend.CreateTable5(21);
		NeuMatExGenerateResult r = NeuMatExGenerate.BindT10(Job(t10));
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.Binding, Is.Not.Null);
		Assert.That(r.Binding.DecoderId, Is.EqualTo(t10.DecoderId));
		Assert.That(r.Binding.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeTable5ThreeNet));
		Assert.That(r.Binding.LayoutName, Is.EqualTo(NeuMatExThreeNetBackend.DecoderLayoutTable5));
	}

	[Test]
	public void Run_SixLiveViews_Fails() {
		var t10 = NeuMatExThreeNetBackend.CreateTable5(21);
		NeuMatExGenerateJob job = Job(t10);
		job.ConditionViewCount = 6;
		NeuMatExGenerateResult r = NeuMatExGenerate.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("6-view"));
	}

	[Test]
	public void BindT10_Missing_Fails() {
		var job = Job(NeuMatExThreeNetBackend.CreateTable5(1));
		job.T10 = null;
		NeuMatExGenerateResult r = NeuMatExGenerate.BindT10(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("T10"));
	}

	[Test]
	public void BindT10_A4Extract_Fails() {
		var a4 = new NeuMatExThreeNetBackend(21);
		NeuMatExGenerateResult r = NeuMatExGenerate.BindT10(Job(a4));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("a4"));
	}

	[Test]
	public void BindEvalOnly_Fails() {
		NeuMatExGenerateResult r = NeuMatExGenerate.BindEvalOnly(new NeuMatExEvalDecoder(3));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("eval_only"));
	}

	[Test]
	public void Table5_DecoderId_DiffersFromA4SameSeed() {
		var a4 = new NeuMatExThreeNetBackend(21);
		var t5 = NeuMatExThreeNetBackend.CreateTable5(21);
		Assert.That(t5.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeTable5ThreeNet));
		Assert.That(t5.LayoutName, Is.EqualTo(NeuMatExThreeNetBackend.DecoderLayoutTable5));
		Assert.That(t5.DecoderId, Is.Not.EqualTo(a4.DecoderId));
		Assert.That(a4.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeA4ThreeNet));
	}

	[Test]
	public void SplatFromViews_BindsT10_PathCPackage_PassthroughRhoNormal() {
		var t10 = NeuMatExThreeNetBackend.CreateTable5(33);
		NeuMatExGenerateJob job = Job(t10);
		NeuMatExVec3 rho = job.BaseColor;
		NeuMatExVec3 nrm = job.Normal;
		NeuMatExGenerateResult r = NeuMatExGenerate.SplatFromViews(job);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.Stage, Is.EqualTo("splat"));
		NeuMatExGenerate.RequirePathC(r.Package);
		Assert.That(r.Package.DecoderId, Is.EqualTo(t10.DecoderId));
		Assert.That(r.Package.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeTable5ThreeNet));
		Assert.That(r.Package.JobProfile, Is.EqualTo("path_c"));
		Assert.That(r.Package.BaseColor.X, Is.EqualTo(rho.X));
		Assert.That(r.Package.Normal.Z, Is.EqualTo(nrm.Z));
		Assert.That(r.Package.SpecularLatent.Length, Is.EqualTo(6));
		Assert.That(r.Package.Provenance, Does.Not.Contain(NeuMatExGenerate.ForbiddenCaption));
		Assert.That(r.Package.Provenance, Does.Contain(NeuMatExGenerate.UiCaption));
		Assert.That(r.Package.Provenance, Does.Contain("not eq.4"));
		Assert.That(r.Package.Provenance, Does.Contain("erode=4"));
	}

	[Test]
	public void Splat_RoundTrip_FullLoad_OnTable5() {
		var t10 = NeuMatExThreeNetBackend.CreateTable5(44);
		NeuMatExGenerateResult r = NeuMatExGenerate.SplatFromViews(Job(t10));
		Assert.That(r.Ok, Is.True, r.Error);
		string json = NeuMatExCompiler.Serialize(r.Package);
		JObject j = JObject.Parse(json);
		Assert.That((string)j["profile"], Is.EqualTo("path_c"));
		Assert.That((string)j["hash_scope"], Is.EqualTo("table5_three_net"));
		Assert.That((string)j["decoder_layout"], Is.EqualTo("table5_trm_basis"));
		NeuMatExMaterialPackage back = NeuMatExCompiler.DeserializeFull(json, t10);
		NeuMatExGenerate.RequirePathC(back);
		Assert.That(back.DecoderId, Is.EqualTo(t10.DecoderId));
	}

	[Test]
	public void Splat_A4_FailsBind() {
		var a4 = new NeuMatExThreeNetBackend(7);
		NeuMatExGenerateResult r = NeuMatExGenerate.SplatFromViews(Job(a4));
		Assert.That(r.Ok, Is.False);
	}

	[Test]
	public void Caption_Forbidden() {
		Assert.That(NeuMatExGenerate.IsForbiddenCaption("NeuMatEx generate"), Is.True);
		Assert.That(NeuMatExGenerate.IsForbiddenCaption("TRM generate"), Is.False);
		Assert.That(NeuMatExGenerate.UiCaption, Is.EqualTo("TRM generate"));
	}

	[Test]
	public void PathA_Package_FailsRequirePathC() {
		var a4 = new NeuMatExThreeNetBackend(9);
		NeuMatExCompileResult bake = NeuMatExPathABaker.Bake(NeuMatExRelightHarness.CreateSyntheticRequest(), a4);
		Assert.That(bake.Ok, Is.True, bake.Error);
		Assert.Throws<ArgumentException>(() => NeuMatExGenerate.RequirePathC(bake.Package));
	}

	[Test]
	public void RequireConditionTensors_Missing_Fails() {
		NeuMatExGenerateJob job = Job(NeuMatExThreeNetBackend.CreateTable5(21));
		NeuMatExGenerateResult r = NeuMatExGenerate.RequireConditionTensors(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("normals"));
	}

	[Test]
	public void RunFromTrainedT10_LockLayoutOnly_Fails() {
		NeuMatExPathCThreeNetResult t10 = NeuMatExPathCThreeNetTrain.LockLayout(new NeuMatExPathCThreeNetJob());
		NeuMatExGenerateResult r = NeuMatExGenerate.RunFromTrainedT10(t10, Job(t10.Decoder));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("T10 train"));
	}

	[Test]
	public void RunFromTrainedT10_EditModeConditions_SplatsTable5() {
		var pc = new NeuMatExPathCThreeNetJob();
		NeuMatExPathCThreeNetTrain.ApplyR172Schedule(pc);
		NeuMatExPathCThreeNetResult t10 = NeuMatExPathCThreeNetTrain.Run(pc);
		Assert.That(t10.Ok, Is.True, t10.Error);
		NeuMatExGenerateJob job = Job(t10.Decoder);
		job.Conditions = NeuMatExGenerate.MakeEditModeConditionTensors();
		job.ConditionResolution = NeuMatExGenerate.PaperConditionRes;
		NeuMatExGenerateResult r = NeuMatExGenerate.RunFromTrainedT10(t10, job);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.ConditionViewsScheduled, Is.EqualTo(16));
		Assert.That(r.ConditionResScheduled, Is.EqualTo(512));
		Assert.That(r.ConditionResExecuted, Is.EqualTo(NeuMatExGenerate.EditModeConditionRes));
		NeuMatExGenerate.RequirePathC(r.Package);
		Assert.That(r.Package.DecoderId, Is.EqualTo(t10.Decoder.DecoderId));
		Assert.That(r.Package.Provenance, Does.Contain("not Cosmos"));
		Assert.That(r.Binding.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeTable5ThreeNet));
	}

	[Test]
	public void RequireConditionTensors_Paper512WithoutAllow_Fails() {
		NeuMatExGenerateJob job = Job(NeuMatExThreeNetBackend.CreateTable5(21));
		job.AllowFullConditionRes = false;
		job.Conditions = NeuMatExGenerate.MakeConditionTensors(16, NeuMatExGenerate.PaperConditionRes);
		NeuMatExGenerateResult r = NeuMatExGenerate.RequireConditionTensors(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("16px"));
	}

	[Test]
	public void MakeEditModeConditionTensors_CapsAt16px() {
		NeuMatExConditionTensors t = NeuMatExGenerate.MakeEditModeConditionTensors();
		Assert.That(t.ViewCount, Is.EqualTo(16));
		Assert.That(t.Resolution, Is.EqualTo(NeuMatExGenerate.EditModeConditionRes));
		Assert.That(t.Resolution, Is.Not.EqualTo(NeuMatExGenerate.PaperConditionRes));
		Assert.That(t.Normals.Length, Is.EqualTo(16 * 16 * 16 * 3));
	}

	[Test]
	public void RunFromTrainedT10_ClaimPaper16Gb_Fails() {
		var pc = new NeuMatExPathCThreeNetJob();
		NeuMatExPathCThreeNetResult t10 = NeuMatExPathCThreeNetTrain.Run(pc);
		Assert.That(t10.Ok, Is.True, t10.Error);
		NeuMatExGenerateJob job = Job(t10.Decoder);
		job.Conditions = NeuMatExGenerate.MakeEditModeConditionTensors();
		job.Artist16GbDevice = true;
		job.ClaimPaperGenerateSuccessOnArtist16Gb = true;
		NeuMatExGenerateResult r = NeuMatExGenerate.RunFromTrainedT10(t10, job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("16 GB"));
	}

	[Test]
	public void RunFromTrainedT10_A4Extract_Fails() {
		NeuMatExExtractThreeNetResult a4 = NeuMatExExtractThreeNetTrain.Run(new NeuMatExExtractThreeNetJob());
		Assert.That(a4.Ok, Is.True, a4.Error);
		var fakeT10 = new NeuMatExPathCThreeNetResult {
			Ok = true,
			TrainComplete = true,
			Decoder = a4.Decoder
		};
		NeuMatExGenerateJob job = Job(a4.Decoder);
		job.Conditions = NeuMatExGenerate.MakeEditModeConditionTensors();
		NeuMatExGenerateResult r = NeuMatExGenerate.RunFromTrainedT10(fakeT10, job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("a4"));
	}
}
