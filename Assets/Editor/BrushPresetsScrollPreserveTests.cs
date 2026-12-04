using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Tool-switch / refresh rebuilds of the brush presets must keep the user's scroll position
/// (only the very first build seeds the view to the top).
/// </summary>
public sealed class BrushPresetsScrollPreserveTests {

	[Test]
	public void RebuildGrid_RestoresPriorScrollAfterFirstBuild_Source() {
		string path = Path.Combine(Application.dataPath, "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_AlphaPicker.cs");
		string src = File.ReadAllText(path);
		int start = src.IndexOf("public void RebuildGrid()", System.StringComparison.Ordinal);
		Assert.That(start, Is.GreaterThanOrEqualTo(0), "RebuildGrid not found");
		int end = src.IndexOf("void EnsureVerticalLayoutOnGridRoot", start, System.StringComparison.Ordinal);
		string body = src.Substring(start, end - start);

		Assert.That(body, Does.Contain("keepScrollNorm"), "RebuildGrid must capture prior scroll");
		Assert.That(body, Does.Contain("scrollRect.verticalNormalizedPosition = keepScrollNorm"),
			"RebuildGrid must restore prior scroll, not force top on every rebuild");
		Assert.That(body, Does.Contain("_presetsScrollSeeded = true"));
		Assert.That(body, Does.Not.Contain("scrollRect.verticalNormalizedPosition = 1f;"),
			"Unconditional top-reset must be removed");
	}

	[Test]
	public void BrushOptionsScrollClamp_IsAttachedOnOpenAndDetachedOnClose_Source() {
		string path = Path.Combine(Application.dataPath, "_gm", "Features", "Paint", "PaintTab", "PaintTab_CollectPaintUI.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("static void AttachBrushOptionsScrollClamp"));
		Assert.That(src, Does.Contain("static void ClampBrushScrollToAnchor"));
		Assert.That(src, Does.Contain("if (open) AttachBrushOptionsScrollClamp(toolSectionParent);"),
			"Brush options header open must attach the clamp");
		int close = src.IndexOf("public static void CloseBrushOptionsPanel", System.StringComparison.Ordinal);
		Assert.That(close, Is.GreaterThanOrEqualTo(0));
		Assert.That(src.Substring(close, 400), Does.Contain("DetachBrushOptionsScrollClamp();"),
			"CloseBrushOptionsPanel must detach the clamp");
		Assert.That(src, Does.Contain("s_brushClampAnchor = panelRt"),
			"Clamp anchor must be BrushOptsPanel so the tool row above it stays hidden");
		Assert.That(src, Does.Contain("FindNamedUnderToolOptions(section, \"BrushOptsPanel\")"),
			"Modal block must find the panel under ScrollContent, not only as a direct section child");
		Assert.That(src, Does.Contain("RequestBrushScrollClampAfterLayout();"),
			"Paint/Erase/Smudge layout swap must re-clamp after the deferred rebuild");
		Assert.That(src, Does.Contain("DetachBrushOptionsScrollClamp();"));
		Assert.That(src, Does.Contain("ch.gameObject.SetActive(!blockRowTools)"),
			"Open Brush options must hide the tool-row siblings, not only disable them");
	}
}
