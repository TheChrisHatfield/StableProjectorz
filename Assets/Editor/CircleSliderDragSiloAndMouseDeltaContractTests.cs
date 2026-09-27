using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using spz;

/// <summary>
/// Ribbon CircleSliders: Nomad apply still self-silos; drag uses Input System mouse/pen detection
/// (not legacy Mouse X) so the dial tracks off-widget; paint is siloed while any dial is dragging.
/// </summary>
public sealed class CircleSliderDragSiloAndMouseDeltaContractTests {

	[TearDown]
	public void TearDown() {
		SpzUiThemeOps.ResetTheme();
		var count = typeof(CircleSlider_Snapping_UI).GetField("_activeDragCount",
			BindingFlags.Static | BindingFlags.NonPublic);
		count?.SetValue(null, 0);
	}

	[Test]
	public void ApplyThemeTokens_SourceSelfSilos() {
		string src = File.ReadAllText(CircleSliderPath());
		int fn = src.IndexOf("public void ApplyThemeTokens(", System.StringComparison.Ordinal);
		Assert.That(fn, Is.GreaterThan(0));
		string body = src.Substring(fn, System.Math.Min(900, src.Length - fn));
		Assert.That(body, Does.Contain("ShouldRecolorBoundChrome"));
		Assert.That(body, Does.Contain("RestoreBoundChromeUnder(transform)"),
			"Leave/builtin must restore authored dial chrome — Nomad hit-face must not stick.");
	}

	[Test]
	public void DragDelta_UsesDynamicMousePenDetection_NotLegacyAxis() {
		string src = File.ReadAllText(CircleSliderPath());
		Assert.That(src, Does.Not.Contain("Input.GetAxis"),
			"Input System builds return 0 for the old mouse axis; ribbon dials would freeze off-widget.");
		Assert.That(src, Does.Contain("Mouse.current.delta"));
		Assert.That(src, Does.Contain("Pen.current.delta"));
		Assert.That(src, Does.Contain("ResolveHorizontalDragDelta"),
			"Device must be chosen each frame (mouse vs pen vs touch), not compiled once.");
		int resolve = src.IndexOf("float ResolveHorizontalDragDelta", System.StringComparison.Ordinal);
		Assert.That(resolve, Is.GreaterThan(0));
		string body = src.Substring(resolve, System.Math.Min(900, src.Length - resolve));
		Assert.That(body, Does.Contain("_accumulatedPointerDeltaX = 0f"),
			"Mouse/pen frames must drop OnDrag so the same motion is not applied twice.");
	}

	[Test]
	public void IsDraggingAny_SilosBrushPaint_Source() {
		string slider = File.ReadAllText(CircleSliderPath());
		Assert.That(slider, Does.Contain("public static bool IsDraggingAny"));
		Assert.That(slider, Does.Contain("SetDragging(false)"),
			"OnDisable/OnDestroy must drop the paint silo or a leftover dial drag blocks the brush.");
		string painter = File.ReadAllText(Path.Combine(Application.dataPath,
			"_gm", "Features", "Paint", "MaskPainter.cs"));
		Assert.That(painter, Does.Contain("CircleSlider_Snapping_UI.IsDraggingAny"),
			"Brush strokes must not consume the same mouse movement as a ribbon dial drag.");
		int preview = painter.IndexOf("void CursorPreviewUI_Reposition()", System.StringComparison.Ordinal);
		Assert.That(preview, Is.GreaterThan(0));
		string previewBody = painter.Substring(preview, System.Math.Min(700, painter.Length - preview));
		Assert.That(previewBody, Does.Contain("!CircleSlider_Snapping_UI.IsDraggingAny"),
			"Shift+RMB size drag must not fight the ribbon size dial.");
	}

	[Test]
	public void PointerDown_SetsIsDraggingAny() {
		var esGo = new GameObject("ES", typeof(EventSystem));
		var go = new GameObject("Dial", typeof(RectTransform));
		try {
			var slider = go.AddComponent<CircleSlider_Snapping_UI>();
			Assert.That(CircleSlider_Snapping_UI.IsDraggingAny, Is.False);
			var ev = new PointerEventData(esGo.GetComponent<EventSystem>()) {
				button = PointerEventData.InputButton.Left,
			};
			slider.OnPointerDown(ev);
			Assert.That(slider.IsDragging, Is.True);
			Assert.That(CircleSlider_Snapping_UI.IsDraggingAny, Is.True);
		} finally {
			Object.DestroyImmediate(go);
			Object.DestroyImmediate(esGo);
		}
	}

	static string CircleSliderPath() =>
		Path.Combine(Application.dataPath, "_gm", "_Core", "UI (reusable)",
			"Widgets and Gadgets", "Slider", "CircleSlider_Snapping_UI.cs");
}
