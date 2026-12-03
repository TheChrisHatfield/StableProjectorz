using NUnit.Framework;
using spz;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 3D mode must not keep the SD-height right-ribbon plate behind the Gen3D tool stack.
/// </summary>
public sealed class RightRibbonModeSlotChromeTests {

	[Test]
	public void TickSharedSlotBackground_HidesOnGen3d_ShowsOtherwise() {
		var bg = new GameObject("bg");
		try {
			RightRibbonModeSlotChrome.TickSharedSlotBackground(bg, showGen3dStrip: true);
			Assert.That(bg.activeSelf, Is.False);

			RightRibbonModeSlotChrome.TickSharedSlotBackground(bg, showGen3dStrip: false);
			Assert.That(bg.activeSelf, Is.True);
		}
		finally {
			Object.DestroyImmediate(bg);
		}
	}

	[Test]
	public void HugStripToTopContent_PinsTopAndUsesPreferredHeight() {
		var parent = new GameObject("RightRibbon", typeof(RectTransform));
		var stripGo = new GameObject("Gen3DStrip", typeof(RectTransform), typeof(CanvasGroup));
		var hoverGo = new GameObject("Hover", typeof(RectTransform), typeof(VerticalLayoutGroup));
		var childGo = new GameObject("Tool", typeof(RectTransform), typeof(LayoutElement));
		try {
			var parentRt = parent.GetComponent<RectTransform>();
			parentRt.sizeDelta = new Vector2(52f, 800f);

			var strip = stripGo.GetComponent<RectTransform>();
			strip.SetParent(parentRt, false);
			strip.anchorMin = Vector2.zero;
			strip.anchorMax = Vector2.one;
			strip.offsetMin = Vector2.zero;
			strip.offsetMax = Vector2.zero;

			var hover = hoverGo.GetComponent<RectTransform>();
			hover.SetParent(strip, false);
			hover.anchorMin = Vector2.zero;
			hover.anchorMax = Vector2.one;
			hover.offsetMin = Vector2.zero;
			hover.offsetMax = Vector2.zero;
			var vlg = hoverGo.GetComponent<VerticalLayoutGroup>();
			vlg.childForceExpandHeight = false;
			vlg.childControlHeight = true;
			vlg.childForceExpandWidth = true;
			vlg.childControlWidth = true;

			var child = childGo.GetComponent<RectTransform>();
			child.SetParent(hover, false);
			childGo.GetComponent<LayoutElement>().preferredHeight = 120f;
			childGo.GetComponent<LayoutElement>().minHeight = 120f;

			var authored = default(RightRibbonModeSlotChrome.AuthoredRect);
			bool captured = false;
			RightRibbonModeSlotChrome.HugStripToTopContent(strip, hug: true, ref authored, ref captured);

			Assert.That(captured, Is.True);
			Assert.That(strip.anchorMin.y, Is.EqualTo(1f));
			Assert.That(strip.anchorMax.y, Is.EqualTo(1f));
			Assert.That(strip.pivot.y, Is.EqualTo(1f));
			Assert.That(strip.sizeDelta.y, Is.GreaterThan(50f));
			Assert.That(strip.sizeDelta.y, Is.LessThan(400f));

			RightRibbonModeSlotChrome.HugStripToTopContent(strip, hug: false, ref authored, ref captured);
			Assert.That(strip.anchorMin, Is.EqualTo(Vector2.zero));
			Assert.That(strip.anchorMax, Is.EqualTo(Vector2.one));
		}
		finally {
			Object.DestroyImmediate(parent);
		}
	}

	[Test]
	public void CaptureAuthoredIfNeeded_SkipsAlreadyHuggedStrip() {
		var stripGo = new GameObject("Gen3DStrip", typeof(RectTransform));
		try {
			var strip = stripGo.GetComponent<RectTransform>();
			strip.anchorMin = new Vector2(0f, 1f);
			strip.anchorMax = new Vector2(1f, 1f);
			strip.pivot = new Vector2(0.5f, 1f);
			strip.sizeDelta = new Vector2(0f, 80f);
			var authored = default(RightRibbonModeSlotChrome.AuthoredRect);
			bool captured = false;
			RightRibbonModeSlotChrome.CaptureAuthoredIfNeeded(strip, ref authored, ref captured);
			Assert.That(captured, Is.False);
			Assert.That(RightRibbonModeSlotChrome.LooksLikeStretchSlot(strip), Is.False);
		}
		finally {
			Object.DestroyImmediate(stripGo);
		}
	}

