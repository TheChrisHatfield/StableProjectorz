using System;
using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using spz.NeuMatEx;

// NeuMatEx_REV T8 paper-profile Wan 1.3B 17+6 (R5 / R17 / R202 / R204).
// Not Cosmos Generate. Not T10 Table 5. Do not download Wan.
public sealed class NeuMatExPaperLmrmContractTests {

	static NeuMatExPaperLmrmJob PaperJob() {
		return new NeuMatExPaperLmrmJob {
			Kind = NeuMatExPaperLmrm.KindExtract,
			Profile = NeuMatExPaperLmrm.ProfilePaper,
			ViewPolicy = NeuMatExPaperLmrm.ViewPolicyPaper176,
			DecoderLayout = NeuMatExThreeNetBackend.DecoderLayout,
			OrbitalCount = 17,
			CanonicalCount = 6,
			WanWeightsPresent = false
		};
	}

	static NeuMatExPaperLmrmJob MvpSixLive() {
		return new NeuMatExPaperLmrmJob {
			Kind = NeuMatExPaperLmrm.KindExtract,
			Profile = NeuMatExPaperLmrm.ProfileMvp,
			ViewPolicy = NeuMatExPaperLmrm.ViewPolicySixLive,
			DecoderLayout = NeuMatExThreeNetBackend.DecoderLayout,
			OrbitalCount = 0,
			CanonicalCount = 6,
			WanWeightsPresent = false
		};
	}

