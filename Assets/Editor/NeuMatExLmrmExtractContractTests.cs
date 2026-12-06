using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV T5 reduced LMRM (R47.3). Fail-closed. Not T8 Wan 1.3B. Not T11 Cosmos. Not T4c A.4.
public sealed class NeuMatExLmrmExtractContractTests {

	static NeuMatExLmrmJob Job(string profile = "mvp") {
		return new NeuMatExLmrmJob {
			Kind = NeuMatExLmrmExtract.KindExtract,
			Profile = profile,
			DecoderLayout = NeuMatExDecoderLayout.MvpLmrm,
			ViewPolicy = NeuMatExLmrmExtract.ViewPolicySixLive,
			Corpus = NeuMatExLmrmExtract.CorpusSixLive,
			WeightSearchDirectory = ""
		};
	}

	[Test]
	public void LockLayout_NamesMvpLmrm_DoesNotLogPaper() {
		NeuMatExLmrmResult r = NeuMatExLmrmExtract.LockLayout(Job());
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.InferComplete, Is.False);
		Assert.That(r.PaperComplete, Is.False);
		Assert.That(r.Stage, Is.EqualTo("bind"));
		Assert.That(r.Profile, Is.EqualTo("mvp"));
		Assert.That(r.DecoderLayout, Is.EqualTo(NeuMatExDecoderLayout.MvpLmrm));
		Assert.That(r.HashScope, Is.EqualTo(NeuMatExDecoderGuard.HashScopeMvpLmrm));
		Assert.That(NeuMatExDecoderLayout.HashScopeFor(r.DecoderLayout), Is.EqualTo(r.HashScope));
		Assert.That(NeuMatExLmrmExtract.IsForbiddenPaperLog(r.ManifestJson), Is.False);
		JObject m = JObject.Parse(r.ManifestJson);
		Assert.That((string)m["kind"], Is.EqualTo("extract"));
		Assert.That((string)m["profile"], Is.EqualTo("mvp"));
		Assert.That((string)m["decoder_layout"], Is.EqualTo("mvp_lmrm"));
		Assert.That((bool)m["claims_paper"], Is.False);
		Assert.That((string)m["backbone"], Is.EqualTo(NeuMatExLmrmExtract.MvpBackboneTag));
		Assert.That((string)m["caption"], Is.EqualTo(NeuMatExLmrmExtract.UiCaption));
		Assert.That((int)m["nm_gbuffer_channels"], Is.EqualTo(9));
		Assert.Throws<ArgumentException>(() => NeuMatExLmrmExtract.RequireInferComplete(r));
		Assert.Throws<ArgumentException>(() => NeuMatExLmrmExtract.RequirePaperWan13B(r));
	}

	[Test]
	public void Run_MissingWeights_FailsClosed() {
		NeuMatExLmrmResult r = NeuMatExLmrmExtract.Run(Job());
		Assert.That(r.Ok, Is.False);
		Assert.That(r.InferComplete, Is.False);
		Assert.That(r.Stage, Is.EqualTo("error"));
		Assert.That(r.Error, Does.Contain("fail closed"));
		Assert.That(r.Error, Does.Contain("Wan"));
	}

	[Test]
	public void Run_EmptyDir_NoSilentSuccess() {
		string dir = Path.Combine(Path.GetTempPath(), "neumatex-t5-no-wan-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		try {
			Assert.That(NeuMatExLmrmExtract.WanWeightsPresent(dir), Is.False);
			Assert.That(NeuMatExLmrmExtract.ReducedWeightsPresent(dir), Is.False);
			var job = Job();
			job.WeightSearchDirectory = dir;
			NeuMatExLmrmResult r = NeuMatExLmrmExtract.Run(job);
			Assert.That(r.Ok, Is.False);
			Assert.That(r.Error, Does.Contain("missing"));
		} finally {
			Directory.Delete(dir, true);
		}
	}

	[Test]
	public void Run_PaperProfile_Fails() {
		NeuMatExLmrmResult r = NeuMatExLmrmExtract.Run(Job("paper"));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("paper"));
		Assert.That(r.Error, Does.Contain("T8"));
	}

	[Test]
	public void Run_PathCProfile_FailsCosmosMix() {
		NeuMatExLmrmResult r = NeuMatExLmrmExtract.Run(Job("path_c"));
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("path_c"));
	}

	[Test]
	public void Run_CosmosCorpus_Fails() {
		var job = Job();
		job.Corpus = NeuMatExLmrmExtract.CorpusCosmosVideo2World;
		NeuMatExLmrmResult r = NeuMatExLmrmExtract.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("Cosmos"));
	}

	[Test]
	public void Run_UnnamedLayout_Fails() {
		var job = Job();
		job.DecoderLayout = "";
		NeuMatExLmrmResult r = NeuMatExLmrmExtract.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("decoder_layout"));
	}

	[Test]
	public void Run_A4Layout_Fails_NotWan() {
		var job = Job();
		job.DecoderLayout = NeuMatExDecoderLayout.A4Extract;
		NeuMatExLmrmResult r = NeuMatExLmrmExtract.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("a4_extract"));
	}

	[Test]
	public void Run_Table5Layout_Fails_NotWan() {
		var job = Job();
		job.DecoderLayout = NeuMatExDecoderLayout.Table5TrmBasis;
		NeuMatExLmrmResult r = NeuMatExLmrmExtract.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("table5"));
	}

	[Test]
	public void Run_KindGenerate_Fails() {
		var job = Job();
		job.Kind = NeuMatExGenerate.KindGenerate;
		NeuMatExLmrmResult r = NeuMatExLmrmExtract.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("generate"));
	}

	[Test]
	public void Run_OwnBasisKind_Fails() {
		var job = Job();
		job.Kind = NeuMatExExtractThreeNetTrain.KindOwnBasisTrain;
		NeuMatExLmrmResult r = NeuMatExLmrmExtract.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("own_basis_train"));
	}

	[Test]
	public void Run_BoundThreeNet_Fails() {
		var job = Job();
		job.BoundThreeNet = new NeuMatExThreeNetBackend(21);
		NeuMatExLmrmResult r = NeuMatExLmrmExtract.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("three-net"));
	}

	[Test]
	public void Run_Paper176Views_Fails() {
		var job = Job();
		job.ViewPolicy = NeuMatExLmrmExtract.ViewPolicyPaper176;
		NeuMatExLmrmResult r = NeuMatExLmrmExtract.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("17+6"));
	}

	[Test]
	public void Run_R78On16Gb_Fails() {
		var job = Job();
		job.ClaimR78OnArtist16Gb = true;
		job.Artist16GbDevice = true;
		NeuMatExLmrmResult r = NeuMatExLmrmExtract.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("200K"));
	}

	[Test]
	public void Run_UnlabeledPaperFlag_Fails() {
		var job = Job();
		job.ClaimsPaper = true;
		NeuMatExLmrmResult r = NeuMatExLmrmExtract.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("paper"));
	}

	[Test]
	public void Refuse_A4AndTable5_AsWan() {
		NeuMatExLmrmResult a4 = NeuMatExLmrmExtract.RefuseBindA4AsWan(new NeuMatExThreeNetBackend(21));
		Assert.That(a4.Ok, Is.False);
		Assert.That(a4.Error, Does.Contain("A.4"));
		NeuMatExLmrmResult t5 = NeuMatExLmrmExtract.RefuseBindTable5AsWan(
			NeuMatExThreeNetBackend.CreateTable5(21));
		Assert.That(t5.Ok, Is.False);
		Assert.That(t5.Error, Does.Contain("Table 5"));
	}

	[Test]
	public void Generate_IsNotLmrmExtract() {
		NeuMatExGenerateResult r = NeuMatExLmrmExtract.RefuseGenerateAsExtract(new NeuMatExGenerateJob {
			Kind = NeuMatExGenerate.KindGenerate,
			Profile = "mvp"
		});
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("path_c"));
	}

	[Test]
	public void ReducedCheckpoint_WithDummyFile_StillNotWan13B() {
		string dir = Path.Combine(Path.GetTempPath(), "neumatex-t5-dummy-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		try {
			File.WriteAllText(Path.Combine(dir, NeuMatExLmrmExtract.ReducedCheckpointFileName), "not-wan");
			var job = Job();
			job.WeightSearchDirectory = dir;
			NeuMatExLmrmResult r = NeuMatExLmrmExtract.Run(job);
			Assert.That(r.Ok, Is.False);
			Assert.That(r.Error, Does.Contain("not wired"));
			Assert.That(r.Error, Does.Contain("Wan 1.3B"));
			Assert.That(NeuMatExLmrmExtract.PaperDitWidth, Is.EqualTo(1536));
			Assert.That(NeuMatExLmrmExtract.PaperTrainSteps, Is.EqualTo(200000));
		} finally {
			Directory.Delete(dir, true);
		}
	}

	[Test]
	public void Source_MustNotImplementWan13B() {
		string path = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "_gm", "Features", "NeuMatEx", "NeuMatExLmrmExtract.cs");
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("MUST NOT implement Wan 1.3B"));
		Assert.That(src, Does.Not.Contain("transformer block loop"));
		Assert.That(src, Does.Not.Contain("for (int block = 0; block < 30"));
	}
}
