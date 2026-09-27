using NUnit.Framework;
using spz;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Left-panel scroll and ribbon sliders must clip to their board.
/// Dragged art icons are reparented off the list mask, so the pivot is clamped too.
/// </summary>
public sealed class LeftPanelBoardClipContractTests {

	[Test]
	public void Ensure_AddsRectMaskOnce() {
		var board = new GameObject("Board", typeof(RectTransform));
		try {
			var rt = board.GetComponent<RectTransform>();
			UiRectBoardClip.Ensure(rt);
			UiRectBoardClip.Ensure(rt);
			Assert.That(board.GetComponents<RectMask2D>().Length, Is.EqualTo(1));
		}
		finally {
			Object.DestroyImmediate(board);
		}
	}

	[Test]
	public void Ensure_LeavesAnExistingMask() {
		var board = new GameObject("Board", typeof(RectTransform), typeof(Image), typeof(Mask));
		try {
			UiRectBoardClip.Ensure(board.GetComponent<RectTransform>());
			Assert.That(board.GetComponent<RectMask2D>(), Is.Null);
			Assert.That(board.GetComponent<Mask>(), Is.Not.Null);
		}
		finally {
			Object.DestroyImmediate(board);
		}
	}

	[Test]
	public void EnsureSliders_SkipsRotatedTracks() {
		var ribbon = new GameObject("Ribbon", typeof(RectTransform));
		var sliderGo = new GameObject("slider", typeof(RectTransform), typeof(Slider));
		sliderGo.transform.SetParent(ribbon.transform, false);
		sliderGo.GetComponent<RectTransform>().localEulerAngles = new Vector3(0f, 0f, 90f);
		try {
			sliderGo.AddComponent<RectMask2D>();
			UiRectBoardClip.EnsureSliders(ribbon.transform);
			Assert.That(sliderGo.GetComponent<RectMask2D>(), Is.Null,
				"a 90-degree FOV / camera-count slider must stay visible; RectMask2D hides the knob and track");
		}
		finally {
			Object.DestroyImmediate(ribbon);
		}
	}

	[Test]
	public void EnsureSliders_ClipsEachSliderNotTheRibbonRoot() {
		var ribbon = new GameObject("Ribbon", typeof(RectTransform));
		var sliderGo = new GameObject("slider", typeof(RectTransform), typeof(Slider));
		sliderGo.transform.SetParent(ribbon.transform, false);
		try {
			UiRectBoardClip.EnsureSliders(ribbon.transform);
			Assert.That(sliderGo.GetComponent<RectMask2D>(), Is.Not.Null,
				"slider handle and icon must clip to the slider");
			Assert.That(ribbon.GetComponent<RectMask2D>(), Is.Null,
				"the ribbon root also hosts the SD badge, which is allowed to meet the viewport edge");
		}
		finally {
			Object.DestroyImmediate(ribbon);
		}
	}

	[Test]
	public void InputColumn_ClipUsesTheScrollViewport() {
		var host = new GameObject("SdInput", typeof(RectTransform));
		var scrollGo = new GameObject("Scroll Rect", typeof(RectTransform), typeof(ScrollRect));
		scrollGo.transform.SetParent(host.transform, false);
		var scroll = scrollGo.GetComponent<ScrollRect>();
		scroll.viewport = scrollGo.GetComponent<RectTransform>();
		var ui = host.AddComponent<SD_InputPanel_UI>();
		var field = typeof(SD_InputPanel_UI).GetField(
			"_inputColumn_scrollRect",
			System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
		Assert.That(field, Is.Not.Null);
		field.SetValue(ui, scroll);
		try {
			ui.ClipInputColumnToBoard();
			Assert.That(scrollGo.GetComponent<RectMask2D>(), Is.Not.Null);
		}
		finally {
			Object.DestroyImmediate(host);
		}
	}

	[Test]
	public void DraggedIconPivot_StaysInsideTheBoard() {
		var board = new GameObject("Board", typeof(RectTransform));
		var rt = board.GetComponent<RectTransform>();
		rt.pivot = new Vector2(0.5f, 0.5f);
		rt.sizeDelta = new Vector2(100f, 80f);
		rt.position = new Vector3(50f, 40f, 0f);
		try {
			Vector3 clamped = DraggableItem_UI.ClampWorldPointInside(rt, new Vector2(400f, -20f), new Vector2(10f, 10f));
			Assert.That(clamped.x, Is.InRange(10f, 90f));
			Assert.That(clamped.y, Is.InRange(10f, 70f));
			Vector3 inside = DraggableItem_UI.ClampWorldPointInside(rt, new Vector2(50f, 40f), new Vector2(10f, 10f));
			Assert.That(inside.x, Is.EqualTo(50f).Within(0.01f));
			Assert.That(inside.y, Is.EqualTo(40f).Within(0.01f));
		}
		finally {
			Object.DestroyImmediate(board);
		}
	}
}
