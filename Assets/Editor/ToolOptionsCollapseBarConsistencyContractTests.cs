using System.IO;
using NUnit.Framework;
using spz;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tool Options expandos collapse the same way: Brush options and Value Assist both build the shared
/// "Collapse ▲" bar pinned to the bottom of the Tool Options viewport, instead of each rolling its own
/// affordance (Value Assist used to squeeze a 26px "▲" button into its Actions row).
/// </summary>
public sealed class ToolOptionsCollapseBarConsistencyContractTests {

	[SetUp]
	public void SetUp() {
		// Runtime TMP labels can complain about missing default font settings in EditMode.
		UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
	}

	[TearDown]
	public void TearDown() {
		UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
	}

	static string SourcePath(string relative) {
		string path = Path.Combine(Application.dataPath, relative);
		Assert.That(File.Exists(path), Is.True, "Missing source file: " + path);
		return path;
	}

	static GameObject BuildToolOptionsSection(out RectTransform section, out GameObject panel, out RectTransform viewport) {
		// Stays inactive on purpose: Paint tab chrome is built while the tab is hidden, and the bar must
		// still find the scroll view instead of dropping into an inline row.
		var root = new GameObject("ToolOptionsScrollRoot", typeof(RectTransform), typeof(ScrollRect));
		root.SetActive(false);
		var viewportGo = new GameObject("Viewport", typeof(RectTransform));
		viewportGo.transform.SetParent(root.transform, false);
		viewport = viewportGo.GetComponent<RectTransform>();
		root.GetComponent<ScrollRect>().viewport = viewport;

		var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
		content.transform.SetParent(viewportGo.transform, false);
		var sectionGo = new GameObject("ToolOptionsSection", typeof(RectTransform), typeof(VerticalLayoutGroup));
		sectionGo.transform.SetParent(content.transform, false);
		section = sectionGo.GetComponent<RectTransform>();

		panel = new GameObject("ExpandoPanel", typeof(RectTransform), typeof(VerticalLayoutGroup));
		panel.transform.SetParent(sectionGo.transform, false);
		return root;
	}

	[Test]
	public void CollapseBar_IsPinnedToViewportBottom_WithSharedLabelAndHeight() {
		var root = BuildToolOptionsSection(out var section, out var panel, out var viewport);
		try {
			var bar = PaintTab_CollectPaintUI.EnsureToolOptionsCollapseBar(
				section, panel, PaintTab_CollectPaintUI.BRUSH_OPTS_COLLAPSE_BAR, null);

			Assert.That(bar, Is.Not.Null, "Helper must build the collapse bar.");
			Assert.That(bar.transform.parent, Is.EqualTo((Transform)viewport),
				"Bar must be pinned in the Tool Options viewport, not inside the scrolling panel.");
			Assert.That(bar.activeSelf, Is.False, "A fresh bar stays hidden until the panel opens.");

			var rt = bar.GetComponent<RectTransform>();
			Assert.That(rt.anchorMin, Is.EqualTo(new Vector2(0f, 0f)));
			Assert.That(rt.anchorMax, Is.EqualTo(new Vector2(1f, 0f)));
			Assert.That(rt.offsetMax.y - rt.offsetMin.y,
				Is.EqualTo(PaintTab_CollectPaintUI.TOOL_OPTIONS_COLLAPSE_BAR_H).Within(0.01f),
				"Bar height comes from the shared constant.");

			var label = bar.GetComponentInChildren<TextMeshProUGUI>(true);
			Assert.That(label, Is.Not.Null);
			Assert.That(label.text, Is.EqualTo(PaintTab_CollectPaintUI.TOOL_OPTIONS_COLLAPSE_LABEL));

			var spacer = panel.transform.Find(PaintTab_CollectPaintUI.BRUSH_OPTS_COLLAPSE_BAR + "Spacer");
			Assert.That(spacer, Is.Not.Null, "Pinned bar floats over the panel, so it needs a bottom spacer.");
			Assert.That(spacer.GetSiblingIndex(), Is.EqualTo(panel.transform.childCount - 1),
				"Spacer belongs at the end of the panel.");
		} finally {
			Object.DestroyImmediate(root);
		}
	}

