using System.IO;
using NUnit.Framework;
using spz;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Paint tab Tool Options: on/off faces must stay visible through Unity Selectable state transitions,
/// and Brush options must route its sections to the active brush tool (smudge block vs stamp options).
/// </summary>
public sealed class PaintToolFaceRoutingContractTests {

	[SetUp]
	public void SetUp() {
		UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
	}

	[TearDown]
	public void TearDown() {
		UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
	}

	static GameObject MakeFaceToggle(out Image img, out Toggle toggle) {
		var go = new GameObject("FaceToggle", typeof(RectTransform), typeof(Image), typeof(Toggle));
		img = go.GetComponent<Image>();
		toggle = go.GetComponent<Toggle>();
		toggle.targetGraphic = img;
		toggle.graphic = null;
		return go;
	}

	[Test]
	public void ApplyPaintToolFace_WritesColorBlock_SoHoverAndPressCannotRevertTheFace() {
		var go = MakeFaceToggle(out var img, out var toggle);
		try {
			var on = new Color(0.22f, 0.45f, 0.55f, 1f);
			PaintTab_CollectPaintUI.ApplyPaintToolFace(toggle, img, on);

			Assert.That(img.color, Is.EqualTo(on), "Graphic shows the face.");
			Assert.That(toggle.colors.normalColor, Is.EqualTo(on),
				"Normal state must carry the face; default white would overwrite img.color on hover/exit.");
			Assert.That(toggle.colors.selectedColor, Is.EqualTo(on));
			Assert.That(toggle.colors.colorMultiplier, Is.EqualTo(1f).Within(0.001f));
		} finally {
			Object.DestroyImmediate(go);
		}
	}

	[Test]
	public void ApplyPaintToolFace_HighlightAndPressAreDistinctFromNormal_ButStillTheSameFamily() {
		var go = MakeFaceToggle(out var img, out var toggle);
		try {
			var off = new Color(0.34f, 0.36f, 0.4f, 1f);
			PaintTab_CollectPaintUI.ApplyPaintToolFace(toggle, img, off);

			var cb = toggle.colors;
			Assert.That(cb.highlightedColor, Is.Not.EqualTo(cb.normalColor), "Hover gives feedback.");
			Assert.That(cb.pressedColor, Is.Not.EqualTo(cb.normalColor), "Press gives feedback.");
			Assert.That(cb.highlightedColor.a, Is.EqualTo(1f).Within(0.001f));
		} finally {
			Object.DestroyImmediate(go);
		}
	}

	[Test]
	public void ApplyPaintToolStateFace_OnAndOff_ProduceDifferentFacesInTheColorBlock() {
		var go = MakeFaceToggle(out var img, out var toggle);
		try {
			// Authored radio colors (same palette as the Brush options radios).
			var off = new Color(0.34f, 0.36f, 0.4f, 1f);
			var on = new Color(0.22f, 0.45f, 0.55f, 1f);

			PaintTab_CollectPaintUI.ApplyPaintToolFace(toggle, img, off);
			Assert.That(toggle.colors.normalColor, Is.EqualTo(off));

			// Simulate the ToggleGroup turning this radio on, then hover-exit (normal state) re-reads the ColorBlock.
			toggle.SetIsOnWithoutNotify(true);
			PaintTab_CollectPaintUI.ApplyPaintToolFace(toggle, img, on);
			Assert.That(img.color, Is.EqualTo(on), "On state visible in the graphic.");
			Assert.That(toggle.colors.normalColor, Is.EqualTo(on), "On state survives the normal transition.");
			Assert.That(toggle.colors.normalColor, Is.Not.EqualTo(off));
		} finally {
			Object.DestroyImmediate(go);
		}
	}

	[Test]
	public void SmudgeRouting_NoWorkflowRibbon_HidesSmudgeBlock_AndShowsStampSections() {
		var panel = new GameObject("BrushOptsPanel", typeof(RectTransform), typeof(VerticalLayoutGroup));
		try {
			var smudgeRoot = new GameObject("SmudgeBrushOptsBlock", typeof(RectTransform));
			smudgeRoot.transform.SetParent(panel.transform, false);
			var scatterLbl = new GameObject("ScatterSectionLbl", typeof(RectTransform));
			scatterLbl.transform.SetParent(panel.transform, false);
			var scatterRow = new GameObject("ScatterRow", typeof(RectTransform));
			scatterRow.transform.SetParent(panel.transform, false);
			var tipLbl = new GameObject("TipSectionLbl", typeof(RectTransform));
			tipLbl.transform.SetParent(panel.transform, false);
			var tipRow = new GameObject("TipAngleRow", typeof(RectTransform));
			tipRow.transform.SetParent(panel.transform, false);

			// No WorkflowRibbon_UI in EditMode → smudge is not the active inpaint tool.
			PaintTab_CollectPaintUI.SyncSmudgeBrushOptsVisibilityForRoot(smudgeRoot);

			Assert.That(smudgeRoot.activeSelf, Is.False, "Smudge block hidden when smudge is not the active tool.");
			Assert.That(scatterRow.activeSelf, Is.True, "Paint/Erase keep Scatter.");
			Assert.That(scatterLbl.activeSelf, Is.True);
			Assert.That(tipRow.activeSelf, Is.True, "Paint/Erase keep Tip rotation.");
			Assert.That(tipLbl.activeSelf, Is.True);
		} finally {
			Object.DestroyImmediate(panel);
		}
	}

	[Test]
	public void Source_TogglesAndButtons_DoNotSetOnlyImgColorForOnOffFaces() {
		string path = Path.Combine(Application.dataPath, "_gm/Features/Paint/PaintTab/PaintTab_CollectPaintUI.cs");
		Assert.That(File.Exists(path), Is.True, "Missing source file: " + path);
		string body = File.ReadAllText(path);
		Assert.That(body, Does.Not.Contain("img.color = PaintToolFaceColor("),
			"On/off faces must go through ApplyPaintToolStateFace so the ColorBlock matches the face.");
		Assert.That(body, Does.Contain("SyncSmudgeBrushOptsVisibilityForRoot"),
			"Router entry point must remain the single smudge/stamp visibility path.");
	}
}
