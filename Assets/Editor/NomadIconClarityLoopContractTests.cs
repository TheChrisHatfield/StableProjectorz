using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using spz;
using UnityEngine;

// Icon-clarity loop (Nomad parity pass): guards the Close header glyph and the
// WhereEmpty workflow-mode glyph so they cannot silently regress to the wrong affordance.
public sealed class NomadIconClarityLoopContractTests {
	static string ReadSource(string relativeUnderAssets) {
		string path = Path.Combine(Application.dataPath, relativeUnderAssets);
		Assert.That(File.Exists(path), Is.True, path);
		return File.ReadAllText(path);
	}

	[Test]
	public void StudioLineIcon_HasCloseGlyph_AppendedLast() {
		string src = ReadSource(Path.Combine("_gm", "_Core", "UI (reusable)", "UiRuntimeSprites.cs"));
		Assert.That(Regex.IsMatch(src, @"Close,\s*\}"), Is.True, "Close must be appended last in StudioLineIcon");
		Assert.That(src, Does.Contain("case StudioLineIcon.Close:"));
	}

	[Test]
	public void AddonManagerHeader_CloseButton_UsesCloseGlyph_NotBackChevron() {
		string src = ReadSource(Path.Combine("_gm", "Features", "AddonSystem", "AddonManager_UI.cs"));
		Assert.That(Regex.IsMatch(src, "\"CloseButton\"[\\s\\S]{0,160}?return StudioLineIcon\\.Close;"), Is.True,
			"CloseButton must map to StudioLineIcon.Close");
	}

	// Pixel-level check (texture rows are y-up after the glyph flip, so UI y maps to 63 - y).
	[Test]
	public void NoColorDrop_HasTeardropTipAtTop_NotInvertedArrow() {
		UiRuntimeSprites.ClearLineIconCache();
		var tex = UiRuntimeSprites.GetLineIcon(StudioLineIcon.Drop).texture;
		// Tip sits at UI (32,10) -> row 53. Old glyph had its belly arc on top, leaving this area empty.
		Assert.That(MaxAlphaInBox(tex, 30, 34, 50, 56), Is.GreaterThan(0.5f), "teardrop tip missing");
		UiRuntimeSprites.ClearLineIconCache();
	}

	[Test]
	public void WhereEmptyBucket_HasHandleArcAboveRim_WithOpenCentre() {
		UiRuntimeSprites.ClearLineIconCache();
		var tex = UiRuntimeSprites.GetLineIcon(StudioLineIcon.Bucket).texture;
		// Handle crown at UI y~8 -> row ~55 is drawn; the centre between handle and rim (UI y~18) stays open.
		Assert.That(MaxAlphaInBox(tex, 28, 36, 52, 58), Is.GreaterThan(0.5f), "bucket handle missing");
		Assert.That(MaxAlphaInBox(tex, 30, 34, 42, 48), Is.LessThan(0.2f), "bucket centre should be open under handle");
		UiRuntimeSprites.ClearLineIconCache();
	}

	static float MaxAlphaInBox(Texture2D tex, int x0, int x1, int y0, int y1) {
		float max = 0f;
		for (int y = y0; y <= y1; y++)
			for (int x = x0; x <= x1; x++)
				max = Mathf.Max(max, tex.GetPixel(x, y).a);
		return max;
	}

	[Test]
	public void WorkflowRibbon_WhereEmptyMode_UsesBucketFillGlyph_NotFullscreenExpand() {
		string src = ReadSource(Path.Combine("_gm", "Features", "StableDiffusion", "WorkflowToolsRibbon SD", "WorkflowRibbon_UI.cs"));
		Assert.That(src, Does.Contain("_WhereEmpty_UI as MonoBehaviour, _WhereEmpty_UI != null && _WhereEmpty_UI.isOn, StudioLineIcon.Bucket, t, selectionChromeOnly: false);"));
		Assert.That(src, Does.Contain("_WhereEmpty_UI as MonoBehaviour, _WhereEmpty_UI != null && _WhereEmpty_UI.isOn, StudioLineIcon.Bucket, t, selectionChromeOnly: true);"));
		Assert.That(src, Does.Not.Contain("_WhereEmpty_UI != null && _WhereEmpty_UI.isOn, StudioLineIcon.Expand"));
	}
}