	[Test]
	public void BothExpandos_GetIdenticalBars_FromTheSameHelper() {
		var root = BuildToolOptionsSection(out var section, out var brushPanel, out var viewport);
		try {
			var vaPanel = new GameObject("ValueAssistPanel", typeof(RectTransform), typeof(VerticalLayoutGroup));
			vaPanel.transform.SetParent(section, false);

			var brushBar = PaintTab_CollectPaintUI.EnsureToolOptionsCollapseBar(
				section, brushPanel, PaintTab_CollectPaintUI.BRUSH_OPTS_COLLAPSE_BAR, null);
			var vaBar = PaintTab_CollectPaintUI.EnsureToolOptionsCollapseBar(
				section, vaPanel, "ValueAssistCollapseBtn", null);

			Assert.That(vaBar, Is.Not.Null);
			Assert.That(vaBar, Is.Not.EqualTo(brushBar), "Each panel owns its own bar instance.");
			Assert.That(vaBar.transform.parent, Is.EqualTo((Transform)viewport));

			var brushImg = brushBar.GetComponent<Image>();
			var vaImg = vaBar.GetComponent<Image>();
			Assert.That(vaImg.color, Is.EqualTo(brushImg.color), "Same face color on both bars.");
			Assert.That(vaBar.GetComponent<Button>().colors.highlightedColor,
				Is.EqualTo(brushBar.GetComponent<Button>().colors.highlightedColor), "Same hover tint.");

			var brushRt = brushBar.GetComponent<RectTransform>();
			var vaRt = vaBar.GetComponent<RectTransform>();
			Assert.That(vaRt.offsetMin, Is.EqualTo(brushRt.offsetMin));
			Assert.That(vaRt.offsetMax, Is.EqualTo(brushRt.offsetMax));

			var vaLabel = vaBar.GetComponentInChildren<TextMeshProUGUI>(true);
			Assert.That(vaLabel.text, Is.EqualTo(PaintTab_CollectPaintUI.TOOL_OPTIONS_COLLAPSE_LABEL));
		} finally {
			Object.DestroyImmediate(root);
		}
	}

	[Test]
	public void EnsureBar_ReusesTheSameBar_AndRewiresClickWithoutStackingListeners() {
		var root = BuildToolOptionsSection(out var section, out var panel, out var viewport);
		try {
			int firstClicks = 0;
			int secondClicks = 0;
			var bar = PaintTab_CollectPaintUI.EnsureToolOptionsCollapseBar(
				section, panel, "ValueAssistCollapseBtn", () => firstClicks++);
			var again = PaintTab_CollectPaintUI.EnsureToolOptionsCollapseBar(
				section, panel, "ValueAssistCollapseBtn", () => secondClicks++);

			Assert.That(again, Is.EqualTo(bar), "Rebuild must reuse the existing bar, not add a second one.");
			int bars = 0;
			for (int i = 0; i < viewport.childCount; i++)
				if (viewport.GetChild(i).name == "ValueAssistCollapseBtn") bars++;
			Assert.That(bars, Is.EqualTo(1));

			bar.GetComponent<Button>().onClick.Invoke();
			Assert.That(secondClicks, Is.EqualTo(1), "Latest panel owns the click.");
			Assert.That(firstClicks, Is.EqualTo(0), "Stale listener from the destroyed panel must be dropped.");
		} finally {
			Object.DestroyImmediate(root);
		}
	}

	[Test]
	public void WithoutScrollView_BarFallsBackToInlineRowInThePanel() {
		var sectionGo = new GameObject("ToolOptionsSection", typeof(RectTransform), typeof(VerticalLayoutGroup));
		sectionGo.SetActive(false);
		try {
			var panel = new GameObject("ExpandoPanel", typeof(RectTransform), typeof(VerticalLayoutGroup));
			panel.transform.SetParent(sectionGo.transform, false);

			var bar = PaintTab_CollectPaintUI.EnsureToolOptionsCollapseBar(
				sectionGo.GetComponent<RectTransform>(), panel, "ValueAssistCollapseBtn", null);

			Assert.That(bar.transform.parent, Is.EqualTo(panel.transform));
			Assert.That(bar.transform.GetSiblingIndex(), Is.EqualTo(panel.transform.childCount - 1));
			var le = bar.GetComponent<LayoutElement>();
			Assert.That(le, Is.Not.Null);
			Assert.That(le.preferredHeight,
				Is.EqualTo(PaintTab_CollectPaintUI.TOOL_OPTIONS_COLLAPSE_BAR_H).Within(0.01f));
			Assert.That(panel.transform.Find("ValueAssistCollapseBtnSpacer"), Is.Null,
				"Inline bar sits in the layout, so it needs no floating-bar spacer.");
		} finally {
			Object.DestroyImmediate(sectionGo);
		}
	}

	[Test]
	public void BrushOptions_Source_BuildsItsBarThroughTheSharedHelper() {
		string body = File.ReadAllText(SourcePath("_gm/Features/Paint/PaintTab/PaintTab_CollectPaintUI.cs"));
		Assert.That(body, Does.Contain("EnsureToolOptionsCollapseBar(toolSectionParent, panelGo, BRUSH_OPTS_COLLAPSE_BAR"),
			"Brush options must build its collapse bar via the shared helper.");
		Assert.That(body, Does.Not.Contain("new GameObject(\"BrushOptsCollapseBtn\")"),
			"No inline copy of the bar — that is how the two panels drifted apart.");
	}

	[Test]
	public void ValueAssist_Source_UsesSharedBar_AndDropsTheCompactArrowButton() {
		string body = File.ReadAllText(SourcePath("_gm/Features/Paint/PaintTab/PaintTab_ValueAssistPanel_UI.cs"));
		Assert.That(body, Does.Contain("PaintTab_CollectPaintUI.EnsureToolOptionsCollapseBar"),
			"Value Assist must collapse through the shared Tool Options bar.");
		Assert.That(body, Does.Not.Contain("MakeBtn(row.transform, \"▲\""),
			"The 26px arrow button in the Actions row is replaced by the shared bar.");
		Assert.That(body, Does.Contain("collapseBar.SetActive(open)"),
			"Bar visibility must follow the panel's open state.");
	}
}
