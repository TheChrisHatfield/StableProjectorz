using NUnit.Framework;
using spz;
using UnityEngine;

/// <summary>
/// Dock overall-progress row: time-left formatting must be readable at each scale.
/// </summary>
public sealed class DockOverallProgressContractTests {

	[Test]
	public void FormatDuration_SecondsOnly() {
		Assert.That(DownloadManager2Dock_UI.FormatDuration(5f), Is.EqualTo("5s"));
	}

	[Test]
	public void FormatDuration_RoundsUpPartialSeconds() {
		Assert.That(DownloadManager2Dock_UI.FormatDuration(4.2f), Is.EqualTo("5s"));
	}

	[Test]
	public void FormatDuration_MinutesAndSeconds() {
		Assert.That(DownloadManager2Dock_UI.FormatDuration(75f), Is.EqualTo("1m 15s"));
	}

	[Test]
	public void FormatDuration_HoursAndMinutes() {
		Assert.That(DownloadManager2Dock_UI.FormatDuration(3725f), Is.EqualTo("1h 2m"));
	}

	[Test]
	public void TrimSlopeSamples_DropsStaleFirstPointWhenOnlyTwoRemain() {
		var samples = new System.Collections.Generic.List<Vector2> {
			new Vector2(0f, 0.1f),
			new Vector2(12f, 0.5f),
		};
		DownloadManager2Dock_UI.TrimSlopeSamples(samples, 12f, 10f);
		Assert.That(samples.Count, Is.EqualTo(1));
		Assert.That(samples[0].x, Is.EqualTo(12f));
	}

	[Test]
	public void FormatDuration_BadOrHugeValues_StayReadable() {
		Assert.That(DownloadManager2Dock_UI.FormatDuration(float.NaN), Is.EqualTo("…"));
		Assert.That(DownloadManager2Dock_UI.FormatDuration(float.PositiveInfinity), Is.EqualTo("…"));
		Assert.That(DownloadManager2Dock_UI.FormatDuration(-3f), Is.EqualTo("…"));
		Assert.That(DownloadManager2Dock_UI.FormatDuration(50f * 3600f), Is.EqualTo("2d+"));
	}
}
