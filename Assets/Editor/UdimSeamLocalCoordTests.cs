using NUnit.Framework;
using spz;
using UnityEngine;

/// <summary>
/// UV 1.0 stays on the first UDIM. Repeat folded that exact edge back to local 0, so a seam pick
/// sampled the opposite side of the tile.
/// </summary>
public sealed class UdimSeamLocalCoordTests {

	[Test]
	public void ExactIntegerUv_StaysOnTheFarEdgeOfThePreviousTile() {
		int tile = Mathf.Max(0, Mathf.CeilToInt(1f) - 1);
		Assert.That(tile, Is.EqualTo(0));
		Assert.That(ViewportUvInspectPaintCoords.UdimLocal01(1f, tile), Is.EqualTo(1f));

		int next = Mathf.Max(0, Mathf.CeilToInt(1.35f) - 1);
		Assert.That(next, Is.EqualTo(1));
		Assert.That(ViewportUvInspectPaintCoords.UdimLocal01(1.35f, next), Is.EqualTo(0.35f).Within(0.0001f));
		Assert.That(ViewportUvInspectPaintCoords.UdimLocal01(0.2f, 0), Is.EqualTo(0.2f).Within(0.0001f));
	}
}
