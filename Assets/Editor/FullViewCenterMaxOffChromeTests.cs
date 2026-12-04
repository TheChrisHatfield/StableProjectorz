using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>RPC center_max_off must settle chrome/layout like enter and in-app FULL/SRN exit.</summary>
public sealed class FullViewCenterMaxOffChromeTests {

	[Test]
	public void CenterMaxOff_SourceSyncsChromeAndLayoutLikeEnter() {
		string socket = Path.Combine(Application.dataPath, "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		string src = File.ReadAllText(socket);
		int off = src.IndexOf("mode == \"center_max_off\"", System.StringComparison.Ordinal);
		Assert.That(off, Is.GreaterThan(0));
		string body = src.Substring(off, System.Math.Min(900, src.Length - off));
		Assert.That(body, Does.Contain("TryExit()"));
		Assert.That(body, Does.Contain("SyncChromeToDriver()"),
			"center_max_off must not return after TryExit alone — outer chrome stays hidden");
		Assert.That(body, Does.Contain("ForceLayoutRefreshAfterPanelResize()"));
		Assert.That(body, Does.Contain("NotifyLayoutRefreshedForPendingGenRefit()"));
	}

	[Test]
	public void OpenRight_KeepsMonitorResolution_Source() {
		string path = Path.Combine(Application.dataPath, "_gm", "Features", "Viewport", "ViewportFullViewOnScreen_Driver.cs");
		string src = File.ReadAllText(path);
		int adaptive = src.IndexOf("void ApplyAdaptiveResolutionToSdInputsForCurrentSideState", System.StringComparison.Ordinal);
		Assert.That(adaptive, Is.GreaterThan(0));
		int adaptiveEnd = src.IndexOf("void NotifyLayoutRefreshedForPendingGenRefit", adaptive, System.StringComparison.Ordinal);
		Assert.That(adaptiveEnd, Is.GreaterThan(adaptive));
		string body = src.Substring(adaptive, adaptiveEnd - adaptive);
		Assert.That(body, Does.Contain("ApplyFullSrnScreenResolutionToSdInputs()"));
		Assert.That(body, Does.Not.Contain("ApplyOpenRightMainSlotResolutionToSdInputs()"),
			"OPEN RIGHT must not rewrite SD W/H to the viewport slot");
		int openRight = src.IndexOf("void ApplyOpenRightMainSlotResolutionToSdInputs", System.StringComparison.Ordinal);
		Assert.That(openRight, Is.GreaterThan(0));
		int openEnd = src.IndexOf("HasCapturedGenResolutionForFullViewSession", openRight, System.StringComparison.Ordinal);
		Assert.That(openEnd, Is.GreaterThan(openRight));
		string openBody = src.Substring(openRight, openEnd - openRight);
		Assert.That(openBody, Does.Contain("ApplyFullSrnScreenResolutionToSdInputs()"));
		Assert.That(openBody, Does.Not.Contain("mainViewportRect"));
	}

	[Test]
	public void OpenRight_InnerViewportFitsLeftoverSlot_NotSdAspect_Source() {
		string path = Path.Combine(Application.dataPath, "_gm", "Features", "Viewport", "Main Viewport", "InnerViewport_SizeReference.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("ShouldHideMirroredLeftColumnContent()"),
			"OPEN RIGHT (left column hidden, right open) must use leftover-slot aspect, not SD W/H");
		Assert.That(src, Does.Contain("leftoverParent"),
			"Fit the aspect-fitter parent after skeleton placement, not a stale mainViewportRect");
		Assert.That(src, Does.Not.Contain("ShouldUseBetweenRibbonsMainViewportPlacement() && mainRect"),
			"Between-ribbons-only gate skips OPEN RIGHT and letterboxes to SD 16:9");
	}

	[Test]
	public void OpenRight_OverlaysWithoutRestoringSkeletonRightWidth_Source() {
		string driver = Path.Combine(Application.dataPath, "_gm", "Features", "Viewport", "ViewportFullViewOnScreen_Driver.cs");
		string ribbon = Path.Combine(Application.dataPath, "_gm", "Features", "StableDiffusion",
			"WorkflowToolsRibbon SD", "RibbonViewportFullViewOnScreen_Toggle_UI.cs");
		string chrome = Path.Combine(Application.dataPath, "_gm", "Features", "Viewport", "FullView_OuterPanel_Chrome_Binder.cs");
		string mainVp = Path.Combine(Application.dataPath, "_gm", "Features", "Viewport", "Main Viewport", "MainViewport_UI.cs");
		string skeleton = Path.Combine(Application.dataPath, "_gm", "Layouts", "Skeleton", "Global_Skeleton_UI.cs");
		string driverSrc = File.ReadAllText(driver);
		string click = File.ReadAllText(ribbon);
		int clickAt = click.IndexOf("void OnFullViewMenuOpenRightDockClicked", System.StringComparison.Ordinal);
		Assert.That(clickAt, Is.GreaterThan(0));
		string clickBody = click.Substring(clickAt, System.Math.Min(900, click.Length - clickAt));
		Assert.That(clickBody, Does.Contain("TryToggleOpenRightDock()"));
		Assert.That(clickBody, Does.Not.Contain("SetSidePanelVisibility(false, true)"),
			"OPEN RIGHT after FULL SRN must not restore skeleton right width");
		Assert.That(driverSrc, Does.Contain("IsRightDockOverlay"));
		Assert.That(driverSrc, Does.Contain("IsRightPaintDockOpen"));
		Assert.That(driverSrc, Does.Contain("TryToggleOpenRightDock"));
		Assert.That(File.ReadAllText(skeleton), Does.Contain("PlaceRightColumnOverlay"));
		Assert.That(File.ReadAllText(skeleton), Does.Contain("GetRightDockOverlayWidth"));
		Assert.That(File.ReadAllText(skeleton), Does.Contain("TryGetRightDockOverlayInnerEdgeWorld"),
			"OPEN RIGHT leftover edge is shared: inner ribbon inset and axis-gizmo dock.");
		string gizmoUi = Path.Combine(Application.dataPath, "_gm", "Features", "Viewport", "Main Viewport", "ViewportAxisGizmo_UI.cs");
		Assert.That(File.ReadAllText(gizmoUi), Does.Contain("TryGetRightDockOverlayInnerEdgeWorld"),
			"Viewport axis gizmo must follow OPEN/HIDE RIGHT overlay, not stay under the paint column.");
		Assert.That(File.ReadAllText(chrome), Does.Contain("(!leftVisible && !rightVisible) || overlayRight"));
		Assert.That(File.ReadAllText(chrome), Does.Contain("Place_onto_RightColumn(rt)"));
		string mainVpSrc = File.ReadAllText(mainVp);
		Assert.That(mainVpSrc, Does.Contain("onEarlyUpdate2 += OnEarlyUpdate"));
		Assert.That(mainVpSrc, Does.Contain("GetRightDockOverlayWidth"));
		Assert.That(mainVpSrc, Does.Contain("ApplyOpenRightInnerRibbonInset"));
		int early = mainVpSrc.IndexOf("void OnEarlyUpdate()", System.StringComparison.Ordinal);
		int earlyEnd = mainVpSrc.IndexOf("void Update()", early, System.StringComparison.Ordinal);
		Assert.That(early, Is.GreaterThan(0));
		Assert.That(earlyEnd, Is.GreaterThan(early));
		string earlyBody = mainVpSrc.Substring(early, earlyEnd - early);
		Assert.That(earlyBody, Does.Contain("ApplyOpenRightInnerRibbonInset()"));
		Assert.That(earlyBody, Does.Not.Contain("OnSettings_VerticalRibbonsSwapped"),
			"EarlyUpdate must not rewrite holder offsets every frame");
		Assert.That(mainVpSrc, Does.Not.Contain("Place_onto_MainViewport_between_ribbons(_container_rectTransf)"));
	}

	[Test]
	public void RightEdgeRibbon_PadsInFromScreenEdge_WhenRightPanelCollapsed_Source() {
		string mainVp = Path.Combine(Application.dataPath, "_gm", "Features", "Viewport", "Main Viewport", "MainViewport_UI.cs");
		string src = File.ReadAllText(mainVp);
		Assert.That(src, Does.Contain("const float ScreenEdgeRibbonPadPx"));
		int at = src.IndexOf("void ApplyOpenRightInnerRibbonInset()", System.StringComparison.Ordinal);
		Assert.That(at, Is.GreaterThan(0));
		string body = src.Substring(at, System.Math.Min(2800, src.Length - at));
		Assert.That(body, Does.Contain("rightInset = ScreenEdgeRibbonPadPx"));
		Assert.That(body, Does.Contain("leftInset = ScreenEdgeRibbonPadPx"),
			"FULL SRN must pad the left inner ribbon the same px as the right, in reverse");
		Assert.That(body, Does.Contain("extendHolderRight = true"),
			"Collapsed-right pad must extend the viewport holder under the sliver");
		Assert.That(body, Does.Contain("extendHolderLeft = true"),
			"Collapsed-left pad must extend the viewport holder under the left sliver");
		Assert.That(body, Does.Contain("extendHolderRight ? 0f : -rightW"),
			"Holder offsetMax must reach the screen edge so the right pad is viewport background");
		Assert.That(body, Does.Contain("extendHolderLeft ? 0f : leftW"),
			"Holder offsetMin must reach the screen edge so the left pad is viewport background");
		Assert.That(body, Does.Contain("if (_viewport_holder_rect == null)"),
			"Holder offsets must re-apply on leave, not only when a pad is active");
		Assert.That(body, Does.Contain("wantLeft = new Vector2(leftInset, 0f)"));
		Assert.That(body, Does.Contain("wantRight = new Vector2(-rightInset, 0f)"));
	}

	[Test]
	public void OuterChromeBinder_ResubscribesAfterSubsystemRegistration_Source() {
		string path = Path.Combine(Application.dataPath, "_gm", "Features", "Viewport", "FullView_OuterPanel_Chrome_Binder.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("RuntimeInitializeLoadType.SubsystemRegistration"));
		Assert.That(src, Does.Contain("ActiveChanged -= OnFullViewActiveChanged"));
		Assert.That(src, Does.Contain("ActiveChanged += OnFullViewActiveChanged"));
	}
}
