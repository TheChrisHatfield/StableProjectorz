using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV T10 path-C three-net (R212 / R172 / R213). Not Cosmos. Not Path A. Not A.4 extract train.
public sealed class NeuMatExPathCThreeNetContractTests {

	static NeuMatExPathCThreeNetJob Job(string profile = "path_c") {
		return new NeuMatExPathCThreeNetJob {
			Kind = NeuMatExPathCThreeNetTrain.KindPathCThreeNetTrain,
			Profile = profile,
			DecoderLayout = NeuMatExThreeNetBackend.DecoderLayoutTable5,
			Corpus = NeuMatExPathCThreeNetTrain.CorpusTable4Coupled,
			Seed = 21
		};
	}

	[Test]
	public void LockLayout_StaysUntrained_CreateTable5Stub() {
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.LockLayout(Job());
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.TrainComplete, Is.False);
		Assert.Throws<ArgumentException>(() => NeuMatExPathCThreeNetTrain.RequireTrainComplete(r));
		string stub = NeuMatExThreeNetBackend.CreateTable5(21).DecoderId;
		Assert.That(r.Decoder.DecoderId, Is.EqualTo(stub));
	}

	[Test]
	public void Run_AdaptationLoop_MutatesWeights_NotPaperYu() {
		string stub = NeuMatExThreeNetBackend.CreateTable5(21).DecoderId;
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.Run(Job());
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.TrainComplete, Is.True);
		Assert.That(r.PaperTrainComplete, Is.False);
		Assert.That(r.Decoder.DecoderId, Is.Not.EqualTo(stub));
		Assert.That(r.EvalStepsRun, Is.EqualTo(NeuMatExPathCThreeNetTrain.MvpEvalSteps));
		Assert.That(r.SamplerStepsRun, Is.EqualTo(NeuMatExPathCThreeNetTrain.MvpSamplerSteps));
		Assert.That(r.AlbedoStepsRun, Is.EqualTo(NeuMatExPathCThreeNetTrain.MvpAlbedoSteps));
		Assert.That(r.HygieneJitterHits, Is.GreaterThan(0));
		Assert.That(r.HygieneInfillHits, Is.GreaterThan(0));
		Assert.That(r.RusinkiewiczHits + r.InverseSamplingHits, Is.GreaterThan(0));
		Assert.That(r.Provenance, Does.Contain("not Yu paper weights"));
		Assert.That(r.Provenance, Does.Contain("not paper-scale"));
		Assert.That(r.ClaimsPaperDecoder, Is.False);
		Assert.That(r.YuWeightsPresent, Is.False);
		Assert.That(r.WallMs, Is.GreaterThanOrEqualTo(0));
		NeuMatExPathCThreeNetTrain.RequireTrainComplete(r);
		Assert.Throws<ArgumentException>(() => NeuMatExPathCThreeNetTrain.RequirePaperTable5Train(r));
	}

	[Test]
	public void Run_R172Schedule_StridedLoop_ProducesWeights_NotPaperClaim() {
		var job = Job();
		NeuMatExPathCThreeNetTrain.ApplyR172Schedule(job);
		Assert.That(NeuMatExPathCThreeNetTrain.IsR172Schedule(job), Is.True);
		Assert.That(job.AllowFullR172Iters, Is.False);
		string stub = NeuMatExThreeNetBackend.CreateTable5(21).DecoderId;
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.Run(job);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.UsedR172Schedule, Is.True);
		Assert.That(r.PaperTrainComplete, Is.False);
		Assert.That(r.EvalStepsScheduled, Is.EqualTo(500000));
		Assert.That(r.SamplerStepsScheduled, Is.EqualTo(100000));
		Assert.That(r.AlbedoStepsScheduled, Is.EqualTo(500000));
		Assert.That(r.EvalStride, Is.EqualTo(500000 / NeuMatExPathCThreeNetTrain.MvpEvalSteps));
		Assert.That(r.EvalStepsRun, Is.EqualTo(NeuMatExPathCThreeNetTrain.MvpEvalSteps));
		Assert.That(r.SamplerStepsRun, Is.EqualTo(NeuMatExPathCThreeNetTrain.MvpEvalSteps));
		Assert.That(r.AlbedoStepsRun, Is.EqualTo(NeuMatExPathCThreeNetTrain.MvpEvalSteps));
		Assert.That(r.Decoder.DecoderId, Is.Not.EqualTo(stub));
		Assert.That(r.Provenance, Does.Contain("scheduled_eval=500000"));
		Assert.That(r.Provenance, Does.Contain("executed_eval=" + NeuMatExPathCThreeNetTrain.MvpEvalSteps));
		Assert.That(r.Provenance, Does.Contain("not Yu paper weights"));
		Assert.That(r.WallMs, Is.GreaterThanOrEqualTo(0));
		Assert.That(r.Device, Is.EqualTo("artist_16gb"));
		Assert.That(r.ClaimsPaperDecoder, Is.False);
		JObject m = JObject.Parse(r.ManifestJson);
		Assert.That((string)m["kind"], Is.EqualTo("path_c_three_net_train"));
		Assert.That((string)m["hash_scope"], Is.EqualTo("table5_three_net"));
		Assert.That((string)m["decoder_layout"], Is.EqualTo("table5_trm_basis"));
		Assert.That((int)m["wall_ms"], Is.GreaterThanOrEqualTo(0));
		Assert.That((string)m["device"], Is.EqualTo("artist_16gb"));
		Assert.That((int)m["eval_steps_scheduled"], Is.EqualTo(500000));
		Assert.That((int)m["eval_steps_executed"], Is.EqualTo(NeuMatExPathCThreeNetTrain.MvpEvalSteps));
		Assert.That((int)m["sampler_steps_scheduled"], Is.EqualTo(100000));
		Assert.That((int)m["sampler_steps_executed"], Is.EqualTo(NeuMatExPathCThreeNetTrain.MvpEvalSteps));
		Assert.That((int)m["albedo_steps_scheduled"], Is.EqualTo(500000));
		Assert.That((int)m["albedo_steps_executed"], Is.EqualTo(NeuMatExPathCThreeNetTrain.MvpEvalSteps));
		Assert.That((bool)m["claims_paper_decoder"], Is.False);
		Assert.That((bool)m["yu_weights_present"], Is.False);
		Assert.That((string)m["init"], Is.EqualTo("CreateTable5"));
		Assert.Throws<ArgumentException>(() => NeuMatExPathCThreeNetTrain.RequirePaperTable5Train(r));
	}

	[Test]
	public void Run_R172_ClaimPaperOn16Gb_StillFails() {
		var job = Job();
		NeuMatExPathCThreeNetTrain.ApplyR172Schedule(job);
		job.Artist16GbDevice = true;
		job.ClaimPaperSuccessOnArtist16Gb = true;
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("16 GB"));
	}

	[Test]
	public void Run_AllowFullR172_WithoutLabeledNon16Gb_Fails() {
		var job = Job();
		NeuMatExPathCThreeNetTrain.ApplyR172Schedule(job);
		job.AllowFullR172Iters = true;
		job.LabeledNon16GbDevice = false;
		job.Artist16GbDevice = false;
		job.Device = "unlabeled_gpu";
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("labeled non-16GB"));
		Assert.That(r.EvalStepsRun, Is.EqualTo(0));
	}

	[Test]
	public void Run_AllowFullR172_OnArtist16Gb_Fails() {
		var job = Job();
		NeuMatExPathCThreeNetTrain.ApplyR172Schedule(job);
		job.AllowFullR172Iters = true;
		job.LabeledNon16GbDevice = true;
		job.Artist16GbDevice = true;
		job.Device = "artist_16gb";
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("16 GB"));
		Assert.That(r.EvalStepsRun, Is.EqualTo(0));
	}

	[Test]
	public void Run_AllowFullR172_LabeledNon16Gb_StillBlockedInEditMode() {
		var job = Job();
		NeuMatExPathCThreeNetTrain.ApplyR172Schedule(job);
		job.AllowFullR172Iters = true;
		job.LabeledNon16GbDevice = true;
		job.Artist16GbDevice = false;
		job.Device = "rtx_5090";
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("EditMode"));
		Assert.That(r.EvalStepsRun, Is.EqualTo(0));
	}

	[Test]
	public void IterStride_AllowFull_IsOne_EditModeDoesNotExecute500k() {
		Assert.That(NeuMatExPathCThreeNetTrain.IterStride(500000, true), Is.EqualTo(1));
		Assert.That(
			NeuMatExPathCThreeNetTrain.IterStride(500000, false),
			Is.EqualTo(500000 / NeuMatExPathCThreeNetTrain.MvpEvalSteps));
	}

	[Test]
	public void Run_AllowFull_LabeledNon16Gb_MvpCap_DoesNotWalkPaperIters() {
		var job = Job();
		job.AllowFullR172Iters = true;
		job.LabeledNon16GbDevice = true;
		job.Artist16GbDevice = false;
		job.Device = "rtx_5090";
		Assert.That(NeuMatExPathCThreeNetTrain.IsR172Schedule(job), Is.False);
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.Run(job);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.EvalStepsRun, Is.EqualTo(NeuMatExPathCThreeNetTrain.MvpEvalSteps));
		Assert.That(r.PaperTrainComplete, Is.False);
		Assert.That(r.ClaimsPaperDecoder, Is.False);
		Assert.That(r.Device, Is.EqualTo("rtx_5090"));
	}

	[Test]
	public void Run_MissingYu_DoesNotSkip_DoesNotClaimPaperDecoder() {
		string emptyDir = Path.Combine(Path.GetTempPath(), "neumatex_t10_no_yu_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(emptyDir);
		try {
			Assert.That(NeuMatExSyntheticDatasetFactory.YuWeightsPresent(emptyDir), Is.False);
			var job = Job();
			job.YuSearchDirectory = emptyDir;
			NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.Run(job);
			Assert.That(r.Ok, Is.True, r.Error);
			Assert.That(r.TrainComplete, Is.True);
			Assert.That(r.YuWeightsPresent, Is.False);
			Assert.That(r.ClaimsPaperDecoder, Is.False);
			Assert.That(r.PaperTrainComplete, Is.False);
			JObject m = JObject.Parse(r.ManifestJson);
			Assert.That((bool)m["yu_weights_present"], Is.False);
			Assert.That((bool)m["claims_paper_decoder"], Is.False);
			Assert.That((string)m["init"], Is.EqualTo("CreateTable5"));
		} finally {
			Directory.Delete(emptyDir, true);
		}
	}

	[Test]
	public void Run_YuFilePresent_DoesNotLoad_DoesNotClaimPaperDecoder() {
		string dir = Path.Combine(Path.GetTempPath(), "neumatex_t10_yu_" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		string yuPath = Path.Combine(dir, NeuMatExSyntheticDatasetFactory.YuCheckpointFileName);
		File.WriteAllText(yuPath, "not-a-checkpoint");
		try {
			Assert.That(NeuMatExSyntheticDatasetFactory.YuWeightsPresent(dir), Is.True);
			var job = Job();
			job.YuSearchDirectory = dir;
			string stub = NeuMatExThreeNetBackend.CreateTable5(21).DecoderId;
			NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.Run(job);
			Assert.That(r.Ok, Is.True, r.Error);
			Assert.That(r.YuWeightsPresent, Is.True);
			Assert.That(r.ClaimsPaperDecoder, Is.False);
			Assert.That(r.PaperTrainComplete, Is.False);
			Assert.That(r.Decoder.DecoderId, Is.Not.EqualTo(stub));
			Assert.That(File.ReadAllText(yuPath), Is.EqualTo("not-a-checkpoint"));
			JObject m = JObject.Parse(r.ManifestJson);
			Assert.That((bool)m["claims_paper_decoder"], Is.False);
			Assert.That((string)m["init"], Is.EqualTo("CreateTable5"));
		} finally {
			Directory.Delete(dir, true);
		}
	}

	[Test]
	public void Run_ClaimPaperDecoder_Fails_DoesNotLoadYu() {
		var job = Job();
		job.ClaimPaperDecoder = true;
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("paper decoder"));
		Assert.That(r.EvalStepsRun, Is.EqualTo(0));
	}

	[Test]
	public void Run_TrainedDecoder_BindsGenerateT10() {
		NeuMatExPathCThreeNetResult t10 = NeuMatExPathCThreeNetTrain.Run(Job());
		Assert.That(t10.Ok, Is.True, t10.Error);
		NeuMatExGenerateResult bind = NeuMatExGenerate.BindT10(new NeuMatExGenerateJob {
			Kind = NeuMatExGenerate.KindGenerate,
			Profile = NeuMatExGenerate.ProfilePathC,
			T10 = t10.Decoder
		});
		Assert.That(bind.Ok, Is.True, bind.Error);
		Assert.That(bind.Binding.DecoderId, Is.EqualTo(t10.Decoder.DecoderId));
	}

	[Test]
	public void Run_MvpProfile_Fails() {
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.Run(Job("mvp"));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("path_c"));
	}

	[Test]
	public void Run_PaperProfile_Fails() {
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.Run(Job("paper"));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("path_c"));
	}

	[Test]
	public void LockLayout_Table5_WidthsAndHash_Untrained() {
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.LockLayout(Job());
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.TrainComplete, Is.False);
		Assert.That(r.Decoder, Is.Not.Null);
		Assert.That(r.Decoder.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeTable5ThreeNet));
		Assert.That(r.Decoder.LayoutName, Is.EqualTo(NeuMatExThreeNetBackend.DecoderLayoutTable5));
		Assert.That(r.Decoder.AlbedoHiddenLayers, Is.EqualTo(4));
		Assert.That(r.Decoder.AlbedoOutputDim, Is.EqualTo(4));
		Assert.That(r.Decoder.SampleOutputDim, Is.EqualTo(2));
		Assert.That(NeuMatExThreeNetBackend.SampleHiddenLayers, Is.EqualTo(2));
		Assert.That(NeuMatExThreeNetBackend.SampleWidth, Is.EqualTo(32));
		Assert.That(NeuMatExEvalDecoder.HiddenLayers, Is.EqualTo(4));
		Assert.That(NeuMatExEvalDecoder.HiddenWidth, Is.EqualTo(64));
		NeuMatExDecoderGuard.RequireSha256ContentId(r.Decoder.DecoderId);
		Assert.That(r.Dataset, Is.EqualTo(NeuMatExPathCThreeNetTrain.CorpusTable4Coupled));
		Assert.That(r.Seed, Is.EqualTo(21));
		Assert.That(r.Device, Is.EqualTo("artist_16gb"));
	}

	[Test]
	public void LockLayout_A4Extract_Fails() {
		var job = Job();
		job.DecoderLayout = NeuMatExThreeNetBackend.DecoderLayout;
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.LockLayout(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("a4_extract"));
	}

	[Test]
	public void LockLayout_Objaverse_Fails() {
		var job = Job();
		job.Corpus = NeuMatExPathCThreeNetTrain.CorpusObjaversePhotos;
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.LockLayout(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("Objaverse"));
	}

	[Test]
	public void LockLayout_NonUnitWi_Fails() {
		var job = Job();
		job.Wi = new NeuMatExVec3(2.0, 0.0, 0.0);
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.LockLayout(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("unit"));
	}

	[Test]
	public void LockLayout_PaperClaimOn16Gb_Fails() {
		var job = Job();
		job.Artist16GbDevice = true;
		job.ClaimPaperSuccessOnArtist16Gb = true;
		job.Device = "artist_16gb";
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.LockLayout(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("16 GB"));
	}

	[Test]
	public void LockLayout_HygieneMismatch_Fails() {
		var job = Job();
		job.InfillFraction = 0.10;
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.LockLayout(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("infill"));
	}

	[Test]
	public void LockLayout_PersistEvalOnly_Fails() {
		var job = Job();
		job.PersistEvalOnly = true;
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.LockLayout(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("eval_only"));
	}

	[Test]
	public void Table5_DecoderId_DiffersFromA4SameSeed() {
		var a4 = new NeuMatExThreeNetBackend(21);
		NeuMatExPathCThreeNetResult t10 = NeuMatExPathCThreeNetTrain.LockLayout(Job());
		Assert.That(t10.Ok, Is.True, t10.Error);
		Assert.That(t10.Decoder.DecoderId, Is.Not.EqualTo(a4.DecoderId));
		Assert.That(a4.AlbedoOutputDim, Is.EqualTo(3));
		Assert.That(t10.Decoder.AlbedoOutputDim, Is.EqualTo(4));
	}

	[Test]
	public void LockLayout_Decoder_BindsGenerateT10() {
		NeuMatExPathCThreeNetResult t10 = NeuMatExPathCThreeNetTrain.LockLayout(Job());
		Assert.That(t10.Ok, Is.True, t10.Error);
		var gen = new NeuMatExGenerateJob {
			Kind = NeuMatExGenerate.KindGenerate,
			Profile = NeuMatExGenerate.ProfilePathC,
			T10 = t10.Decoder
		};
		NeuMatExGenerateResult bind = NeuMatExGenerate.BindT10(gen);
		Assert.That(bind.Ok, Is.True, bind.Error);
		Assert.That(bind.Binding.DecoderId, Is.EqualTo(t10.Decoder.DecoderId));
	}

	[Test]
	public void Caption_Forbidden() {
		Assert.That(NeuMatExPathCThreeNetTrain.IsForbiddenCaption("NeuMatEx extract train"), Is.True);
		Assert.That(NeuMatExPathCThreeNetTrain.IsForbiddenCaption("Wan train"), Is.True);
		Assert.That(NeuMatExPathCThreeNetTrain.IsForbiddenCaption(NeuMatExPathCThreeNetTrain.UiCaption), Is.False);
	}

	[Test]
	public void PaperStepConstants_MatchR172() {
		Assert.That(NeuMatExPathCThreeNetTrain.EvalStepsRelL2, Is.EqualTo(500000));
		Assert.That(NeuMatExPathCThreeNetTrain.SamplerStepsKl, Is.EqualTo(100000));
		Assert.That(NeuMatExPathCThreeNetTrain.AlbedoStepsL1, Is.EqualTo(500000));
		Assert.That(NeuMatExPathCThreeNetTrain.PerMaterialLatentStepsL1, Is.EqualTo(100000));
		Assert.That(NeuMatExPathCThreeNetTrain.AdamLr, Is.EqualTo(0.001));
		Assert.That(NeuMatExPathCThreeNetTrain.HygieneInfill, Is.EqualTo(0.20));
		Assert.That(NeuMatExPathCThreeNetTrain.HygieneJitter, Is.EqualTo(0.005));
	}
}
