using System;
using System.IO;
using NUnit.Framework;

/// <summary>
/// Viewport + pin-zone: orbit capture must drop in-flight pin drags; hover/layout must not NRE or divide by zero.
/// </summary>
public sealed class ViewportPinOrbitAndHoverGuardContractTests {

	static string Read(params string[] parts)
		=> File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PinsZone_OrbitCaptureDropsInFlightDrag() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CamerasMGR_PinsZone_UI.cs");
		Assert.That(src, Does.Contain("SetOrbitPinsHidden(true);"));
		Assert.That(src, Does.Contain("if (_draggedPin != null)"));
		Assert.That(src, Does.Contain("OnPinDropped(isLeftMouseButton: false)"));
		Assert.That(src, Does.Contain("if (UserCameras_MGR.instance == null || _pinsDefaults == null)"));
		Assert.That(src, Does.Contain("if (UserCameras_MGR.instance == null) { return -1; }"));
		Assert.That(src, Does.Contain("if (_cameraPins == null) { return; }"));
		Assert.That(src, Does.Contain("NormalizedPositionInRect_unclamped(vp.innerViewportRect.rect, localPoint)"));
	}

	[Test]
	public void ViewportChrome_GuardsSingletonsAndZeroRects() {
		string main = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "MainViewport_UI.cs");
		Assert.That(main, Does.Contain("static Vector2 SafePointToNormalized"));
		Assert.That(main, Does.Contain("if (EarlyUpdate_callbacks_MGR.instance != null)"));
		Assert.That(main, Does.Contain("if (Settings_MGR.instance != null)"));
		string grid = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "MainViewport_GuideLines_UI.cs");
		int guard = grid.IndexOf("_left_GuideLine == null", StringComparison.Ordinal);
		int assign = grid.IndexOf("_left_GuideLine.position", StringComparison.Ordinal);
		Assert.That(guard, Is.GreaterThanOrEqualTo(0));
		Assert.That(assign, Is.GreaterThan(guard));
		string col = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "RightColumn_UI.cs");
		Assert.That(col, Does.Contain("if (Global_Skeleton_UI.instance == null) return;"));
		string left = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "LeftRibbon_UI.cs");
		Assert.That(left, Does.Contain("if (input == null){ return; }"));
		string tips = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "Viewport_StatusText.cs");
		Assert.That(tips, Does.Contain("WelcomeScreenNovices_MGR.instance != null"));
		Assert.That(tips, Does.Contain("CheckForUpdates_MGR.instance != null"));
		string inner = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "InnerViewport_SizeReference.cs");
		Assert.That(inner, Does.Contain("if (EarlyUpdate_callbacks_MGR.instance != null)"));
	}

	[Test]
	public void OrbitPivot_GuardsCamerasAndSettings() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CameraOrbit_ClickPivot.cs");
		Assert.That(src, Does.Contain("cams != null ? cams._curr_viewCamera : null"));
		Assert.That(src, Does.Contain("Settings_MGR.instance == null || Settings_MGR.instance.get_isAlwaysFocusCameraPivot()"));
		Assert.That(src, Does.Contain("if (_pivotSphereRender == null){ return; }"));
	}
}
