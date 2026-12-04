using System.IO;
using NUnit.Framework;
using UnityEngine;
using spz;

/// <summary>
/// OPEN RIGHT paint overlay covers the viewport's bottom-right corner. Settings gear, thank-you and help launchers
/// must shift to the overlay's inner edge (same inset as the inner right ribbon) and restore when it closes.
/// </summary>
public sealed class OpenRightOverlayCornerInsetContractTests {

	static string ReadRepo(string relative) =>
		File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", relative)));

	[Test]
	public void AnchoredX_ShiftsLeftByOverlayInset_AndIsIdentityWhenOff() {
		Assert.That(OpenRightOverlay_CornerInset_Math.AnchoredXWithOverlay(-24f, 0f), Is.EqualTo(-24f).Within(0.001f),
			"No overlay must leave the authored position untouched.");
		Assert.That(OpenRightOverlay_CornerInset_Math.AnchoredXWithOverlay(-24f, 400f), Is.EqualTo(-424f).Within(0.001f),
			"OPEN RIGHT overlay must pull the launcher left onto the leftover 3D picture.");
		Assert.That(OpenRightOverlay_CornerInset_Math.AnchoredXWithOverlay(-24f, -50f), Is.EqualTo(-24f).Within(0.001f),
			"A negative inset must never push the launcher right.");
	}

	[Test]
	public void Follower_SnapshotsBeforeShift_AndRestoresOnClose() {
		string src = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/OpenRightOverlay_CornerInset.cs");
		int late = src.IndexOf("void LateUpdate()", System.StringComparison.Ordinal);
		Assert.That(late, Is.GreaterThan(0));
		string body = src.Substring(late, System.Math.Min(2000, src.Length - late));
		Assert.That(body, Does.Contain("_baseAnchored = _rt.anchoredPosition;"),
			"The authored position must be snapshotted before the first shift.");
		Assert.That(body, Does.Contain("Restore();"),
			"Closing the overlay must restore the authored position via Restore().");
		int restore = src.IndexOf("void Restore()", System.StringComparison.Ordinal);
		Assert.That(restore, Is.GreaterThan(0));
		Assert.That(src.Substring(restore, System.Math.Min(300, src.Length - restore)),
			Does.Contain("_rt.anchoredPosition = _baseAnchored;"));
		Assert.That(body, Does.Contain("_lastWritten"),
			"Layout moves while the overlay is open must re-snapshot the base, not restore a stale one.");
		Assert.That(body, Does.Contain("IsRightDockOverlay"));
		Assert.That(body, Does.Contain("GetRightDockOverlayWidth()"));
	}

	[Test]
	public void Follower_FullView_ShiftsLaunchersPastRightEdgeRibbon() {
		// Full view (FULL SRN) pins the inner right ribbon to the screen edge; launchers must shift past it.
		string src = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/OpenRightOverlay_CornerInset.cs");
		int late = src.IndexOf("void LateUpdate()", System.StringComparison.Ordinal);
		Assert.That(late, Is.GreaterThan(0));
		string body = src.Substring(late, System.Math.Min(2000, src.Length - late));
		Assert.That(body, Does.Contain("ViewportFullViewOnScreen_Driver.IsActive"),
			"Full view must drive the corner shift, not only OPEN RIGHT.");
		Assert.That(body, Does.Contain("GetFullViewRightRibbonFootprintPx()"),
			"The shift must equal the right edge ribbon footprint (width + pad).");

		string vp = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/MainViewport_UI.cs");
		int fn = vp.IndexOf("public float GetFullViewRightRibbonFootprintPx()", System.StringComparison.Ordinal);
		Assert.That(fn, Is.GreaterThan(0), "MainViewport_UI must expose the full-view ribbon footprint.");
		Assert.That(vp.Substring(fn, System.Math.Min(900, vp.Length - fn)), Does.Contain("ScreenEdgeRibbonPadPx"));
	}

	[Test]
	public void DockClamp_KeepsWholeGizmoInsideVisibleMainCell() {
		var parentRect = new Rect(-960f, -540f, 1920f, 1080f); // parent local, pivot centre
		Vector2 topRight = new Vector2(960f, 540f);
		const float size = 104f;

		// Dock pushed past the parent's left edge (e.g. a narrow overlay-shifted slot): must clamp inside.
		Vector2 far = ViewportAxisGizmo_Math.ClampDockInsideParent(new Vector2(-3000f, -8f), topRight, parentRect, size);
		Assert.That(topRight.x + far.x - size, Is.GreaterThanOrEqualTo(parentRect.xMin - 0.001f),
			"The gizmo's left edge must stay inside the visible main cell.");

		// Normal, already-inside dock must not move.
		Vector2 inside = ViewportAxisGizmo_Math.ClampDockInsideParent(new Vector2(-400f, -8f), topRight, parentRect, size);
		Assert.That(inside, Is.EqualTo(new Vector2(-400f, -8f)));

		// Anchor past the top/right parent edge is pulled back onto it.
		Vector2 over = ViewportAxisGizmo_Math.ClampDockInsideParent(new Vector2(50f, 50f), topRight, parentRect, size);
		Assert.That(over.x, Is.EqualTo(0f).Within(0.001f));
		Assert.That(over.y, Is.EqualTo(0f).Within(0.001f));

		// Parent narrower than the widget: never push past the right edge.
		var narrow = new Rect(-40f, -540f, 80f, 1080f);
		Vector2 tiny = ViewportAxisGizmo_Math.ClampDockInsideParent(new Vector2(-10f, -8f), new Vector2(40f, 540f), narrow, size);
		Assert.That(tiny.x, Is.LessThanOrEqualTo(0f));
	}

	[Test]
	public void ApplyCornerDock_CallsClampBeforeWriting() {
		string src = File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..",
			"Assets/_gm/Features/Viewport/Main Viewport/ViewportAxisGizmo_UI.cs")));
		int dock = src.IndexOf("void ApplyCornerDock(float marginPx)", System.StringComparison.Ordinal);
		Assert.That(dock, Is.GreaterThan(0));
		string body = src.Substring(dock, System.Math.Min(2200, src.Length - dock));
		int clamp = body.IndexOf("ClampDockInsideParent", System.StringComparison.Ordinal);
		int write = body.IndexOf("_root.anchoredPosition = wanted;", System.StringComparison.Ordinal);
		Assert.That(clamp, Is.GreaterThan(0));
		Assert.That(write, Is.GreaterThan(clamp), "The clamp must run before the anchor is written.");
	}

	[Test]
	public void PayMoneyButton_AttachesCornerFollower() {
		string src = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/PayMoney_button.cs");
		Assert.That(src, Does.Contain("OpenRightOverlay_CornerInset.Attach(_button)"),
			"Thank-you button sits in the viewport's bottom-right corner and must follow OPEN RIGHT.");
	}

	[Test]
	public void SettingsLaunchers_AttachCornerFollower() {
		string src = ReadRepo("Assets/_gm/Features/Settings/Settings_UI.cs");
		Assert.That(src, Does.Contain("OpenRightOverlay_CornerInset.Attach(_openSettingsPanel_button)"),
			"Gear launcher must stay visible when OPEN RIGHT is on.");
		Assert.That(src, Does.Contain("OpenRightOverlay_CornerInset.Attach(_openHelpSettingsPanel_button)"));
	}
}
