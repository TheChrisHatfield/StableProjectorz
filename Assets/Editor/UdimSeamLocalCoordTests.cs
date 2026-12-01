using System.IO;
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

	[Test]
	public void NativeUdimTile2_AtU1_SamplesWithOffset10NotFracFallback() {
		var sectors = new[] { new UDIM_Sector(0, 0), new UDIM_Sector(1, 0) };
		Vector2 uvSeam = new Vector2(1f, 0.4f);
		Assert.That(ViewportUvInspectPaintCoords.ShaderUvToSlice(uvSeam, sectors), Is.EqualTo(1),
			"overlapping AABB still assigns U=1 to 1002");
		Vector2 localSeam = ViewportUvInspectPaintCoords.ShaderLoopUv(uvSeam, sectors);
		Assert.That(localSeam.x, Is.EqualTo(0f).Within(0.0001f),
			"1002 must sample uv-(1,0); frac() was local 0.999 (offset 0,0)");
		Assert.That(localSeam.y, Is.EqualTo(0.4f).Within(0.0001f));

		Vector2 interior = ViewportUvInspectPaintCoords.ShaderLoopUv(new Vector2(1.35f, 0.2f), sectors);
		Assert.That(interior.x, Is.EqualTo(0.35f).Within(0.0001f));
		Assert.That(interior.y, Is.EqualTo(0.2f).Within(0.0001f));
		Vector2 right = ViewportUvInspectPaintCoords.ShaderLoopUv(new Vector2(2.0f, 0.5f), sectors);
		Assert.That(right.x, Is.EqualTo(1f).Within(0.0001f));
		Assert.That(right.y, Is.EqualTo(0.5f).Within(0.0001f));
	}

	[Test]
	public void Tile1_InteriorUnchangedWhen1002AlsoExists() {
		var sectors = new[] { new UDIM_Sector(0, 0), new UDIM_Sector(1, 0) };
		Vector2 local = ViewportUvInspectPaintCoords.ShaderLoopUv(new Vector2(0.2f, 0.3f), sectors);
		Assert.That(ViewportUvInspectPaintCoords.ShaderUvToSlice(new Vector2(0.2f, 0.3f), sectors), Is.EqualTo(0));
		Assert.That(local.x, Is.EqualTo(0.2f).Within(0.0001f));
		Assert.That(local.y, Is.EqualTo(0.3f).Within(0.0001f));
	}

	[Test]
	public void Tile1_UnchangedWhenOnly1001Exists() {
		var onlyFirst = new[] { new UDIM_Sector(0, 0) };
		Assert.That(ViewportUvInspectPaintCoords.ShaderUvToSlice(new Vector2(0.2f, 0.3f), onlyFirst), Is.EqualTo(0));
		Vector2 interior = ViewportUvInspectPaintCoords.ShaderLoopUv(new Vector2(0.2f, 0.3f), onlyFirst);
		Assert.That(interior.x, Is.EqualTo(0.2f).Within(0.0001f));
		Assert.That(interior.y, Is.EqualTo(0.3f).Within(0.0001f));
		Vector2 edge = ViewportUvInspectPaintCoords.ShaderLoopUv(new Vector2(1f, 0.5f), onlyFirst);
		Assert.That(edge.x, Is.EqualTo(1f).Within(0.0001f),
			"with no 1002 slice, U=1 stays local 1 on tile 1");
		Assert.That(edge.y, Is.EqualTo(0.5f).Within(0.0001f));
	}

	[Test]
	public void LoopUvCginc_SubtractsMatchedSectorOrigin() {
		string cginc = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "_Core", "Shader_Includes", "UDIM_AutoDefines.cginc"));
		Assert.That(cginc, Does.Contain("udimSectorOrigin"));
		Assert.That(cginc, Does.Contain("saturate(uv - udimSectorOrigin(ix))"));
		int originFn = cginc.IndexOf("float2 udimSectorOrigin", System.StringComparison.Ordinal);
		int loopFn = cginc.IndexOf("float2 loopUV", System.StringComparison.Ordinal);
		int sliceFn = cginc.IndexOf("int uv_to_renderTargIX", System.StringComparison.Ordinal);
		Assert.That(sliceFn, Is.GreaterThanOrEqualTo(0));
		Assert.That(loopFn, Is.GreaterThan(sliceFn), "loopUV must see the slice index so it can subtract that tile's origin");
		Assert.That(originFn, Is.GreaterThan(sliceFn));
	}
}