	[Test]
	public void HugStripToTopContent_LeaveWithoutCapture_DoesNotZeroAnchors() {
		var stripGo = new GameObject("Gen3DStrip", typeof(RectTransform));
		try {
			var strip = stripGo.GetComponent<RectTransform>();
			strip.anchorMin = new Vector2(0f, 1f);
			strip.anchorMax = Vector2.one;
			strip.pivot = new Vector2(0.5f, 1f);
			var authored = default(RightRibbonModeSlotChrome.AuthoredRect);
			bool captured = false;
			RightRibbonModeSlotChrome.HugStripToTopContent(strip, hug: false, ref authored, ref captured);
			Assert.That(captured, Is.False);
			Assert.That(strip.anchorMin.y, Is.EqualTo(1f));
			Assert.That(strip.anchorMax, Is.EqualTo(Vector2.one));
		}
		finally {
			Object.DestroyImmediate(stripGo);
		}
	}

	[Test]
	public void CaptureAuthoredIfNeeded_DoesNotResnapAfterHug() {
		var stripGo = new GameObject("Gen3DStrip", typeof(RectTransform));
		try {
			var strip = stripGo.GetComponent<RectTransform>();
			strip.anchorMin = Vector2.zero;
			strip.anchorMax = Vector2.one;
			strip.sizeDelta = Vector2.zero;
			var authored = default(RightRibbonModeSlotChrome.AuthoredRect);
			bool captured = false;
			RightRibbonModeSlotChrome.CaptureAuthoredIfNeeded(strip, ref authored, ref captured);
			strip.anchorMin = new Vector2(0f, 1f);
			strip.anchorMax = new Vector2(1f, 1f);
			strip.sizeDelta = new Vector2(0f, 80f);
			RightRibbonModeSlotChrome.CaptureAuthoredIfNeeded(strip, ref authored, ref captured);
			Assert.That(authored.anchorMin, Is.EqualTo(Vector2.zero));
			Assert.That(authored.anchorMax, Is.EqualTo(Vector2.one));
			Assert.That(authored.sizeDelta, Is.EqualTo(Vector2.zero));
		}
		finally {
			Object.DestroyImmediate(stripGo);
		}
	}

	[Test]
	public void PreferredContentHeight_IgnoresStretchFillPlate() {
		var parent = new GameObject("RightRibbon", typeof(RectTransform));
		var stripGo = new GameObject("Gen3DStrip", typeof(RectTransform));
		var hoverGo = new GameObject("Hover", typeof(RectTransform), typeof(VerticalLayoutGroup));
		var childGo = new GameObject("Tool", typeof(RectTransform), typeof(LayoutElement));
		try {
			var parentRt = parent.GetComponent<RectTransform>();
			parentRt.sizeDelta = new Vector2(52f, 800f);

			var strip = stripGo.GetComponent<RectTransform>();
			strip.SetParent(parentRt, false);
			strip.anchorMin = Vector2.zero;
			strip.anchorMax = Vector2.one;
			strip.offsetMin = Vector2.zero;
			strip.offsetMax = Vector2.zero;

			var hover = hoverGo.GetComponent<RectTransform>();
			hover.SetParent(strip, false);
			hover.anchorMin = Vector2.zero;
			hover.anchorMax = Vector2.one;
			hover.offsetMin = Vector2.zero;
			hover.offsetMax = Vector2.zero;

			var child = childGo.GetComponent<RectTransform>();
			child.SetParent(hover, false);
			childGo.GetComponent<LayoutElement>().preferredHeight = 96f;
			childGo.GetComponent<LayoutElement>().minHeight = 96f;

			float h = RightRibbonModeSlotChrome.PreferredContentHeight(strip);
			Assert.That(h, Is.GreaterThan(50f));
			Assert.That(h, Is.LessThan(400f));
		}
		finally {
			Object.DestroyImmediate(parent);
		}
	}

	[Test]
	public void FindSharedSlotBackground_FindsSiblingNamedBg() {
		var root = new GameObject("RIGHT RIBBON");
		var bg = new GameObject("bg");
		bg.transform.SetParent(root.transform, false);
		var script = new GameObject("3D_Gen_WorkflowOptionsRibbon_UI (script)");
		script.transform.SetParent(root.transform, false);
		try {
			var found = RightRibbonModeSlotChrome.FindSharedSlotBackground(script.transform);
			Assert.That(found, Is.EqualTo(bg));
		}
		finally {
			Object.DestroyImmediate(root);
		}
	}

