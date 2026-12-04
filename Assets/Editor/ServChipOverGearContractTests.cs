using System.IO;
using NUnit.Framework;
using UnityEngine;
using spz;

/// <summary>
/// SD SERV "2D" chip: default layout keeps the authored placement. In FULL SRN / OPEN RIGHT it keeps that same
/// placement relative to the main viewport top-right, then adapts like the axis gizmo (overlay edge + right ribbon).
/// </summary>
public sealed class ServChipOverGearContractTests {

	static string ReadRepo(string relative) =>
		File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", relative)));

	[Test]
	public void ShouldAdapt_OnlyInFullViewOrOpenRight() {
		Assert.That(ServChipOverGear_Math.ShouldAdaptToViewport(false, false), Is.False,
			"Default layout keeps the authored 2D chip placement.");
		Assert.That(ServChipOverGear_Math.ShouldAdaptToViewport(true, false), Is.True,
			"FULL SRN must adapt the chip from the default placement.");
		Assert.That(ServChipOverGear_Math.ShouldAdaptToViewport(false, true), Is.True,
			"OPEN RIGHT must adapt the chip as the overlay covers the right edge.");
		Assert.That(ServChipOverGear_Math.ShouldAdaptToViewport(true, true), Is.True);
	}

	[Test]
	public void ClampRightEdge_NoOverlayNoRibbon_KeepsDefaultEdge() {
		Assert.That(ServChipOverGear_Math.ClampRightEdge(900f, false, 0f, false, 0f, 8f), Is.EqualTo(900f));
	}

	[Test]
	public void ClampRightEdge_OverlayInnerEdge_MovesChipLeft() {
		Assert.That(ServChipOverGear_Math.ClampRightEdge(900f, true, 700f, false, 0f, 8f), Is.EqualTo(700f).Within(0.001f),
			"OPEN RIGHT overlay must pull the chip off the paint column.");
		Assert.That(ServChipOverGear_Math.ClampRightEdge(600f, true, 700f, false, 0f, 8f), Is.EqualTo(600f).Within(0.001f),
			"Clamp only moves left; a chip already left of the overlay stays put.");
	}

	[Test]
	public void ClampRightEdge_RightRibbon_KeepsGapLeftOfRibbon() {
		Assert.That(ServChipOverGear_Math.ClampRightEdge(1900f, false, 0f, true, 1800f, 8f), Is.EqualTo(1792f).Within(0.001f),
			"The chip must stop short of the right-edge inner ribbon with a clear gap.");
	}

	[Test]
	public void ClampInsideRange_UpperBoundWins() {
		Assert.That(ServChipOverGear_Math.ClampInsideRange(5000f, 0f, 1920f, 100f), Is.EqualTo(1920f).Within(0.001f));
		Assert.That(ServChipOverGear_Math.ClampInsideRange(-50f, 0f, 1920f, 100f), Is.EqualTo(100f).Within(0.001f));
	}

	[Test]
	public void AnchoredDelta_AlignsLocalPoints() {
		Vector2 self = new Vector2(80f, 10f);
		Vector2 target = new Vector2(20f, 12f);
		Assert.That(ServChipOverGear_Math.AnchoredDeltaToAlign(self, target),
			Is.EqualTo(new Vector2(-60f, 2f)));
	}

	[Test]
	public void ConnectionPanel_AttachesFollower() {
		string src = ReadRepo("Assets/_gm/Features/Connection/ConnectionPanel_UI.cs");
		Assert.That(src, Does.Contain("ServChipOverGear.Attach(this, chipRt)"),
			"2D/3D SERV hosts must follow the Settings gear in full view.");
	}

	[Test]
	public void Follower_UsesLateHub_AndRestores() {
		string src = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/ServChipOverGear.cs");
		Assert.That(src, Does.Contain("LateUpdate_callbacks_MGR"),
			"Post-inset pass so OPEN RIGHT / FULL SRN inset is already applied.");
		Assert.That(src, Does.Contain("BindLateHub()"),
			"Hub may not exist yet in OnEnable; bind lazily so the post-inset pass is not skipped.");
		Assert.That(src, Does.Contain("void LateUpdate()"),
			"Same-frame pass even if the late-update hub is not ready yet.");
		Assert.That(src, Does.Contain("Canvas.willRenderCanvases += Apply"),
			"Final pass after canvas layout so the strip re-place / layout rebuild cannot snap the chip back.");
		Assert.That(src, Does.Contain("Restore()"),
			"Leaving full view must restore the authored chip position.");
		Assert.That(src, Does.Contain("_baseAnchored = _rt.anchoredPosition"),
			"Snapshot the authored spot before the first adapt write.");
	}

	[Test]
	public void Follower_DefaultPlacement_IsViewportTopRightOffset_AndGearInFullView() {
		string src = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/ServChipOverGear.cs");
		Assert.That(src, Does.Contain("_authoredOffsetScreen"),
			"Default placement must be recorded as an offset from the main viewport top-right.");
		Assert.That(src, Does.Contain("mainVp.mainViewportRect"),
			"Full-view placement anchors to the same viewport corner the default layout uses.");
		Assert.That(src, Does.Contain("ClampRightEdge("),
			"Adaptive right edge must stop short of the OPEN RIGHT overlay and the right-edge ribbon.");
		Assert.That(src, Does.Contain("TryGetRightDockOverlayInnerEdgeWorld"),
			"Overlay edge must come from the skeleton, the same source as the axis gizmo.");
		Assert.That(src, Does.Contain("Settings_UI"),
			"Full view / OPEN RIGHT must center the chip on the Settings gear.");
		Assert.That(src, Does.Contain("GearLauncherRect"),
			"The gear anchor must come from Settings_UI.GearLauncherRect, not a guessed corner.");
	}

	[Test]
	public void CenterAboveGear_CentersOnGearAndSitsOnTop() {
		Vector2 c = ServChipOverGear_Math.CenterAboveGear(500f, 100f, 40f, 0f);
		Assert.That(c.x, Is.EqualTo(500f).Within(0.001f), "Chip must be horizontally centered on the gear.");
		Assert.That(c.y, Is.EqualTo(120f).Within(0.001f), "Chip center must be half its height above the gear top.");
	}

	[Test]
	public void CenterAboveGear_NegativeGapClampsToFlush() {
		Vector2 c = ServChipOverGear_Math.CenterAboveGear(500f, 100f, 40f, -5f);
		Assert.That(c.y, Is.EqualTo(120f).Within(0.001f));
	}

	[Test]
	public void FullViewBinder_KeepsStripVisibleOnOpenRight() {
		string src = ReadRepo("Assets/_gm/Features/Viewport/FullView_OuterPanel_Chrome_Binder.cs");
		Assert.That(src, Does.Contain("bool hideConnectionStrip = false;"),
			"Hiding the strip on OPEN RIGHT would drop the chip instead of adapting it.");
	}
}
