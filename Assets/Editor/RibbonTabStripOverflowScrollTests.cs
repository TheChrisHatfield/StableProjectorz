using System.Reflection;
using NUnit.Framework;
using spz;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Extra command-ribbon tabs (add-ons) must stay inside the right-panel bar and scroll,
/// instead of drawing past the panel edge.
/// </summary>
public sealed class RibbonTabStripOverflowScrollTests {

	static void InvokeScroll(RectTransform strip) {
		var method = typeof(CommandRibbon_UI).GetMethod(
			"ApplyRibbonTabStripScroll", BindingFlags.NonPublic | BindingFlags.Static);
		Assert.That(method, Is.Not.Null);
		method.Invoke(null, new object[] { strip });
	}

	static RectTransform BuildBoard(float width, out RectTransform strip) {
		var canvasGo = new GameObject("RibbonScrollCanvas", typeof(RectTransform), typeof(Canvas));
		canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
		var board = new GameObject("Board", typeof(RectTransform));
		board.transform.SetParent(canvasGo.transform, false);
		var boardRt = board.GetComponent<RectTransform>();
		boardRt.anchorMin = new Vector2(0f, 1f);
		boardRt.anchorMax = new Vector2(0f, 1f);
		boardRt.pivot = new Vector2(0f, 1f);
		boardRt.sizeDelta = new Vector2(width, 35f);

		var stripGo = new GameObject("Strip", typeof(RectTransform), typeof(HorizontalLayoutGroup));
		stripGo.transform.SetParent(board.transform, false);
		strip = stripGo.GetComponent<RectTransform>();
		strip.anchorMin = new Vector2(0f, 1f);
		strip.anchorMax = new Vector2(1f, 1f);
		strip.pivot = new Vector2(0.5f, 1f);
		strip.sizeDelta = new Vector2(0f, 35f);
		var hlg = stripGo.GetComponent<HorizontalLayoutGroup>();
		hlg.childControlWidth = true;
		hlg.childControlHeight = true;
		hlg.childForceExpandWidth = false;
		hlg.childForceExpandHeight = true;
		hlg.spacing = 0f;
		return boardRt;
	}

	static void AddCell(Transform strip, string name, float width) {
		var cell = new GameObject(name, typeof(RectTransform), typeof(LayoutElement));
		cell.transform.SetParent(strip, false);
		var le = cell.GetComponent<LayoutElement>();
		le.minWidth = width;
		le.preferredWidth = width;
		le.flexibleWidth = 0f;
	}