	[Test]
	public void Gen3DWorkflowRibbon_TicksSlotChromeAfterModeStrip() {
		string src = System.IO.File.ReadAllText(
			"Assets/_gm/Features/3D Generate/Gen3D_WorkflowOptionsRibbon_UI.cs");
		Assert.That(src, Does.Contain("RightRibbonModeSlotChrome.TickSharedSlotBackground"));
		Assert.That(src, Does.Contain("RightRibbonModeSlotChrome.HugStripToTopContent"));
		int capture = src.IndexOf("RightRibbonModeSlotChrome.CaptureAuthoredIfNeeded", System.StringComparison.Ordinal);
		int tick = src.IndexOf("UiCanvasGroupModeStrip.Tick(_wholePanel_canvGrp", System.StringComparison.Ordinal);
		int hug = src.IndexOf("RightRibbonModeSlotChrome.HugStripToTopContent", System.StringComparison.Ordinal);
		Assert.That(capture, Is.GreaterThanOrEqualTo(0));
		Assert.That(tick, Is.GreaterThan(capture));
		Assert.That(hug, Is.GreaterThan(tick));
		Assert.That(src, Does.Contain("OnDestroy"));
		Assert.That(src, Does.Contain("TickSharedSlotBackground(_sharedSlotBg, showGen3dStrip: false)"));
		Assert.That(src, Does.Contain("if (instance == this)"));
		Assert.That(src, Does.Contain("SetInnerFullBleedPlates"));
		Assert.That(src, Does.Contain("hug: false"));
		Assert.That(src, Does.Not.Contain("SyncStripForDimensionMode"));
		Assert.That(src, Does.Contain("PlayAttentionOnce"));
		Assert.That(src, Does.Contain("WrapMode.Once"));
		Assert.That(src, Does.Contain("wasLooping && anim.isPlaying"));
	}

	[Test]
	public void WorkflowRibbon_HolderFollowsSdPaintMode() {
		string src = System.IO.File.ReadAllText(
			"Assets/_gm/Features/StableDiffusion/WorkflowToolsRibbon SD/WorkflowRibbon_UI.cs");
		Assert.That(src, Does.Contain("TickHolderForDimensionMode"));
		Assert.That(src, Does.Contain("allows_sd_viewport_paint"));
		Assert.That(src, Does.Contain("_holderGO_turnMeOnOff.SetActive(show)"));
		Assert.That(src, Does.Contain("TryWireEarlyUpdate"));
		Assert.That(src, Does.Contain("void Update()"));
	}

