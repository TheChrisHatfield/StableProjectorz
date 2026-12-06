using System;
using NUnit.Framework;
using spz.NeuMatEx;

// NeuMatEx_REV T9 16 GB sequential-load gate (R8 / R35 / R60 / R105).
// Paper Table 5 and Cosmos 64xA100 MUST NOT claim 16 GB success.
// Peak stays unmeasured — tests MUST NOT assert invented GB figures.
public sealed class NeuMatExSequentialLoadContractTests {

	static NeuMatExSequentialLoadJob Job() => new NeuMatExSequentialLoadJob();

	[Test]
	public void DeviceGate_Artist16GbPlusClaimPaper_Table5_Fails() {
		bool refuse = NeuMatExDeviceGate.TryRefusePaperClaimOnArtist16Gb(
			true, true, NeuMatExDeviceGate.Artist16GbLabel,
			NeuMatExDeviceGate.RecipeTable5Paper, out string err);
		Assert.That(refuse, Is.True);
		Assert.That(err, Does.Contain("16 GB"));
		Assert.That(err, Does.Contain("Table 5"));
	}

	[Test]
	public void DeviceGate_Artist16GbPlusClaimPaper_Cosmos64xA100_Fails() {
		bool refuse = NeuMatExDeviceGate.TryRefusePaperClaimOnArtist16Gb(
			true, true, NeuMatExDeviceGate.Artist16GbLabel,
			NeuMatExDeviceGate.RecipeCosmos64xA100, out string err);
		Assert.That(refuse, Is.True);
		Assert.That(err, Does.Contain("16 GB"));
		Assert.That(err, Does.Contain("64xA100"));
	}

	[Test]
	public void DeviceGate_ClaimPaperWithoutArtist16Gb_DoesNotRefuse() {
		bool refuse = NeuMatExDeviceGate.TryRefusePaperClaimOnArtist16Gb(
			false, true, "labeled_non_16gb",
			NeuMatExDeviceGate.RecipeTable5Paper, out string err);
		Assert.That(refuse, Is.False);
		Assert.That(err, Is.Null);
	}

	[Test]
	public void Run_PolicyWalk_PeakUnmeasured_DoesNotClaim16GbSuccess() {
		NeuMatExSequentialLoadResult r = NeuMatExSequentialLoad.Run(Job());
		Assert.That(r.Ok, Is.True, r.Error);
		// t9 loop 37 / both: the list is a policy check, not an executed walk.
		Assert.That(r.StagesPolicyChecked, Is.EqualTo(NeuMatExSequentialLoad.SequentialStages));
		Assert.That(r.StagesExecuted, Is.False);
		Assert.That(r.PeakMeasured, Is.False);
		Assert.That(r.PeakStatus, Is.EqualTo(NeuMatExDeviceGate.PeakStatusUnmeasured));
		Assert.That(r.Claims16GbSuccess, Is.False);
		Assert.That(r.PolicyCapGb, Is.EqualTo(16));
		Assert.Throws<ArgumentException>(() => NeuMatExSequentialLoad.RequireMeasuredPeak(r));
	}

	[Test]
	public void Run_ClaimPaperTable5On16Gb_Fails() {
		var job = Job();
		job.Artist16GbDevice = true;
		job.ClaimPaperSuccessOnArtist16Gb = true;
		job.PaperRecipe = NeuMatExDeviceGate.RecipeTable5Paper;
		NeuMatExSequentialLoadResult r = NeuMatExSequentialLoad.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("16 GB"));
		Assert.That(r.Error, Does.Contain("Table 5"));
		Assert.That(r.PeakMeasured, Is.False);
		Assert.That(r.Claims16GbSuccess, Is.False);
	}

	[Test]
	public void Run_ClaimPaperCosmos64xA100On16Gb_Fails() {
		var job = Job();
		job.Artist16GbDevice = true;
		job.ClaimPaperSuccessOnArtist16Gb = true;
		job.PaperRecipe = NeuMatExDeviceGate.RecipeCosmos64xA100;
		NeuMatExSequentialLoadResult r = NeuMatExSequentialLoad.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("16 GB"));
		Assert.That(r.Error, Does.Contain("64xA100"));
	}

	[Test]
	public void Run_ConcurrentResidents_Fails() {
		var job = Job();
		job.ConcurrentResidents = true;
		NeuMatExSequentialLoadResult r = NeuMatExSequentialLoad.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("resident"));
	}

	[Test]
	public void Run_InventedPeakGb_Fails() {
		var job = Job();
		job.InventedPeakGb = 12.0;
		NeuMatExSequentialLoadResult r = NeuMatExSequentialLoad.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("invent"));
		Assert.That(r.PeakStatus, Is.EqualTo(NeuMatExDeviceGate.PeakStatusUnmeasured));
	}

	[Test]
	public void Run_WeightSizeAsPeak_Fails() {
		var job = Job();
		job.ClaimPeakFromWeightSize = true;
		NeuMatExSequentialLoadResult r = NeuMatExSequentialLoad.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("weight size"));
	}

	[Test]
	public void Run_Cartridge14GbPie_Fails() {
		var job = Job();
		job.ClaimCartridge14GbPie = true;
		NeuMatExSequentialLoadResult r = NeuMatExSequentialLoad.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("14 GB"));
	}

	[Test]
	public void T10_LockLayout_UsesSharedGate_ClaimPaperOn16Gb() {
		var job = new NeuMatExPathCThreeNetJob {
			Kind = NeuMatExPathCThreeNetTrain.KindPathCThreeNetTrain,
			Profile = NeuMatExPathCThreeNetTrain.ProfilePathC,
			DecoderLayout = NeuMatExThreeNetBackend.DecoderLayoutTable5,
			Corpus = NeuMatExPathCThreeNetTrain.CorpusTable4Coupled,
			Artist16GbDevice = true,
			ClaimPaperSuccessOnArtist16Gb = true
		};
		NeuMatExPathCThreeNetResult r = NeuMatExPathCThreeNetTrain.LockLayout(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Is.EqualTo(NeuMatExDeviceGate.ErrorTable5On16Gb));
	}

	[Test]
	public void T11_Run_ClaimCosmos64xA100On16Gb_Fails() {
		var job = new NeuMatExGenerateJob {
			Kind = NeuMatExGenerate.KindGenerate,
			Profile = NeuMatExGenerate.ProfilePathC,
			T10 = NeuMatExThreeNetBackend.CreateTable5(21),
			Artist16GbDevice = true,
			ClaimPaperSuccessOnArtist16Gb = true,
			ConditionViewCount = 16
		};
		NeuMatExGenerateResult r = NeuMatExGenerate.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("16 GB"));
		Assert.That(r.Error, Does.Contain("64xA100"));
	}
}
