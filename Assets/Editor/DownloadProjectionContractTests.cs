using System.Collections.Generic;
using NUnit.Framework;
using spz;

/// <summary>
/// Overall projection for multi-file downloads: band ordering, announced-count behavior,
/// determinism, and that an unfinished or unknown total never reads as complete.
/// </summary>
public sealed class DownloadProjectionContractTests {

	static List<double[]> Files(params double[] doneTotalPairs) {
		var list = new List<double[]>();
		for (int i = 0; i + 1 < doneTotalPairs.Length; i += 2) {
			list.Add(new[] { doneTotalPairs[i], doneTotalPairs[i + 1] });
		}
		return list;
	}

	[Test]
	public void EmptyOrZeroTotal_GivesZeros() {
		DownloadProjection.Estimate(new List<double[]>(), 0, 1, out float lo, out float mid, out float hi);
		Assert.That(lo, Is.EqualTo(0f)); Assert.That(mid, Is.EqualTo(0f)); Assert.That(hi, Is.EqualTo(0f));
		DownloadProjection.Estimate(Files(0, 0), 0, 1, out lo, out mid, out hi);
		Assert.That(mid, Is.EqualTo(0f));
	}

	[Test]
	public void BandIsOrdered() {
		var files = Files(100, 100, 50, 200);
		DownloadProjection.Estimate(files, 0, 42, out float lo, out float mid, out float hi);
		Assert.That(lo, Is.LessThanOrEqualTo(mid));
		Assert.That(mid, Is.LessThanOrEqualTo(hi));
	}

	[Test]
	public void AnnouncedTotalEqualsSeen_BandCollapsesToDoneOverTotal() {
		// No unseen files: every sample is done / total, so the band has no width.
		var files = Files(100, 200, 100, 200);
		DownloadProjection.Estimate(files, 2, 7, out float lo, out float mid, out float hi);
		Assert.That(mid, Is.EqualTo(0.5f).Within(1e-4f));
		Assert.That(lo, Is.EqualTo(mid).Within(1e-6f));
		Assert.That(hi, Is.EqualTo(mid).Within(1e-6f));
	}

	[Test]
	public void UnknownTotal_WhileFirstFileDone_DoesNotReadAsComplete() {
		// One file fully done and no announced count: more files are expected, so the mid must stay below 100%.
		var files = Files(100, 100);
		DownloadProjection.Estimate(files, 0, 3, out float lo, out float mid, out float hi);
		Assert.That(mid, Is.LessThan(0.99f));
		Assert.That(hi, Is.LessThanOrEqualTo(0.99f + 1e-6f));
		Assert.That(lo, Is.LessThanOrEqualTo(mid));
	}

	[Test]
	public void AnnouncedCount_ParsesCommonBackendForms() {
		Assert.That(DownloadManager2InstallSignals.TryParseAnnouncedFileCount("Fetching 2/10 files", out int a), Is.True);
		Assert.That(a, Is.EqualTo(10));
		Assert.That(DownloadManager2InstallSignals.TryParseAnnouncedFileCount("file 2 of 7", out int b), Is.True);
		Assert.That(b, Is.EqualTo(7));
		Assert.That(DownloadManager2InstallSignals.TryParseAnnouncedFileCount("Fetching 10 files", out int c), Is.True);
		Assert.That(c, Is.EqualTo(10));
	}

	[Test]
	public void AnnouncedCount_SingleFileOrPlainLine_IsRejected() {
		Assert.That(DownloadManager2InstallSignals.TryParseAnnouncedFileCount("Fetching 1 file", out _), Is.False);
		Assert.That(DownloadManager2InstallSignals.TryParseAnnouncedFileCount("Successfully installed torch", out _), Is.False);
	}