	[Test]
	public void VisualContentHeight_SkipsStretchFillPlate() {
		var parent = new GameObject("RightRibbon", typeof(RectTransform));
		var stripGo = new GameObject("Gen3DStrip", typeof(RectTransform));
		var plateGo = new GameObject("bg", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
		var toolGo = new GameObject("Tool", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
		try {
			var parentRt = parent.GetComponent<RectTransform>();
			parentRt.sizeDelta = new Vector2(52f, 800f);
			var strip = stripGo.GetComponent<RectTransform>();
			strip.SetParent(parentRt, false);
			strip.anchorMin = Vector2.zero;
			strip.anchorMax = Vector2.one;
			strip.offsetMin = Vector2.zero;
			strip.offsetMax = Vector2.zero;

			var plate = plateGo.GetComponent<RectTransform>();
			plate.SetParent(strip, false);
			plate.anchorMin = Vector2.zero;
			plate.anchorMax = Vector2.one;
			plate.offsetMin = Vector2.zero;
			plate.offsetMax = Vector2.zero;

			var tool = toolGo.GetComponent<RectTransform>();
			tool.SetParent(strip, false);
			tool.anchorMin = new Vector2(0f, 1f);
			tool.anchorMax = new Vector2(1f, 1f);
			tool.pivot = new Vector2(0.5f, 1f);
			tool.sizeDelta = new Vector2(0f, 64f);

			float h = RightRibbonModeSlotChrome.VisualContentHeight(strip, 800f);
			Assert.That(h, Is.GreaterThan(20f));
			Assert.That(h, Is.LessThan(200f));
		}
		finally {
			Object.DestroyImmediate(parent);
		}
	}

	[Test]
	public void VisualContentHeight_CountsStretchFillToolCell_NotSlotPlate() {
		var parent = new GameObject("RightRibbon", typeof(RectTransform));
		var stripGo = new GameObject("Gen3DStrip", typeof(RectTransform));
		var cellGo = new GameObject("Cell", typeof(RectTransform));
		var faceGo = new GameObject("Face", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
		try {
			var parentRt = parent.GetComponent<RectTransform>();
			parentRt.sizeDelta = new Vector2(52f, 800f);
			var strip = stripGo.GetComponent<RectTransform>();
			strip.SetParent(parentRt, false);
			strip.anchorMin = Vector2.zero;
			strip.anchorMax = Vector2.one;
			strip.offsetMin = Vector2.zero;
			strip.offsetMax = Vector2.zero;

			var cell = cellGo.GetComponent<RectTransform>();
			cell.SetParent(strip, false);
			cell.anchorMin = new Vector2(0f, 1f);
			cell.anchorMax = new Vector2(1f, 1f);
			cell.pivot = new Vector2(0.5f, 1f);
			cell.sizeDelta = new Vector2(0f, 48f);

			var face = faceGo.GetComponent<RectTransform>();
			face.SetParent(cell, false);
			face.anchorMin = Vector2.zero;
			face.anchorMax = Vector2.one;
			face.offsetMin = Vector2.zero;
			face.offsetMax = Vector2.zero;

			Assert.That(
				RightRibbonModeSlotChrome.IsFullBleedPlate(face, strip, 800f),
				Is.False,
				"Nomad tool faces stretch inside the cell, not the SD slot");
			float h = RightRibbonModeSlotChrome.VisualContentHeight(strip, 800f);
			Assert.That(h, Is.GreaterThan(20f));
			Assert.That(h, Is.LessThan(200f));
		}
		finally {
			Object.DestroyImmediate(parent);
		}
	}

	[Test]
	public void HugStripToTopContent_HidesInnerPlateWhileHugged() {
		var parent = new GameObject("RightRibbon", typeof(RectTransform));
		var stripGo = new GameObject("Gen3DStrip", typeof(RectTransform), typeof(VerticalLayoutGroup));
		var bgGo = new GameObject("bg", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
		var childGo = new GameObject("Tool", typeof(RectTransform), typeof(LayoutElement), typeof(CanvasRenderer), typeof(Image));
		try {
			var parentRt = parent.GetComponent<RectTransform>();
			parentRt.sizeDelta = new Vector2(52f, 800f);
			var strip = stripGo.GetComponent<RectTransform>();
			strip.SetParent(parentRt, false);
			strip.anchorMin = Vector2.zero;
			strip.anchorMax = Vector2.one;
			strip.offsetMin = Vector2.zero;
			strip.offsetMax = Vector2.zero;
			var bg = bgGo.GetComponent<RectTransform>();
			bg.SetParent(strip, false);
			bg.anchorMin = Vector2.zero;
			bg.anchorMax = Vector2.one;
			bg.offsetMin = Vector2.zero;
			bg.offsetMax = Vector2.zero;
			bgGo.GetComponent<LayoutElement>().ignoreLayout = true;
			var child = childGo.GetComponent<RectTransform>();
			child.SetParent(strip, false);
			childGo.GetComponent<LayoutElement>().preferredHeight = 96f;
			childGo.GetComponent<LayoutElement>().minHeight = 96f;

			var authored = default(RightRibbonModeSlotChrome.AuthoredRect);
			bool captured = false;
			RightRibbonModeSlotChrome.HugStripToTopContent(strip, hug: true, ref authored, ref captured);
			Assert.That(bgGo.activeSelf, Is.False);
		}
		finally {
			Object.DestroyImmediate(parent);
		}
	}

	[Test]
	public void HugStripToTopContent_DoesNotResizeAfterFirstPin() {
		var parent = new GameObject("RightRibbon", typeof(RectTransform));
		var stripGo = new GameObject("Gen3DStrip", typeof(RectTransform), typeof(VerticalLayoutGroup));
		var childGo = new GameObject("Tool", typeof(RectTransform), typeof(LayoutElement));
		try {
			var parentRt = parent.GetComponent<RectTransform>();
			parentRt.sizeDelta = new Vector2(52f, 800f);
			var strip = stripGo.GetComponent<RectTransform>();
			strip.SetParent(parentRt, false);
			strip.anchorMin = Vector2.zero;
			strip.anchorMax = Vector2.one;
			strip.offsetMin = Vector2.zero;
			strip.offsetMax = Vector2.zero;
			var vlg = stripGo.GetComponent<VerticalLayoutGroup>();
			vlg.childForceExpandHeight = false;
			vlg.childControlHeight = true;
			var child = childGo.GetComponent<RectTransform>();
			child.SetParent(strip, false);
			childGo.GetComponent<LayoutElement>().preferredHeight = 96f;
			childGo.GetComponent<LayoutElement>().minHeight = 96f;

			var authored = default(RightRibbonModeSlotChrome.AuthoredRect);
			bool captured = false;
			RightRibbonModeSlotChrome.HugStripToTopContent(strip, hug: true, ref authored, ref captured);
			Assert.That(RightRibbonModeSlotChrome.LooksLikeStretchSlot(strip), Is.False);
			float first = strip.sizeDelta.y;
			childGo.GetComponent<LayoutElement>().preferredHeight = 400f;
			childGo.GetComponent<LayoutElement>().minHeight = 400f;
			RightRibbonModeSlotChrome.HugStripToTopContent(strip, hug: true, ref authored, ref captured);
			Assert.That(strip.sizeDelta.y, Is.EqualTo(first));
			Assert.That(RightRibbonModeSlotChrome.LooksLikeStretchSlot(strip), Is.False);
		}
		finally {
			Object.DestroyImmediate(parent);
		}
	}

	[Test]
	public void HugLeave_ReenablesNamedBgAfterHugFailHide() {
		var parent = new GameObject("RightRibbon", typeof(RectTransform));
		var stripGo = new GameObject("Gen3DStrip", typeof(RectTransform), typeof(VerticalLayoutGroup));
		var bgGo = new GameObject("bg", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
		try {
			var parentRt = parent.GetComponent<RectTransform>();
			parentRt.sizeDelta = new Vector2(52f, 800f);
			var strip = stripGo.GetComponent<RectTransform>();
			strip.SetParent(parentRt, false);
			strip.anchorMin = Vector2.zero;
			strip.anchorMax = Vector2.one;
			strip.offsetMin = Vector2.zero;
			strip.offsetMax = Vector2.zero;
			var bg = bgGo.GetComponent<RectTransform>();
			bg.SetParent(strip, false);
			bg.anchorMin = Vector2.zero;
			bg.anchorMax = Vector2.one;
			bg.offsetMin = Vector2.zero;
			bg.offsetMax = Vector2.zero;
			bgGo.GetComponent<LayoutElement>().ignoreLayout = true;

			var authored = default(RightRibbonModeSlotChrome.AuthoredRect);
			bool captured = false;
			RightRibbonModeSlotChrome.CaptureAuthoredIfNeeded(strip, ref authored, ref captured);
			RightRibbonModeSlotChrome.SetInnerFullBleedPlates(strip, visible: false);
			Assert.That(bgGo.activeSelf, Is.False);

			strip.anchorMin = new Vector2(0f, 1f);
			strip.anchorMax = new Vector2(1f, 1f);
			strip.pivot = new Vector2(0.5f, 1f);
			strip.sizeDelta = new Vector2(0f, 80f);

			RightRibbonModeSlotChrome.HugStripToTopContent(strip, hug: false, ref authored, ref captured);
			Assert.That(bgGo.activeSelf, Is.True, "leave must restore named bg even if it was hidden while hugged");
			Assert.That(strip.anchorMin, Is.EqualTo(Vector2.zero));
			Assert.That(strip.anchorMax, Is.EqualTo(Vector2.one));
		}
		finally {
			Object.DestroyImmediate(parent);
		}
	}

	[Test]
	public void SetInnerFullBleedPlates_HidesNamedStretchBg() {
		var parent = new GameObject("RightRibbon", typeof(RectTransform));
		var stripGo = new GameObject("Gen3DStrip", typeof(RectTransform), typeof(VerticalLayoutGroup));
		var bgGo = new GameObject("bg", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
		try {
			var parentRt = parent.GetComponent<RectTransform>();
			parentRt.sizeDelta = new Vector2(52f, 800f);
			var strip = stripGo.GetComponent<RectTransform>();
			strip.SetParent(parentRt, false);
			strip.anchorMin = Vector2.zero;
			strip.anchorMax = Vector2.one;
			strip.offsetMin = Vector2.zero;
			strip.offsetMax = Vector2.zero;

			var bg = bgGo.GetComponent<RectTransform>();
			bg.SetParent(strip, false);
			bg.anchorMin = Vector2.zero;
			bg.anchorMax = Vector2.one;
			bg.offsetMin = Vector2.zero;
			bg.offsetMax = Vector2.zero;
			bgGo.GetComponent<LayoutElement>().ignoreLayout = true;

			RightRibbonModeSlotChrome.SetInnerFullBleedPlates(strip, visible: false);
			Assert.That(bgGo.activeSelf, Is.False);
			RightRibbonModeSlotChrome.SetInnerFullBleedPlates(strip, visible: true);
			Assert.That(bgGo.activeSelf, Is.True);
		}
		finally {
			Object.DestroyImmediate(parent);
		}
	}
}
