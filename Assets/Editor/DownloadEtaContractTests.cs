using System.Collections.Generic;
using NUnit.Framework;
using spz;

/// <summary>
/// Download dock time-left: slope math for one download and the projected remaining size when the total is unknown.
/// Dock shows "~Xs left" from these; see DownloadManager2Dock_UI.JobEtaText / EstimateEta / UpdateOverall.
/// </summary>
public sealed class DownloadEtaContractTests {

	[Test]
	public void LinearSecondsLeft_UsesRecentSlope() {
		// 20% at t=0, 40% at t=10 -> 2%/s. At 40% there is 60% left -> 30 s.
		bool ok = DownloadProjection.TryLinearSecondsLeft(0, 0.2, 10, 0.4, 0.4, 1.0, out double s);
		Assert.IsTrue(ok);
		Assert.That(s, Is.EqualTo(30.0).Within(1e-6));
	}

	[Test]
	public void LinearSecondsLeft_NoForwardProgress_IsNotMeasurable() {
		Assert.IsFalse(DownloadProjection.TryLinearSecondsLeft(0, 0.5, 10, 0.5, 0.5, 1.0, out _));
	}

	[Test]
	public void LinearSecondsLeft_WindowTooShort_IsNotMeasurable() {
		Assert.IsFalse(DownloadProjection.TryLinearSecondsLeft(0, 0.1, 0.5, 0.2, 0.2, 1.0, out _));
	}

	[Test]
	public void LinearSecondsLeft_AlreadyComplete_IsZero() {
		Assert.IsTrue(DownloadProjection.TryLinearSecondsLeft(0, 0.5, 10, 1.0, 1.0, 1.0, out double s));
		Assert.That(s, Is.EqualTo(0.0));
	}

	[Test]
	public void TotalUnknown_ProjectsMoreBytesThanDone_SoTimeLeftIsShown() {
		// Two files seen: 1500 MB done of 2000 MB seen, no announced count, no backend total.
		var files = new List<double[]> {
			new double[] { 500, 1000 },
			new double[] { 1000, 1000 },
		};
		DownloadProjection.EstimateTotalMB(files, 0, 0, 1234, out double lo, out double mid, out double hi);
		Assert.That(mid, Is.GreaterThan(1500.0), "projected total must exceed done so remaining > 0");
		Assert.That(lo, Is.LessThanOrEqualTo(mid));
		Assert.That(mid, Is.LessThanOrEqualTo(hi));
	}

	[Test]
	public void TotalUnknown_NoFiles_ProjectsNothing() {
		DownloadProjection.EstimateTotalMB(new List<double[]>(), 0, 0, 1, out _, out double mid, out _);
		Assert.That(mid, Is.EqualTo(0.0));
	}
}