	[Test]
	public void EstimateTotalMB_AnnouncedTotalEqualsSeen_MidIsSeenTotal() {
		// Two files, both fully known, announced count 2: projected total is exactly the seen total (300 MB).
		var files = Files(100, 100, 200, 200);
		DownloadProjection.EstimateTotalMB(files, 2, 5, out double lo, out double mid, out double hi);
		Assert.That(mid, Is.EqualTo(300.0).Within(1e-6));
		Assert.That(lo, Is.EqualTo(mid).Within(1e-6));
		Assert.That(hi, Is.EqualTo(mid).Within(1e-6));
	}

	[Test]
	public void EstimateTotalMB_UnknownTotal_ProjectsAtLeastSeen_AndBandIsOrdered() {
		// One file seen (done 100 of 100 MB); more files expected, so projected total must exceed what is done.
		var files = Files(100, 100);
		DownloadProjection.EstimateTotalMB(files, 0, 3, out double lo, out double mid, out double hi);
		Assert.That(lo, Is.GreaterThanOrEqualTo(100.0 - 1e-6));
		Assert.That(mid, Is.GreaterThan(100.0));
		Assert.That(lo, Is.LessThanOrEqualTo(mid));
		Assert.That(mid, Is.LessThanOrEqualTo(hi));
	}

	[Test]
	public void EstimateTotalMB_EmptyOrZero_GivesZeros() {
		DownloadProjection.EstimateTotalMB(new List<double[]>(), 0, 1, out double lo, out double mid, out double hi);
		Assert.That(mid, Is.EqualTo(0.0)); Assert.That(lo, Is.EqualTo(0.0)); Assert.That(hi, Is.EqualTo(0.0));
	}

	[Test]
	public void ExpectedTotal_ParsesBackendSizeNote() {
		// Captured line from the TRELLIS.2 first install.
		Assert.That(DownloadManager2InstallSignals.TryParseExpectedTotalMB(
			"This may take 10-30 minutes on first install (~14GB total). Please wait", out double gb), Is.True);
		Assert.That(gb, Is.EqualTo(14.0 * 1024).Within(1e-6));
		Assert.That(DownloadManager2InstallSignals.TryParseExpectedTotalMB("(~500 MB total)", out double mb), Is.True);
		Assert.That(mb, Is.EqualTo(500.0).Within(1e-6));
		Assert.That(DownloadManager2InstallSignals.TryParseExpectedTotalMB("Successfully installed torch", out _), Is.False);
	}

	[Test]
	public void ExpectedTotal_PriorCentersTotalEstimate() {
		// One file seen; backend says ~14000 MB. Projected total mid must sit inside the +/-10% prior band.
		var files = Files(100, 100);
		DownloadProjection.EstimateTotalMB(files, 0, 14000.0, 3, out double lo, out double mid, out double hi);
		Assert.That(mid, Is.InRange(12600.0, 15400.0));
		Assert.That(lo, Is.LessThanOrEqualTo(mid));
		Assert.That(mid, Is.LessThanOrEqualTo(hi));
	}

	[Test]
	public void ExpectedTotal_NeverProjectsBelowWhatIsSeen() {
		// More is already done than the stated prior: the projection must not drop below the seen total.
		var files = Files(20000, 20000);
		DownloadProjection.EstimateTotalMB(files, 0, 14000.0, 3, out double lo, out double mid, out double hi);
		Assert.That(lo, Is.GreaterThanOrEqualTo(20000.0 - 1e-6));
		Assert.That(mid, Is.GreaterThanOrEqualTo(20000.0 - 1e-6));
	}

	[Test]
	public void SameInputs_SameBand() {
		var files = Files(10, 40, 30, 60);
		DownloadProjection.Estimate(files, 0, 99, out float a, out float b, out float c);
		DownloadProjection.Estimate(files, 0, 99, out float a2, out float b2, out float c2);
		Assert.That(a2, Is.EqualTo(a)); Assert.That(b2, Is.EqualTo(b)); Assert.That(c2, Is.EqualTo(c));
	}

}
