using NUnit.Framework;
using spz.NeuMatEx;

public sealed class NeuMatExContactSheetSplitContractTests {

	[Test]
	public void Split_4x4Sheet_YieldsSixteenEqualTiles() {
		NeuMatExContactSheetSplitResult r = NeuMatExContactSheetSplit.Split(2048, 2048, 4, 4, 16);
		Assert.That(r.Ok, Is.True, r.Error);
		Assert.That(r.Tiles.Count, Is.EqualTo(16));
		Assert.That(r.Tiles[0].W, Is.EqualTo(512));
		Assert.That(r.Tiles[0].H, Is.EqualTo(512));
		Assert.That(r.Tiles[15].X, Is.EqualTo(3 * 512));
		Assert.That(r.Tiles[15].Y, Is.EqualTo(3 * 512));
	}

	[Test]
	public void Split_NonDivisibleSheet_FailsClosed() {
		NeuMatExContactSheetSplitResult r = NeuMatExContactSheetSplit.Split(1000, 1000, 3, 3, 9);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Tiles.Count, Is.EqualTo(0));
		Assert.That(r.Error, Does.Contain("divide evenly"));
	}

	[Test]
	public void Split_SingleTile_FailsClosed_NoCopiesOfOneTile() {
		NeuMatExContactSheetSplitResult r = NeuMatExContactSheetSplit.Split(512, 512, 1, 1, 0);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("single tile"));
	}

	[Test]
	public void Split_CountMismatch_FailsClosed() {
		NeuMatExContactSheetSplitResult r = NeuMatExContactSheetSplit.Split(2048, 2048, 4, 4, 17);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("expected 17"));
	}

	[Test]
	public void Split_BadInputs_FailClosed() {
		Assert.That(NeuMatExContactSheetSplit.Split(0, 512, 2, 2, 4).Ok, Is.False);
		Assert.That(NeuMatExContactSheetSplit.Split(512, 512, 0, 2, 0).Ok, Is.False);
	}

	[Test]
	public void PaperTag_17Orbital_Then6Canonical() {
		Assert.That(NeuMatExContactSheetSplit.PaperTag(0, 23), Is.EqualTo("orbital"));
		Assert.That(NeuMatExContactSheetSplit.PaperTag(16, 23), Is.EqualTo("orbital"));
		Assert.That(NeuMatExContactSheetSplit.PaperTag(17, 23), Is.EqualTo("canonical"));
		Assert.That(NeuMatExContactSheetSplit.PaperTag(22, 23), Is.EqualTo("canonical"));
	}

	[Test]
	public void PaperTag_WrongTotal_Refuses() {
		Assert.That(NeuMatExContactSheetSplit.PaperTag(0, 6), Is.Empty, "six live views MUST NOT be tagged as paper 17+6");
	}

	[Test]
	public void ManifestLabel_ResampleIsAdaptation_NotPaper() {
		Assert.That(NeuMatExContactSheetSplit.ManifestResampleLabel(true), Is.EqualTo("adaptation:live_rt_resample_to_512"));
		Assert.That(NeuMatExContactSheetSplit.ManifestResampleLabel(false), Is.EqualTo("none"));
	}

	[Test]
	public void UnsplitSheet_IsRefusedByPaperLmrm() {
		var job = new NeuMatExPaperLmrmJob {
			Profile = "paper",
			ViewPolicy = NeuMatExPaperLmrm.ViewPolicyPaper176,
			ContactSheetUnsplit = true
		};
		NeuMatExPaperLmrmResult r = NeuMatExPaperLmrm.Run(job);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("split"));
	}

	// Loop 6 (b9): an int product of cols*rows wrapped to 2 here (3 * 1431655766 = 2^32 + 2) and passed expected=2.
	// The split must refuse it instead of looping billions of tiles.
	[Test]
	public void Q_Loop6_OverflowingTileProduct_IsRefused() {
		NeuMatExContactSheetSplitResult r = NeuMatExContactSheetSplit.Split(3, 1431655766, 3, 1431655766, 2);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Tiles.Count, Is.EqualTo(0));
		Assert.That(r.Error, Does.Contain("cap"));
	}

	[Test]
	public void Q_Loop6_TileCountAboveCap_IsRefused() {
		NeuMatExContactSheetSplitResult r = NeuMatExContactSheetSplit.Split(9, 9, 9, 9, 0);
		Assert.That(r.Ok, Is.False);
		Assert.That(r.Error, Does.Contain("cap"));
	}

	[Test]
	public void Q_Loop6_SmallSheetStillSplits_AtOrBelowCap() {
		NeuMatExContactSheetSplitResult r = NeuMatExContactSheetSplit.Split(8, 8, 8, 8, 64);
		Assert.That(r.Ok, Is.True);
		Assert.That(r.Tiles.Count, Is.EqualTo(64));
	}
}
