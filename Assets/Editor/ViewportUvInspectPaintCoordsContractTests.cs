using System.IO;
using NUnit.Framework;
using UnityEngine;
using spz;

public sealed class ViewportUvInspectPaintCoordsContractTests {

	[Test]
	public void BrushShader_IncludesUvLayoutStrokeRouting() {
		string brush = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "Shaders (Brushing)", "Object3d_BrushShader.shader"));
		string noCvt = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "Shaders (Brushing)", "Object3d_BrushShader_NoConservativeRaster.shader"));
		Assert.That(brush, Does.Contain("SpvUvInspectBrushSpace.cginc"));
		Assert.That(brush, Does.Contain("SpvBrushTestScreenPos"));
		Assert.That(brush, Does.Contain("uvLayoutScreenPos"));
		Assert.That(brush, Does.Contain("paintFlattenedAtlas"));
		Assert.That(noCvt, Does.Contain("paintFlattenedAtlas"));
		string space = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "_Core", "Shader_Includes", "SpvUvInspectBrushSpace.cginc"));
		Assert.That(space, Does.Contain("SpvUvInspectLayoutClipPos"));
		Assert.That(space, Does.Contain("SpvMeshUvRawToComputeScreenPos"));
		string preview = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "View", "PreviewWithWireframe.shader"));
		Assert.That(preview, Does.Contain("return SpvUvInspectLayoutClipPos(uv)"));
		Assert.That(preview, Does.Contain("get_uv_pos(rawUv[0])"));
		Assert.That(preview, Does.Contain("o.uv = loopedUv[0];"));
		Assert.That(preview, Does.Contain("float3(i.uv.xy, i.sliceIx)"));
		Assert.That(preview, Does.Contain("o.renderIx = _GLOBAL_WarpIntoUVSpace01 > 0.5 ? 0 : renderIx"));
		Assert.That(preview, Does.Not.Contain("_GLOBAL_WarpIntoUVSpace01>0? IN[i].uv : loopedUV"),
			"UV Edit must sample looped 0–1 UVs; raw 1.x Clamp reads empty on extra UDIM tiles");
	}

	[Test]
	public void MaskPainter_ValveHooksPresent() {
		string mask = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "MaskPainter.cs"));
		string coords = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "ViewportUvInspectPaintCoords.cs"));
		Assert.That(mask, Does.Contain("ViewportUvInspectPaintCoords.PrepareBrushStrokeCoords"));
		Assert.That(mask, Does.Contain("ViewportUvInspectPaintCoords.EnsureBrushShaderGlobals"));
		Assert.That(coords, Does.Contain("TryViewport01ToMeshUvRaw"));
		Assert.That(coords, Does.Contain("RoutesBrushThroughUvLayoutSpace"));
	}

	[Test]
	public void MeshUvRoundTrip_MatchesForwardAtIdentityNavigate() {
		// Pure math: zoom=1, no pan, aspect 1 — forward then inverse should recover UV.
		Vector2 meshUv = new Vector2(1.35f, 0.42f);
		Vector2 vp = ViewportUvInspectPaintCoords.MeshUvRawToViewport01(meshUv);
		Assert.That(ViewportUvInspectPaintCoords.TryViewport01ToMeshUvRaw(vp, out Vector2 back), Is.True);
		Assert.That(back.x, Is.EqualTo(meshUv.x).Within(0.002f));
		Assert.That(back.y, Is.EqualTo(meshUv.y).Within(0.002f));
	}
}