	[Test]
	public void OverflowingTabs_ScrollInsideTheBoard() {
		RectTransform strip = null;
		var board = BuildBoard(200f, out strip);
		try {
			for (int i = 0; i < 4; i++)
				AddCell(strip, "Tab" + i, 80f);
			AddCell(strip, "StripDivider_Extra", 6f);
			Canvas.ForceUpdateCanvases();
			InvokeScroll(strip);
			Canvas.ForceUpdateCanvases();

			var scroll = strip.GetComponentInParent<ScrollRect>();
			Assert.That(scroll, Is.Not.Null);
			Assert.That(scroll.viewport.GetComponent<RectMask2D>(), Is.Not.Null,
				"tabs past the bar must be clipped to the panel");
			Assert.That(scroll.viewport.rect.width, Is.InRange(199f, 201f));
			Assert.That(scroll.horizontal, Is.True, "row wider than the bar must scroll");
			Assert.That(LayoutUtility.GetPreferredWidth(strip), Is.GreaterThan(scroll.viewport.rect.width));
			var catcher = scroll.viewport.GetComponent<Image>();
			Assert.That(catcher, Is.Not.Null, "empty gaps between tabs need a Graphic for mouse-wheel raycasts");
			Assert.That(catcher.raycastTarget, Is.True);
			var bar = scroll.viewport.Find("RibbonTabStripScrollbar");
			Assert.That(bar, Is.Not.Null);
			Assert.That(bar.gameObject.activeSelf, Is.True);
			var barRt = bar.GetComponent<RectTransform>();
			Assert.That(barRt.sizeDelta.y, Is.GreaterThanOrEqualTo(10f),
				"overflow track must be wide enough to see and grab");
			Assert.That(barRt.sizeDelta.y, Is.LessThanOrEqualTo(16f),
				"overflow track must not cover the whole tab row");
			Assert.That(barRt.pivot.y, Is.EqualTo(0f).Within(0.001f),
				"track grows up from the ribbon bottom, inside the bar");
			Assert.That(barRt.anchoredPosition.y, Is.EqualTo(0f).Within(0.001f));
			Vector3[] barCorners = new Vector3[4];
			Vector3[] viewCorners = new Vector3[4];
			barRt.GetWorldCorners(barCorners);
			scroll.viewport.GetWorldCorners(viewCorners);
			Assert.That(barCorners[0].y, Is.GreaterThanOrEqualTo(viewCorners[0].y - 0.51f),
				"the slider must stay inside the ribbon so every tab can drag it");
			Assert.That(barCorners[1].y, Is.LessThanOrEqualTo(viewCorners[1].y + 0.51f));
			Assert.That(strip.offsetMin.y, Is.EqualTo(CommandRibbon_UI.kRibbonTabStripScrollbarHitH).Within(0.51f),
				"tabs sit above the slider so the track is not painted across the labels");
			Assert.That(board.sizeDelta.y, Is.EqualTo(35f).Within(0.51f),
				"overflow must not resize the right-panel column, only the tab bar");
			float grown = 35f + CommandRibbon_UI.kRibbonTabStripScrollbarHitH;
			Assert.That(scroll.viewport.sizeDelta.y, Is.EqualTo(grown).Within(0.51f),
				"the track hangs below the authored tab height instead of squeezing the labels up");
			Assert.That(strip.rect.height, Is.EqualTo(35f).Within(1f),
				"tab labels keep the authored bar height when the track is added underneath");
			Assert.That(bar.GetComponent<LayoutElement>().ignoreLayout, Is.True);
			var trackImg = bar.GetComponent<Image>();
			Assert.That(trackImg.maskable, Is.False, "RectMask2D must not clip the seam track");
			Assert.That(trackImg.raycastTarget, Is.True, "the seam track is the drag target");
			Assert.That(trackImg.color.a, Is.InRange(0.4f, 0.7f),
				"track stays slightly transparent, still visible in its own band");
			Assert.That(trackImg.color.r, Is.LessThan(0.35f),
				"the track is a dark groove so the bar reads as a slider");
			Assert.That(trackImg.raycastPadding.w, Is.EqualTo(0f),
				"track hit must not climb into the tab captions");
			Assert.That(trackImg.raycastPadding.y, Is.EqualTo(0f),
				"track hit must stay in the ribbon, not the panel under the active tab");
			Assert.That(bar.GetComponent<Scrollbar>().navigation.mode, Is.EqualTo(Navigation.Mode.None));
			Assert.That(bar.GetComponent<Scrollbar>().colors.highlightedColor, Is.EqualTo(Color.white));
			Assert.That(bar.GetComponent<RibbonTabStripOverflowGrip>(), Is.Not.Null);
			var sliding = bar.Find("Sliding Area") as RectTransform;
			Assert.That(sliding, Is.Not.Null);
			Assert.That(sliding.offsetMin.y, Is.EqualTo(CommandRibbon_UI.kRibbonTabStripScrollbarHandlePad).Within(0.01f),
				"a rim of the dark track stays visible around the thumb");
			var handleImg = sliding.Find("Handle")?.GetComponent<Image>();
			Assert.That(handleImg, Is.Not.Null);
			Assert.That(handleImg.color.a, Is.InRange(0.75f, 0.95f),
				"thumb stays slightly transparent and still easy to see");
			Assert.That(handleImg.color.r, Is.GreaterThan(trackImg.color.r + 0.4f),
				"the thumb must be lighter than the track or the bar does not look like a slider");
			Assert.That(handleImg.raycastPadding.x, Is.GreaterThanOrEqualTo(24f),
				"crowded strips keep a wide handle hit without changing Scrollbar.size");
			Assert.That(handleImg.raycastPadding.w, Is.EqualTo(0f),
				"handle hit must not cover the tab captions");
			Assert.That(handleImg.raycastPadding.y, Is.EqualTo(0f),
				"handle hit must not drop into the open panel");
			Assert.That(strip.parent, Is.SameAs(scroll.viewport.transform));
			Assert.That(scroll.viewport.parent, Is.SameAs(board.transform),
				"addon shells must stay on the panel, not inside the tab scroller");
		}
		finally {
			if (board != null)
				Object.DestroyImmediate(board.transform.root.gameObject);
		}
	}

