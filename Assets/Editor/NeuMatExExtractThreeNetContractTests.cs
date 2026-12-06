using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV T4c extract three-net (R208). Not Path A bake. Not T10 Table 5. Not Yu.
public sealed class NeuMatExExtractThreeNetContractTests {

	static NeuMatExExtractThreeNetJob Job(string profile = "mvp") {
		return new NeuMatExExtractThreeNetJob {
			Kind = NeuMatExExtractThreeNetTrain.KindOwnBasisTrain,
			Profile = profile,
			DecoderLayout = NeuMatExThreeNetBackend.DecoderLayout,
			Corpus = NeuMatExExtractThreeNetTrain.CorpusT4Factory,
			Seed = 21
		};
	}

	[Test]
	public void LockLayout_A4_Untrained() {
		NeuMatExExtractThreeNetResult r = NeuMatExExtractThreeNetTrain.LockLayout(Job());
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.TrainComplete, Is.False);
		Assert.That(r.Decoder.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeA4ThreeNet));
		Assert.That(r.Decoder.AlbedoOutputDim, Is.EqualTo(3));
		Assert.Throws<ArgumentException>(() => NeuMatExExtractThreeNetTrain.RequireTrainComplete(r));
	}

	[Test]
	public void Run_PathCProfile_Fails() {
		NeuMatExExtractThreeNetResult r = NeuMatExExtractThreeNetTrain.Run(Job("path_c"));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("path_c"));
	}

	[Test]
	public void Run_Table5Layout_Fails() {
		var job = Job();
		job.DecoderLayout = NeuMatExThreeNetBackend.DecoderLayoutTable5;
		NeuMatExExtractThreeNetResult r = NeuMatExExtractThreeNetTrain.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("T10"));
	}

	[Test]
	public void Run_Objaverse_Fails() {
		var job = Job();
		job.Corpus = NeuMatExExtractThreeNetTrain.CorpusObjaversePhotos;
		NeuMatExExtractThreeNetResult r = NeuMatExExtractThreeNetTrain.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("Objaverse"));
	}

	[Test]
	public void Run_MutatesA4_ManifestOwnBasis() {
		string stub = new NeuMatExThreeNetBackend(21).DecoderId;
		NeuMatExExtractThreeNetResult r = NeuMatExExtractThreeNetTrain.Run(Job());
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.TrainComplete, Is.True);
		Assert.That(r.Decoder.DecoderId, Is.Not.EqualTo(stub));
		Assert.That(r.Decoder.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeA4ThreeNet));
		Assert.That(r.HygieneInfillHits, Is.GreaterThan(0));
		Assert.That(r.HygieneJitterHits, Is.GreaterThan(0));
		JObject m = JObject.Parse(r.ManifestJson);
		Assert.That((string)m["kind"], Is.EqualTo("own_basis_train"));
		Assert.That((string)m["hash_scope"], Is.EqualTo("a4_three_net"));
		Assert.That((bool)m["claims_paper_decoder"], Is.False);
		Assert.That((bool)m["yu_weights_present"], Is.False);
		Assert.That((string)m["decoder_id"], Is.EqualTo(r.Decoder.DecoderId));
		Assert.That((string)m["albedo_steps_from_table5"], Does.Contain("adaptation"));
		Assert.That((string)m["yu_weights_status"], Is.EqualTo(NeuMatExExtractThreeNetTrain.YuWeightsStatusUnresolved));
		Assert.That((string)m["albedo_paper_iters"], Is.EqualTo(NeuMatExExtractThreeNetTrain.AlbedoPaperItersUnresolved));
		Assert.That(NeuMatExExtractThreeNetTrain.YuPaperExtractWeightsResolved, Is.False);
		NeuMatExExtractThreeNetTrain.RequireTrainComplete(r);
	}

	[Test]
	public void Run_ClaimsPaperDecoder_FailsClosed_DoesNotSkipDefaultOwnBasis() {
		var claim = Job();
		claim.ClaimsPaperDecoder = true;
		NeuMatExExtractThreeNetResult fail = NeuMatExExtractThreeNetTrain.Run(claim);
		Assert.That(fail.Ok, Is.False);
		Assert.That(fail.Error, Does.Contain("ClaimsPaperDecoder"));
		Assert.That(fail.Error, Does.Contain("fail-closed"));
		Assert.That(fail.TrainComplete, Is.False);

		NeuMatExExtractThreeNetResult own = NeuMatExExtractThreeNetTrain.Run(Job());
		Assert.That(own.Ok, Is.True, own.Error);
		Assert.That(own.TrainComplete, Is.True);
		Assert.That(own.Decoder.AlbedoOutputDim, Is.EqualTo(3));
		Assert.That(JObject.Parse(own.ManifestJson)["claims_paper_decoder"].Value<bool>(), Is.False);
	}

	[Test]
	public void TryLoadYuExtractWeights_RefusesFakeFile_OwnBasisStillRuns() {
		string dir = Path.Combine(Path.GetTempPath(), "neumatex-t4c-fake-yu-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		string fake = Path.Combine(dir, NeuMatExSyntheticDatasetFactory.YuCheckpointFileName);
		try {
			File.WriteAllText(fake, "not-yu");
			NeuMatExExtractThreeNetResult load = NeuMatExExtractThreeNetTrain.TryLoadYuExtractWeights(fake);
			Assert.That(load.Ok, Is.False);
			Assert.That(load.Error, Does.Contain("MUST NOT load fake Yu"));
			Assert.That(File.ReadAllText(fake), Is.EqualTo("not-yu"), "load path must not consume the stub");

			var job = Job();
			job.YuSearchDirectory = dir;
			job.ClaimsPaperDecoder = false;
			NeuMatExExtractThreeNetResult r = NeuMatExExtractThreeNetTrain.Run(job);
			Assert.That(r.Ok, Is.True, r.Error);
			Assert.That(r.TrainComplete, Is.True);
			JObject m = JObject.Parse(r.ManifestJson);
			Assert.That((bool)m["yu_weights_present"], Is.False);
			Assert.That((bool)m["claims_paper_decoder"], Is.False);
			Assert.That(r.Decoder.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeA4ThreeNet));
		} finally {
			Directory.Delete(dir, true);
		}
	}

	[Test]
	public void Run_LoadYuWeightsPath_RefusesWithoutReading() {
		var job = Job();
		job.LoadYuWeightsPath = Path.Combine(Path.GetTempPath(), "no-such-yu.safetensors");
		NeuMatExExtractThreeNetResult r = NeuMatExExtractThreeNetTrain.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("MUST NOT load fake Yu"));
	}

	[Test]
	public void Run_PaperAlbedoIters_RemainUnresolved_EditModeCapped() {
		var paperAlbedo = Job();
		paperAlbedo.AlbedoSteps = NeuMatExPathCThreeNetTrain.AlbedoStepsL1;
		NeuMatExExtractThreeNetResult over = NeuMatExExtractThreeNetTrain.Run(paperAlbedo);
		Assert.That(over.Ok, Is.False);
		Assert.That(over.Error, Does.Contain("UNRESOLVED"));

		var job = Job();
		Assert.That(job.AlbedoSteps, Is.EqualTo(NeuMatExPathCThreeNetTrain.MvpAlbedoSteps));
		Assert.That(job.EvalSteps, Is.EqualTo(NeuMatExPathCThreeNetTrain.MvpEvalSteps));
		Assert.That(job.SamplerSteps, Is.EqualTo(NeuMatExPathCThreeNetTrain.MvpSamplerSteps));
	}

	[Test]
	public void PathA_EvalOnly_StillRefused() {
		NeuMatExCompileResult r = NeuMatExPathABaker.BakeAgainstEvalOnly(
			NeuMatExRelightHarness.CreateSyntheticRequest(), new NeuMatExEvalDecoder(3));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("eval_only"));
	}

	[Test]
	public void PathA_Bake_OnTrainedT4c_FrozenDecoder() {
		NeuMatExExtractThreeNetResult t4c = NeuMatExExtractThreeNetTrain.Run(Job());
		Assert.That(t4c.Ok, Is.True, t4c.Error);
		string id = t4c.Decoder.DecoderId;
		int sampleBefore = t4c.Decoder.SampleForwardCalls;
		NeuMatExCompileResult bake = NeuMatExPathABaker.Bake(
			NeuMatExRelightHarness.CreateSyntheticRequest(), t4c.Decoder);
		Assert.That(bake.Ok, Is.True, bake.Error);
		NeuMatExPathABaker.RequirePathA(bake.Package);
		Assert.That(bake.Package.DecoderId, Is.EqualTo(id));
		Assert.That(t4c.Decoder.DecoderId, Is.EqualTo(id), "Path A must freeze T4c weights");
		Assert.That(t4c.Decoder.SampleForwardCalls, Is.EqualTo(sampleBefore));
		Assert.That(bake.Package.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeA4ThreeNet));
	}

	[Test]
	public void Generate_MustNotBindT4cA4() {
		NeuMatExExtractThreeNetResult t4c = NeuMatExExtractThreeNetTrain.Run(Job());
		Assert.That(t4c.Ok, Is.True, t4c.Error);
		NeuMatExGenerateResult bind = NeuMatExGenerate.BindT10(new NeuMatExGenerateJob {
			Kind = NeuMatExGenerate.KindGenerate,
			Profile = NeuMatExGenerate.ProfilePathC,
			T10 = t4c.Decoder
		});
		Assert.That(bind.Ok, Is.False);
		Assert.That(bind.Error, Does.Contain("a4"));
	}

	[Test]
	public void BindA4_CreateTable5_Fails() {
		var t5 = NeuMatExThreeNetBackend.CreateTable5(21);
		NeuMatExExtractThreeNetResult r = NeuMatExExtractThreeNetTrain.BindA4(t5);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("Table 5"));
		Assert.That(t5.AlbedoOutputDim, Is.EqualTo(4));
	}

	[Test]
	public void BindA4_TrainedT10_Fails() {
		var pc = new NeuMatExPathCThreeNetJob();
		NeuMatExPathCThreeNetResult t10 = NeuMatExPathCThreeNetTrain.Run(pc);
		Assert.That(t10.Ok, Is.True, t10.Error);
		NeuMatExExtractThreeNetResult r = NeuMatExExtractThreeNetTrain.BindA4(t10.Decoder);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("Table 5"));
	}

	[Test]
	public void BindA4_LockLayoutUntrained_Fails() {
		NeuMatExExtractThreeNetResult lockOnly = NeuMatExExtractThreeNetTrain.LockLayout(Job());
		NeuMatExExtractThreeNetResult r = NeuMatExExtractThreeNetTrain.BindA4(lockOnly);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("T4c train"));
	}

	[Test]
	public void BindA4_TrainedExtract_ThenPathA_RoundTrip() {
		NeuMatExExtractThreeNetResult t4c = NeuMatExExtractThreeNetTrain.Run(Job());
		Assert.That(t4c.Ok, Is.True, t4c.Error);
		Assert.That(t4c.Binding, Is.Not.Null);
		Assert.That(t4c.Binding.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeA4ThreeNet));
		Assert.That(t4c.Binding.LayoutName, Is.EqualTo(NeuMatExThreeNetBackend.DecoderLayout));
		Assert.That(t4c.Decoder.AlbedoOutputDim, Is.EqualTo(3));

		NeuMatExExtractThreeNetResult bind = NeuMatExExtractThreeNetTrain.BindA4(t4c);
		Assert.That(bind.Ok, Is.True, bind.Error);
		Assert.That(bind.Binding.DecoderId, Is.EqualTo(t4c.Decoder.DecoderId));

		NeuMatExCompileResult bake = NeuMatExPathABaker.BakeA4(
			NeuMatExRelightHarness.CreateSyntheticRequest(), bind.Binding);
		Assert.That(bake.Ok, Is.True, bake.Error);
		NeuMatExPathABaker.RequirePathA(bake.Package);
		string json = NeuMatExCompiler.Serialize(bake.Package);
		NeuMatExMaterialPackage back = NeuMatExCompiler.DeserializeFull(json, t4c.Decoder);
		NeuMatExPathABaker.RequirePathA(back);
		Assert.That(back.DecoderId, Is.EqualTo(t4c.Decoder.DecoderId));
		Assert.That(back.HashScope, Is.EqualTo("a4_three_net"));
	}
}
