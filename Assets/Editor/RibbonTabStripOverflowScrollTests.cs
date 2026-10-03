using System.Reflection;
using NUnit.Framework;
using spz;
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
			Assert.That(barRt.sizeDelta.y, Is.GreaterThanOrEqualTo(12f),
				"overflow thumb must be thick enough to grab");
			Assert.That(barRt.pivot.y, Is.EqualTo(0f).Within(0.001f),
				"track must sit on the ribbon bottom chrome so tab bodies cannot cover it");
			var trackImg = bar.GetComponent<Image>();
			Assert.That(trackImg.maskable, Is.False, "RectMask2D must not clip the seam track");
			Assert.That(trackImg.raycastTarget, Is.True, "the seam track is the drag target");
			Assert.That(bar.GetComponent<RibbonTabStripOverflowGrip>(), Is.Not.Null);
			var sliding = bar.Find("Sliding Area") as RectTransform;
			Assert.That(sliding, Is.Not.Null);
			Assert.That(sliding.offsetMin.y, Is.GreaterThan(0.5f),
				"handle pad is the thicker border around the thumb");
			var handleImg = sliding.Find("Handle")?.GetComponent<Image>();
			Assert.That(handleImg, Is.Not.Null);
			Assert.That(handleImg.raycastPadding.x, Is.GreaterThanOrEqualTo(16f),
				"crowded strips keep a wide handle hit without changing Scrollbar.size");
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
		}
		finally {
			if (board != null)
				Object.DestroyImmediate(board.transform.root.gameObject);
		}
	}

	[Test]
	public void CrowdedStrip_ExpandsHandleHitWithoutChangingSizeMath() {
		var pad = CommandRibbon_UI.RibbonTabStripScrollbarHandleRaycastPadding();
		Assert.That(pad.x, Is.EqualTo(CommandRibbon_UI.kRibbonTabStripScrollbarHandleRaycastPadX));
		Assert.That(pad.y, Is.EqualTo(CommandRibbon_UI.kRibbonTabStripScrollbarHandleRaycastPadY));
	}
}