	[Test]
	public void OverflowTrack_MovesThePanelBodyDownSoTheSliderIsNotCovered() {
		RectTransform strip = null;
		var board = BuildBoard(200f, out strip);
		try {
			var bodyGo = new GameObject("ArtBody", typeof(RectTransform));
			bodyGo.transform.SetParent(board, false);
			var body = bodyGo.GetComponent<RectTransform>();
			body.anchorMin = Vector2.zero;
			body.anchorMax = Vector2.one;
			body.pivot = new Vector2(0.5f, 0.5f);
			body.offsetMin = Vector2.zero;
			body.offsetMax = new Vector2(0f, -35f);

			for (int i = 0; i < 4; i++)
				AddCell(strip, "Tab" + i, 80f);
			Canvas.ForceUpdateCanvases();
			InvokeScroll(strip);

			float dropped = -35f - CommandRibbon_UI.kRibbonTabStripScrollbarHitH;
			Assert.That(body.offsetMax.y, Is.EqualTo(dropped).Within(0.51f),
				"the body under the bar must drop so it does not paint over the overflow track");
			Assert.That(body.offsetMin.y, Is.EqualTo(0f).Within(0.51f),
				"only the top moves; the bottom of the panel stays put");
			Assert.That(body.GetComponent<RibbonBodyOverflowInsetPin>(), Is.Not.Null);
			var scroll = strip.GetComponentInParent<ScrollRect>();
			Assert.That(scroll.horizontal, Is.True);
			Assert.That(scroll.viewport.GetSiblingIndex(), Is.EqualTo(board.childCount - 1),
				"the bar draws after the bodies so the track stays on top");

			for (int i = strip.childCount - 1; i >= 0; i--)
				Object.DestroyImmediate(strip.GetChild(i).gameObject);
			AddCell(strip, "TabA", 40f);
			Canvas.ForceUpdateCanvases();
			InvokeScroll(strip);
			Assert.That(strip.GetComponentInParent<ScrollRect>().horizontal, Is.False);
			Assert.That(body.offsetMax.y, Is.EqualTo(-35f).Within(0.51f),
				"a row that fits again restores the authored body top");
		}
		finally {
			if (board != null)
				Object.DestroyImmediate(board.transform.root.gameObject);
		}
	}

