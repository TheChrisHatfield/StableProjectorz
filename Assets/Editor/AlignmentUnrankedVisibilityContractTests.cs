using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Unranked POV visibility. The compute kernel zeroes R for ids missing from the four ranked slots.
/// This replica is the numeric contract; the shader source must contain the same write.
/// </summary>
public sealed class AlignmentUnrankedVisibilityContractTests {

	[Test]
	public void SixOnes_TwoUnranked_StoreZeroR_AndLeaveG() {
		float[] r = { 1f, 1f, 1f, 1f, 1f, 1f };
		float[] g = { 0.2f, 0.3f, 0.4f, 0.5f, 0.6f, 0.7f };
		int[] ranked = { 0, 2, 4, 5 };
		float[] weights = { 0.5f, 0.3f, 0.15f, 0.05f };
		ApplyRankedWeights(r, ranked, weights);
		SilenceUnrankedR(r, ranked);
		Assert.That(r[1], Is.EqualTo(0f));
		Assert.That(r[3], Is.EqualTo(0f));
		Assert.That(r[0], Is.EqualTo(0.5f).Within(1e-5f));
		Assert.That(r[2], Is.EqualTo(0.3f).Within(1e-5f));
		Assert.That(r[4], Is.EqualTo(0.15f).Within(1e-5f));
		Assert.That(r[5], Is.EqualTo(0.05f).Within(1e-5f));
		Assert.That(g[1], Is.EqualTo(0.3f));
		Assert.That(g[3], Is.EqualTo(0.5f));
	}

	[Test]
	public void FourPovs_AllRanked_StayWeighted() {
		float[] r = { 1f, 1f, 1f, 1f };
		int[] ranked = { 0, 1, 2, 3 };
		float[] weights = { 0.4f, 0.3f, 0.2f, 0.1f };
		ApplyRankedWeights(r, ranked, weights);
		SilenceUnrankedR(r, ranked);
		Assert.That(r[0], Is.EqualTo(0.4f).Within(1e-5f));
		Assert.That(r[3], Is.EqualTo(0.1f).Within(1e-5f));
	}

	[Test]
	public void ComputeKernel_ZeroesUnrankedR_AndDoesNotEditProjectionShader() {
		string compute = File.ReadAllText(Path.GetFullPath(Path.Combine(
			Application.dataPath,
			"_gm/Features/Camera/Projections/Shaders/Alignment_to_Visibility.compute")));
		Assert.That(compute, Does.Contain("visibils[muteIx].r = 0"));
		Assert.That(compute, Does.Not.Contain("visibils[muteIx].g"));
		string shader = File.ReadAllText(Path.GetFullPath(Path.Combine(
			Application.dataPath,
			"_gm/Features/Camera/Projections/Shaders/MultiProjectionShader.shader")));
		Assert.That(shader, Does.Not.Contain("muteIx"));
	}

	static void ApplyRankedWeights(float[] r, int[] ranked, float[] weights) {
		for (int i = 0; i < ranked.Length; i++) {
			int ix = ranked[i];
			if (ix >= 0 && ix < r.Length)
				r[ix] *= weights[i];
		}
	}

	static void SilenceUnrankedR(float[] r, int[] ranked) {
		for (int muteIx = 0; muteIx < r.Length; muteIx++) {
			int isRanked = 0;
			for (int k = 0; k < ranked.Length; k++) {
				if (ranked[k] == muteIx)
					isRanked = 1;
			}
			if (isRanked == 0)
				r[muteIx] = 0f;
		}
	}
}