	[Test]
	public void LockViews_MvpSixLive_Allowed_LogsMvp() {
		NeuMatExPaperLmrmResult r = NeuMatExPaperLmrm.LockViews(MvpSixLive());
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.LoggedProfile, Is.EqualTo("mvp"));
		Assert.That(r.ViewPolicy, Is.EqualTo(NeuMatExPaperLmrm.ViewPolicySixLive));
		NeuMatExPaperLmrm.RequireLoggedMvp(r);
		Assert.That(r.InferenceRan, Is.False);
	}

	[Test]
	public void LockViews_Paper_SixLive_Fails() {
		NeuMatExPaperLmrmJob job = PaperJob();
		job.ViewPolicy = NeuMatExPaperLmrm.ViewPolicySixLive;
		job.OrbitalCount = 0;
		job.CanonicalCount = 6;
		NeuMatExPaperLmrmResult r = NeuMatExPaperLmrm.LockViews(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("6-view"));
	}

	[Test]
	public void LockViews_Paper_FewerThan17Plus6_Fails() {
		NeuMatExPaperLmrmJob job = PaperJob();
		job.OrbitalCount = 16;
		job.CanonicalCount = 6;
		NeuMatExPaperLmrmResult r = NeuMatExPaperLmrm.LockViews(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("17 orbital"));
	}

	[Test]
	public void LockViews_Paper_MissingCanonical_Fails() {
		NeuMatExPaperLmrmJob job = PaperJob();
		job.CanonicalCount = 5;
		NeuMatExPaperLmrmResult r = NeuMatExPaperLmrm.LockViews(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("6 canonical"));
	}

	[Test]
	public void LockViews_PadSixTo23_Fails() {
		NeuMatExPaperLmrmJob job = PaperJob();
		job.PadSixToTwentyThree = true;
		NeuMatExPaperLmrmResult r = NeuMatExPaperLmrm.LockViews(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("23"));
	}

	[Test]
	public void Run_EmptyDir_NoDownload_FailsClosed() {
		string dir = Path.Combine(Path.GetTempPath(), "neumatex-t8-no-wan-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(dir);
		try {
			Assert.That(NeuMatExLmrmExtract.WanWeightsPresent(dir), Is.False);
			NeuMatExPaperLmrmJob job = PaperJob();
			job.WeightSearchDirectory = dir;
			NeuMatExPaperLmrmResult r = NeuMatExPaperLmrm.Run(job);
			Assert.That(r.Ok, Is.False);
			Assert.That(r.Error, Does.Contain("MUST NOT download"));
			Assert.That(Directory.GetFiles(dir).Length, Is.EqualTo(0));
		} finally {
			Directory.Delete(dir, true);
		}
	}

	[Test]
	public void Run_NoWanWeights_FailsClosed() {
		NeuMatExPaperLmrmResult r = NeuMatExPaperLmrm.Run(PaperJob());
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("Wan"));
		Assert.That(r.Error, Does.Contain("MUST NOT download"));
		Assert.That(r.Stage, Is.EqualTo("error"));
		Assert.That(r.InferenceRan, Is.False);
		NeuMatExPaperLmrm.RequirePaperArchRecorded(r.ManifestJson);
		Assert.That(r.LoggedProfile, Is.EqualTo("paper"));
	}

	[Test]
	public void Run_MvpSixLive_NoWan_FailsClosed() {
		NeuMatExPaperLmrmResult r = NeuMatExPaperLmrm.Run(MvpSixLive());
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("Wan"));
		Assert.That(r.InferenceRan, Is.False);
		Assert.That(r.LoggedProfile, Is.EqualTo("mvp"));
		JObject m = JObject.Parse(r.ManifestJson);
		Assert.That((string)m["profile"], Is.EqualTo("mvp"));
		Assert.That((bool)m["claims_paper"], Is.False);
		Assert.That((bool)m["inference_ran"], Is.False);
	}

	[Test]
	public void Run_WeightsPresent_StillFailsClosed_NoFakeDit() {
		NeuMatExPaperLmrmJob job = PaperJob();
		job.WanWeightsPresent = true;
		NeuMatExPaperLmrmResult r = NeuMatExPaperLmrm.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("not wired"));
		Assert.That(r.InferenceRan, Is.False);
	}

	[Test]
	public void Run_PathC_Fails() {
		NeuMatExPaperLmrmJob job = PaperJob();
		job.Profile = NeuMatExPaperLmrm.ProfilePathC;
		NeuMatExPaperLmrmResult r = NeuMatExPaperLmrm.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("path_c"));
	}

	[Test]
	public void Run_GenerateKind_Fails_NotCosmos() {
		NeuMatExPaperLmrmJob job = PaperJob();
		job.Kind = NeuMatExPaperLmrm.KindGenerate;
		NeuMatExPaperLmrmResult r = NeuMatExPaperLmrm.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("Cosmos"));
	}

	[Test]
	public void Run_Table5Layout_Fails() {
		NeuMatExPaperLmrmJob job = PaperJob();
		job.DecoderLayout = NeuMatExThreeNetBackend.DecoderLayoutTable5;
		NeuMatExPaperLmrmResult r = NeuMatExPaperLmrm.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("4x64"));
	}

	[Test]
	public void PaperArch_MatchesR204() {
		JObject a = NeuMatExPaperLmrm.PaperArchFields();
		Assert.That((string)a["backbone"], Is.EqualTo("Wan2.1-1.3B"));
		Assert.That((int)a["dit_blocks"], Is.EqualTo(30));
		Assert.That((int)a["dit_width"], Is.EqualTo(1536));
		Assert.That((int)a["dit_heads"], Is.EqualTo(12));
		Assert.That((int)a["dit_ffn_inner"], Is.EqualTo(8960));
		Assert.That((string)a["patch"], Is.EqualTo("1x2x2"));
		Assert.That((string)a["rope"], Is.EqualTo("3d"));
		Assert.That((int)a["timestep"], Is.EqualTo(0));
		Assert.That((int)a["input_h"], Is.EqualTo(512));
		Assert.That((int)a["orbital_video_vae"], Is.EqualTo(17));
		Assert.That((int)a["canonical_image_vae"], Is.EqualTo(6));
		NeuMatExPaperLmrm.RequirePaperArchRecorded(a.ToString());
	}

	[Test]
	public void Caption_NotGenerate() {
		Assert.That(NeuMatExPaperLmrm.IsForbiddenCaption("NeuMatEx generate"), Is.True);
		Assert.That(NeuMatExPaperLmrm.UiCaption, Is.EqualTo("LMRM extract"));
		Assert.That(NeuMatExPaperLmrm.IsForbiddenCaption(NeuMatExPaperLmrm.UiCaption), Is.False);
	}

	[Test]
	public void RequireLoggedMvp_ThrowsOnPaper() {
		var r = new NeuMatExPaperLmrmResult { LoggedProfile = "paper" };
		Assert.Throws<ArgumentException>(() => NeuMatExPaperLmrm.RequireLoggedMvp(r));
	}

	[Test]
	public void LockLayout_Paper_A4Extract_Ok() {
		NeuMatExPaperLmrmResult r = NeuMatExPaperLmrm.LockLayout(PaperJob());
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.LoggedProfile, Is.EqualTo("paper"));
		Assert.That(r.ViewPolicy, Is.EqualTo(NeuMatExPaperLmrm.ViewPolicyPaper176));
	}

	// Loop 22 (b9): negative or empty view counts must not pass the gate as Ok.
	[Test]
	public void Q_Loop22_MvpNegativeOrbitalCount_Refused() {
		var job = new NeuMatExPaperLmrmJob {
			Kind = NeuMatExPaperLmrm.KindExtract,
			Profile = NeuMatExPaperLmrm.ProfileMvp,
			ViewPolicy = NeuMatExPaperLmrm.ViewPolicySixLive,
			DecoderLayout = NeuMatExDecoderLayout.MvpLmrm,
			OrbitalCount = -3,
			CanonicalCount = 6
		};
		NeuMatExPaperLmrmResult r = NeuMatExPaperLmrm.LockViews(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("non-negative"));
	}

	[Test]
	public void Q_Loop22_MvpZeroViews_Refused() {
		var job = new NeuMatExPaperLmrmJob {
			Kind = NeuMatExPaperLmrm.KindExtract,
			Profile = NeuMatExPaperLmrm.ProfileMvp,
			ViewPolicy = NeuMatExPaperLmrm.ViewPolicySixLive,
			DecoderLayout = NeuMatExDecoderLayout.MvpLmrm,
			OrbitalCount = 0,
			CanonicalCount = 0
		};
		NeuMatExPaperLmrmResult r = NeuMatExPaperLmrm.LockViews(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("at least one view"));
	}
}