	[Test]
	public void ReflowWidth_UsesTheVisibleBarNotTheSlidingRow() {
		RectTransform strip = null;
		var board = BuildBoard(200f, out strip);
		try {
			for (int i = 0; i < 4; i++)
				AddCell(strip, "Tab" + i, 80f);
			Canvas.ForceUpdateCanvases();
			InvokeScroll(strip);
			Canvas.ForceUpdateCanvases();
			strip.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 480f);
			Assert.That(CommandRibbon_UI.RibbonStripWidthForReflow(strip), Is.InRange(199f, 201f),
				"a wider content row must not look like the panel resized");
		}
		finally {
			if (board != null)
				Object.DestroyImmediate(board.transform.root.gameObject);
		}
	}

	[Test]
	public void FittingTabs_StayStretchedWithoutScroll() {
		RectTransform strip = null;
		var board = BuildBoard(200f, out strip);
		try {
			AddCell(strip, "TabA", 40f);
			AddCell(strip, "TabB", 40f);
			Canvas.ForceUpdateCanvases();
			InvokeScroll(strip);

			var scroll = strip.GetComponentInParent<ScrollRect>();
			Assert.That(scroll, Is.Not.Null);
			Assert.That(scroll.horizontal, Is.False, "a short row must keep filling the bar");
			Assert.That(strip.anchorMax.x, Is.EqualTo(1f).Within(0.001f));
			var bar = scroll.viewport.Find("RibbonTabStripScrollbar");
			Assert.That(bar, Is.Not.Null);
			Assert.That(bar.gameObject.activeSelf, Is.False);
			Assert.That(strip.offsetMin.y, Is.EqualTo(0f).Within(0.51f),
				"a row that fits must not keep a blank slider band");
		}
		finally {
			if (board != null)
				Object.DestroyImmediate(board.transform.root.gameObject);
		}
	}

	[Test]
	public void AddingTabsWithoutResizingTheBar_StillShowsTheSlider() {
		RectTransform strip = null;
		var board = BuildBoard(200f, out strip);
		try {
			AddCell(strip, "TabA", 40f);
			AddCell(strip, "TabB", 40f);
			Canvas.ForceUpdateCanvases();
			InvokeScroll(strip);
			Assert.That(strip.GetComponentInParent<ScrollRect>().horizontal, Is.False);

			AddCell(strip, "TabC", 80f);
			AddCell(strip, "TabD", 80f);
			AddCell(strip, "TabE", 80f);
			Canvas.ForceUpdateCanvases();
			InvokeScroll(strip);
			Canvas.ForceUpdateCanvases();

			var scroll = strip.GetComponentInParent<ScrollRect>();
			Assert.That(scroll.horizontal, Is.True, "new tabs must overflow even if the panel width did not change");
			var bar = scroll.viewport.Find("RibbonTabStripScrollbar");
			Assert.That(bar, Is.Not.Null);
			Assert.That(bar.gameObject.activeSelf, Is.True);
			// The frame after create rebuilds layout and applies scroll again. That pass must not hide the bar.
			Canvas.ForceUpdateCanvases();
			InvokeScroll(strip);
			Assert.That(scroll.horizontal, Is.True, "the follow-up layout pass must keep the slider");
			Assert.That(bar.gameObject.activeSelf, Is.True);
		}
		finally {
			if (board != null)
				Object.DestroyImmediate(board.transform.root.gameObject);
		}
	}

	static void ApplyLabelWidth(LayoutElement le, TextMeshProUGUI tmp) {
		var method = typeof(CommandRibbon_UI).GetMethod(
			"ApplyStripTabMinWidthForLabel", BindingFlags.NonPublic | BindingFlags.Static);
		Assert.That(method, Is.Not.Null);
		method.Invoke(null, new object[] { le, tmp, 28f });
	}

	static TextMeshProUGUI AddAutoSizedLabel(Transform parent, string text, float rectWidth) {
		var cell = new GameObject("Tab:" + text, typeof(RectTransform), typeof(LayoutElement));
		cell.transform.SetParent(parent, false);
		var rt = cell.GetComponent<RectTransform>();
		rt.sizeDelta = new Vector2(rectWidth, 28f);
		var textGo = new GameObject("Label", typeof(RectTransform));
		textGo.transform.SetParent(cell.transform, false);
		var textRt = textGo.GetComponent<RectTransform>();
		textRt.anchorMin = Vector2.zero;
		textRt.anchorMax = Vector2.one;
		textRt.offsetMin = Vector2.zero;
		textRt.offsetMax = Vector2.zero;
		var tmp = textGo.AddComponent<TextMeshProUGUI>();
		tmp.font = TMP_Settings.defaultFontAsset;
		tmp.text = text;
		tmp.enableAutoSizing = true;
		tmp.fontSizeMin = 7f;
		tmp.fontSizeMax = 18f;
		tmp.fontSize = 8f;
		tmp.textWrappingMode = TextWrappingModes.NoWrap;
		tmp.overflowMode = TextOverflowModes.Ellipsis;
		tmp.ForceMeshUpdate(true);
		return tmp;
	}

	[Test]
	public void CrowdedLabels_MeasureAtFullSizeInsteadOfTheSqueezedFont() {
		var canvasGo = new GameObject("MeasureCanvas", typeof(RectTransform), typeof(Canvas));
		canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
		try {
			Assert.That(TMP_Settings.defaultFontAsset, Is.Not.Null);
			var longLabel = AddAutoSizedLabel(canvasGo.transform, "SPZ MCP", 36f);
			var shortLabel = AddAutoSizedLabel(canvasGo.transform, "ART", 36f);
			var longLe = longLabel.transform.parent.GetComponent<LayoutElement>();
			var shortLe = shortLabel.transform.parent.GetComponent<LayoutElement>();
			ApplyLabelWidth(longLe, longLabel);
			ApplyLabelWidth(shortLe, shortLabel);

			Assert.That(longLabel.enableAutoSizing, Is.True, "measure must restore auto-size");
			Assert.That(longLe.preferredWidth, Is.EqualTo(longLe.minWidth).Within(0.01f));
			Assert.That(longLe.preferredWidth, Is.GreaterThan(80f),
				"a long add-on title must keep its full-size width, not the 36px squeezed cell");
			Assert.That(longLe.preferredWidth, Is.GreaterThan(shortLe.preferredWidth),
				"longer titles need a wider cell than short built-in tabs");

			longLe.preferredWidth = 44f;
			longLe.minWidth = 40f;
			longLabel.maxVisibleCharacters = 0;
			ApplyLabelWidth(longLe, longLabel);
			Assert.That(longLe.preferredWidth, Is.EqualTo(44f).Within(0.01f),
				"a hidden icon label must not overwrite the icon cell width");
			Assert.That(longLe.minWidth, Is.EqualTo(40f).Within(0.01f));

			var unready = AddAutoSizedLabel(canvasGo.transform, "SPZ MCP", 36f);
			var unreadyLe = unready.transform.parent.GetComponent<LayoutElement>();
			unready.font = null;
			unreadyLe.preferredWidth = -1f;
			unreadyLe.minWidth = -1f;
			ApplyLabelWidth(unreadyLe, unready);
			Assert.That(unreadyLe.preferredWidth, Is.EqualTo(-1f).Within(0.01f),
				"an unready font must not lock the 48px floor; that fit hides the overflow slider");
		}
		finally {
			Object.DestroyImmediate(canvasGo);
		}
	}

	[Test]
	public void CrowdedLabels_DoNotShrinkBelowFullWidthWhenTheBarIsNarrow() {
		RectTransform strip = null;
		var board = BuildBoard(160f, out strip);
		try {
			Assert.That(TMP_Settings.defaultFontAsset, Is.Not.Null);
			var titles = new[] { "SPZ MCP", "ART (BG)", "Paint", "mesh" };
			var widths = new float[titles.Length];
			for (int i = 0; i < titles.Length; i++) {
				var tmp = AddAutoSizedLabel(strip, titles[i], 36f);
				var le = tmp.transform.parent.GetComponent<LayoutElement>();
				le.flexibleWidth = 1f;
				ApplyLabelWidth(le, tmp);
				widths[i] = le.preferredWidth;
			}
			Canvas.ForceUpdateCanvases();
			InvokeScroll(strip);
			Canvas.ForceUpdateCanvases();

			var scroll = strip.GetComponentInParent<ScrollRect>();
			Assert.That(scroll.horizontal, Is.True, "full-size tabs wider than the bar must scroll");
			for (int i = 0; i < strip.childCount; i++) {
				var child = strip.GetChild(i) as RectTransform;
				Assert.That(child.rect.width, Is.GreaterThanOrEqualTo(widths[i] - 1f),
					titles[i] + " must not be compressed to share the bar");
			}
		}
		finally {
			if (board != null)
				Object.DestroyImmediate(board.transform.root.gameObject);
		}
	}

	[Test]
	public void SelectionChrome_RemeasuresLabelsAfterClearingIconLocks() {
		string path = System.IO.Path.Combine(Application.dataPath, "_gm", "Layouts", "RightPanel", "CommandRibbon_UI.cs");
		string src = System.IO.File.ReadAllText(path);
		int sync = src.IndexOf("void SyncStripTabSelectionChromeIfChanged", System.StringComparison.Ordinal);
		int next = src.IndexOf("static Image FindActivePillImage", sync, System.StringComparison.Ordinal);
		Assert.That(sync, Is.GreaterThanOrEqualTo(0));
		Assert.That(next, Is.GreaterThan(sync));
		string body = src.Substring(sync, next - sync);
		Assert.That(body, Does.Contain("HarmonizeStripTabTypography"),
			"clearing icon locks on a tab click must remeasure label widths or the row squeezes");
		Assert.That(body, Does.Contain("ApplyRibbonTabStripScroll"));
	}

	[Test]
	public void ArrowOverTheTrack_StepsTheSameDirectionAsDraggingTheThumb() {
		float content = 400f;
		float view = 200f;
		float right = CommandRibbon_UI.NextRibbonTabStripArrowNormalized(0f, content, view, 1);
		float step = CommandRibbon_UI.kRibbonTabStripArrowKeyStepPx / (content - view);
		Assert.That(right, Is.EqualTo(step).Within(0.0001f),
			"right arrow moves toward the tabs past the right edge");
		Assert.That(CommandRibbon_UI.NextRibbonTabStripArrowNormalized(right, content, view, -1),
			Is.EqualTo(0f).Within(0.0001f),
			"left arrow moves back");
		Assert.That(CommandRibbon_UI.NextRibbonTabStripArrowNormalized(0f, content, view, -1), Is.EqualTo(0f));
		Assert.That(CommandRibbon_UI.NextRibbonTabStripArrowNormalized(1f, content, view, 1), Is.EqualTo(1f));
		Assert.That(CommandRibbon_UI.NextRibbonTabStripArrowNormalized(0.4f, 100f, 100f, 1), Is.EqualTo(0.4f),
			"a row that fits does not move");

		string path = System.IO.Path.Combine(Application.dataPath, "_gm", "Layouts", "RightPanel", "CommandRibbon_UI.cs");
		string src = System.IO.File.ReadAllText(path);
		int grip = src.IndexOf("class RibbonTabStripOverflowGrip", System.StringComparison.Ordinal);
		Assert.That(grip, Is.GreaterThan(0));
		string body = src.Substring(grip);
		Assert.That(body, Does.Contain("PointerIsOverRibbonTabStripScrollbar"),
			"arrows run only after the pointer is on the overflow track");
		Assert.That(body, Does.Contain("KeyCode.LeftArrow"));
		Assert.That(body, Does.Contain("KeyCode.RightArrow"));
		Assert.That(body, Does.Contain("isSomeInputFieldActive"),
			"typing in a field must keep the arrows");
		Assert.That(body, Does.Contain("StepRibbonTabStripByArrow"));
	}

	[Test]
	public void CrowdedStrip_ExpandsHandleHitWithoutChangingSizeMath() {
		var pad = CommandRibbon_UI.RibbonTabStripScrollbarHandleRaycastPadding();
		Assert.That(pad.x, Is.EqualTo(CommandRibbon_UI.kRibbonTabStripScrollbarHandleRaycastPadX));
		Assert.That(pad.y, Is.EqualTo(CommandRibbon_UI.kRibbonTabStripScrollbarHandleRaycastPadBottom));
		Assert.That(pad.w, Is.EqualTo(CommandRibbon_UI.kRibbonTabStripScrollbarHandleRaycastPadTop));
		Assert.That(pad.y, Is.EqualTo(0f), "hit must stay inside the ribbon on every tab");
		Assert.That(pad.w, Is.EqualTo(0f), "hit must stay under the tab captions");
		var trackPad = CommandRibbon_UI.RibbonTabStripScrollbarTrackRaycastPadding();
		Assert.That(trackPad.w, Is.EqualTo(CommandRibbon_UI.kRibbonTabStripScrollbarHandleRaycastPadTop));
		Assert.That(trackPad.y, Is.EqualTo(CommandRibbon_UI.kRibbonTabStripScrollbarHandleRaycastPadBottom));
	}
}
