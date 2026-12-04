using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Multi View Z preview view switch (Layout / Depth). Depth preview must reuse the ControlNet depth
/// source (content_depthRender + GetDisposable_DepthTexture), restore the current view camera, and be wired
/// end-to-end: add-on button -> spz.py -> TCP RPC -> C# renderer.
/// </summary>
public sealed class ViewCameraDepthPreviewContractTests {

	static string Read(string relUnderAssets) {
		string path = Path.GetFullPath(Path.Combine(Application.dataPath, relUnderAssets));
		Assert.That(File.Exists(path), Is.True, path);
		return File.ReadAllText(path);
	}

	[Test]
	public void SocketServer_WhitelistsAndDispatchesDepthPreviewRpc() {
		string src = Read("_gm/Features/AddonSystem/Addon_SocketServer.cs");
		Assert.That(src, Does.Contain("\"spz.cmd.view_camera_depth_previews\""));
		Assert.That(src, Does.Contain("return ViewCameraDepthPreviewResult();"));
	}

	[Test]
	public void DepthPreview_UsesControlNetDepthSourceAndRestoresCamera() {
		string src = Read("_gm/Features/AddonSystem/Addon_SocketServer.cs");
		int start = src.IndexOf("static JObject ViewCameraDepthPreviewResult()", System.StringComparison.Ordinal);
		Assert.That(start, Is.GreaterThanOrEqualTo(0));
		int end = src.IndexOf("static JObject CryptomatteStatusResult()", start, System.StringComparison.Ordinal);
		Assert.That(end, Is.GreaterThan(start));
		string body = src.Substring(start, end - start);
		// Same snapshot + source texture as ControlNetUnit_UI Depth payload.
		Assert.That(body, Does.Contain("Update_callbacks_MGR.content_depthRender.Invoke()"));
		Assert.That(body, Does.Contain("cams.GetDisposable_DepthTexture()"));
		// Depth lock is taken and released; original view camera is restored in finally.
		Assert.That(body, Does.Contain("isLock: true"));
		Assert.That(body, Does.Contain("isLock: false"));
		Assert.That(body, Does.Contain("mgr.TrySetCurrentViewCameraIndex(prevIndex)"));
		// The user's nav lock is captured before the switches and restored after the camera is put back.
		Assert.That(body, Does.Contain("mgr.SnapshotNavigationCameraLock("));
		int restoreAt = body.IndexOf("mgr.RestoreNavigationCameraLock(", System.StringComparison.Ordinal);
		Assert.That(restoreAt, Is.GreaterThan(body.IndexOf("mgr.TrySetCurrentViewCameraIndex(prevIndex)", System.StringComparison.Ordinal)));
	}

	[Test]
	public void SpzPy_ExposesGetDepthPreviewsWrapper() {
		string py = Read("StreamingAssets/AddonSystem/spz.py");
		Assert.That(py, Does.Contain("def get_depth_previews(self):"));
		Assert.That(py, Does.Contain("\"spz.cmd.view_camera_depth_previews\""));
	}

	[Test]
	public void DepthPreview_RendersSingleImageNotGrid() {
		string src = Read("_gm/Features/AddonSystem/Addon_SocketServer.cs");
		int start = src.IndexOf("static JObject ViewCameraDepthPreviewResult()", System.StringComparison.Ordinal);
		Assert.That(start, Is.GreaterThanOrEqualTo(0));
		int end = src.IndexOf("static JObject CryptomatteStatusResult()", start, System.StringComparison.Ordinal);
		string body = src.Substring(start, end - start);
		Assert.That(body, Does.Not.Contain("ViewDepthComposeGrid"));
		Assert.That(body, Does.Not.Contain("foreach (int slot in slots)"));
		Assert.That(body, Does.Contain("tile.EncodeToPNG()"));
		Assert.That(body, Does.Contain("depth_preview.png"));
	}

	[Test]
	public void MultiViewZAddon_HasLeftRightArrowsUnderPreview() {
		string py = Read("StreamingAssets/Addons/StaticSubjectOrbitSPZ/__init__.py");
		Assert.That(py, Does.Contain("view_row = preview_host.add_inline_button_row(align=\"center\")"));
		Assert.That(py, Does.Contain("\"preview_view_prev\""));
		Assert.That(py, Does.Contain("\"preview_view_next\""));
		Assert.That(py, Does.Not.Contain("\"show_layout_view\""), "Old Layout button callback must not remain as a panel button.");
		Assert.That(py, Does.Not.Contain("\"show_depth_view\""), "Old Depth button callback must not remain as a panel button.");
		Assert.That(py, Does.Contain("_set_depth_live(True)"));
	}

	[Test]
	public void MultiViewZAddon_SettingsSectionIsCollapsibleFoldout() {
		string py = Read("StreamingAssets/Addons/StaticSubjectOrbitSPZ/__init__.py");
		Assert.That(py, Does.Contain("settings_fold = _panel.add_foldout(\"Settings\", start_open=True)"));
		int foldAt = py.IndexOf("settings_fold = _panel.add_foldout(\"Settings\"", System.StringComparison.Ordinal);
		Assert.That(foldAt, Is.GreaterThanOrEqualTo(0));
		// Origin / heading / FOV stay in Settings; module catalog is under Camera preview.
		int originAt = py.IndexOf("settings_host.add_text_input(\"Origin\"", System.StringComparison.Ordinal);
		int headingAt = py.IndexOf("settings_host.add_slider(\"Front heading\"", System.StringComparison.Ordinal);
		int fovAt = py.IndexOf("settings_host.add_slider(\"FOV\"", System.StringComparison.Ordinal);
		Assert.That(originAt, Is.GreaterThan(foldAt));
		Assert.That(headingAt, Is.GreaterThan(originAt));
		Assert.That(fovAt, Is.GreaterThan(headingAt));
		Assert.That(py, Does.Not.Contain("settings_host.add_slider(\"Remove slot\""));
		Assert.That(py, Does.Not.Contain("settings_host.add_text_input(\"Modules\""));
		Assert.That(py, Does.Not.Contain("settings_host.add_dropdown(\"Catalog\""));
		Assert.That(py, Does.Not.Contain("_panel.add_text_input(\"Origin\""));
		Assert.That(py, Does.Not.Contain("_panel.add_slider(\"Remove slot\""));
	}

	[Test]
	public void MultiViewZAddon_FoldoutsStayNamedForDragReorder() {
		string py = Read("StreamingAssets/Addons/StaticSubjectOrbitSPZ/__init__.py");
		Assert.That(py, Does.Contain("add_foldout(\"Camera preview\""));
		Assert.That(py, Does.Contain("add_foldout(\"Camera settings\""));
		Assert.That(py, Does.Contain("add_foldout(\"Settings\""));
		Assert.That(py, Does.Contain("camera_host.add_foldout(\"Presets\""));
		Assert.That(py.Replace("\r\n", "\n"), Does.Contain("preview_host.add_foldout(\n        \"Add cameras\""));
		Assert.That(py, Does.Contain("\"Named setups\""));
		Assert.That(py, Does.Contain("add_foldout(\"Before Generate\""));
		Assert.That(py, Does.Contain("add_text_input(\"Notes\", HELP, read_only=True, grow=True)"));
		string ui = Read("_gm/Features/AddonSystem/AddonUI_MGR.SpzGoSections.cs");
		Assert.That(ui, Does.Contain("RefreshFoldoutReorder(addonId)"));
		Assert.That(ui, Does.Not.Contain("header.AddComponent<AddonFoldoutReorder>()"),
			"AddFoldout must not attach IBeginDrag until RefreshUnder sees the host pref.");
		Assert.That(ui, Does.Not.Contain("\"ReorderHandle\""),
			"Foldout shuffle is the header itself (CommandRibbon-style), not a side grip.");
		string grow = Read("_gm/Features/AddonSystem/AddonUI_MGR.cs");
		Assert.That(grow, Does.Contain("\"PullBar\""));
		Assert.That(grow, Does.Contain("const float pullGripH = 20f;"));
		Assert.That(grow, Does.Contain("growField.startCompact = readOnly"));
	}

	[Test]
	public void MultiViewZAddon_CameraSettingsFoldoutUnderPreviewHoldsLookAroundAndBlend() {
		string py = Read("StreamingAssets/Addons/StaticSubjectOrbitSPZ/__init__.py").Replace("\r\n", "\n");
		int previewAt = py.IndexOf("preview_fold = _panel.add_foldout(\"Camera preview\"", System.StringComparison.Ordinal);
		int cameraAt = py.IndexOf("camera_fold = _panel.add_foldout(\"Camera settings\", start_open=True)", System.StringComparison.Ordinal);
		int settingsAt = py.IndexOf("settings_fold = _panel.add_foldout(\"Settings\"", System.StringComparison.Ordinal);
		Assert.That(previewAt, Is.GreaterThanOrEqualTo(0));
		Assert.That(cameraAt, Is.GreaterThan(previewAt), "Camera settings must sit right under Camera preview.");
		Assert.That(settingsAt, Is.GreaterThan(cameraAt), "Camera settings must come before Settings.");
		int lookAt = py.IndexOf("camera_host.add_button(\n        \"Look around\"", System.StringComparison.Ordinal);
		int blendAt = py.IndexOf("_el[\"auto_blend\"] = camera_host.add_toggle(", System.StringComparison.Ordinal);
		int dialAt = py.IndexOf("_el[\"dial\"] = [", System.StringComparison.Ordinal);
		Assert.That(dialAt, Is.GreaterThan(cameraAt), "Camera dial must live inside Camera settings.");
		Assert.That(dialAt, Is.LessThan(settingsAt), "Camera dial must not spill into Settings.");
		Assert.That(lookAt, Is.GreaterThan(dialAt));
		Assert.That(lookAt, Is.LessThan(settingsAt), "Look around must live inside Camera settings.");
		Assert.That(blendAt, Is.GreaterThan(lookAt), "Blend after Generate must sit under Look around.");
		Assert.That(blendAt, Is.LessThan(settingsAt), "Blend after Generate must live inside Camera settings.");
		int presetAt = py.IndexOf("preset_fold = camera_host.add_foldout(\"Presets\", start_open=True)", System.StringComparison.Ordinal);
		Assert.That(presetAt, Is.GreaterThan(blendAt), "Presets must nest under Camera settings, after Blend.");
		Assert.That(presetAt, Is.LessThan(settingsAt), "Presets must not sit beside Settings at panel root.");
		Assert.That(py, Does.Not.Contain("_panel.add_foldout(\"Presets\""), "Presets must not be a top-level panel foldout.");
		Assert.That(py, Does.Not.Contain("_panel.add_toggle(\n        \"Blend after Generate\""), "Blend must not float at panel root.");
		Assert.That(py, Does.Not.Contain("_panel.add_button(\n        \"Look around\""), "Look around must not float at panel root.");
	}

	[Test]
	public void MultiViewZAddon_ReRegisterResetsPreviewViewAndReleasesDepth() {
		string py = Read("StreamingAssets/Addons/StaticSubjectOrbitSPZ/__init__.py");
		int regAt = py.IndexOf("def register() -> None:", System.StringComparison.Ordinal);
		Assert.That(regAt, Is.GreaterThanOrEqualTo(0));
		string head = py.Substring(regAt, 400);
		// Old depth bind is released and the view resets before the new cell is created, so caption and mode agree.
		Assert.That(head, Does.Contain("_set_depth_live(False)"));
		Assert.That(head, Does.Contain("_preview_view = \"layout\""));
	}

	[Test]
	public void ArtIconLiveDepth_ClearsDeadSpriteReferenceOnBind() {
		string ui = Read("_gm/Features/AddonSystem/AddonUI_MGR.cs");
		int bindAt = ui.IndexOf("public bool SetArtIconLiveDepth(", System.StringComparison.Ordinal);
		Assert.That(bindAt, Is.GreaterThanOrEqualTo(0));
		int releaseAt = ui.IndexOf("ReleaseArtIconSprite(elementId);", bindAt, System.StringComparison.Ordinal);
		Assert.That(releaseAt, Is.GreaterThan(bindAt));
		// The face Image must stop referencing the sprite that ReleaseArtIconSprite just destroyed.
		int nullAt = ui.IndexOf("face.sprite = null;", releaseAt, System.StringComparison.Ordinal);
		Assert.That(nullAt, Is.GreaterThan(releaseAt));
		// Only the release comment sits between them; a long gap would mean the null clear drifted away.
		Assert.That(nullAt - releaseAt, Is.LessThan(200));
	}

	[Test]
	public void InlineButtonRow_AlignCenterIsWiredEndToEnd() {
		// Python kwarg -> RPC param -> AddonUI_MGR row alignment.
		string py = Read("StreamingAssets/AddonSystem/spz.py");
		Assert.That(py, Does.Contain("def add_inline_button_row(self, align=None):"));
		Assert.That(py, Does.Contain("payload[\"align\"] = str(align)"));
		string sock = Read("_gm/Features/AddonSystem/Addon_SocketServer.cs");
		Assert.That(sock, Does.Contain("@params[\"align\"]?.ToString()"));
		Assert.That(sock, Does.Contain("uiMgr.AddInlineButtonRow(addonId, panelIdParam, inlineRowAlign)"));
		string ui = Read("_gm/Features/AddonSystem/AddonUI_MGR.cs");
		Assert.That(ui, Does.Contain("layout.childAlignment = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;"));
	}

	[Test]
	public void MultiViewZAddon_DepthPreviewIsLive() {
		string py = Read("StreamingAssets/Addons/StaticSubjectOrbitSPZ/__init__.py");
		// Depth view binds the square to the live depth texture (no PNG re-render loop, no camera switch).
		Assert.That(py, Does.Contain("def _set_depth_live(on: bool) -> bool:"));
		Assert.That(py, Does.Contain("_panel.set_art_icon_live_depth(_el[\"preview\"], on)"));
		Assert.That(py, Does.Not.Contain("_depth_live_loop"));
		Assert.That(py, Does.Not.Contain("get_depth_previews"));
		int showAt = py.IndexOf("def show_depth_view()", System.StringComparison.Ordinal);
		Assert.That(showAt, Is.GreaterThanOrEqualTo(0));
		Assert.That(py.Substring(showAt, 400), Does.Contain("_set_depth_live(True)"));
		// Layout view and unregister release the bind.
		int layoutAt = py.IndexOf("def show_layout_view()", System.StringComparison.Ordinal);
		Assert.That(layoutAt, Is.GreaterThanOrEqualTo(0));
		string layoutHead = py.Substring(layoutAt, 400);
		Assert.That(layoutHead, Does.Contain("_set_depth_live(False)"));
		// Seamless return: the layout PNG (which releases the depth bind in the same UI call) must come before the release.
		Assert.That(layoutHead.IndexOf("_refresh_preview()", System.StringComparison.Ordinal),
			Is.LessThan(layoutHead.IndexOf("_set_depth_live(False)", System.StringComparison.Ordinal)));
		int unregAt = py.IndexOf("def unregister()", System.StringComparison.Ordinal);
		Assert.That(py.Substring(unregAt), Does.Contain("_set_depth_live(False)"));
	}

	[Test]
	public void MultiViewZAddon_ArrowsAreLargerAndCaptionFollowsView() {
		string py = Read("StreamingAssets/Addons/StaticSubjectOrbitSPZ/__init__.py");
		Assert.That(py, Does.Contain("_PREVIEW_ARROW_SIDE = 36"));
		Assert.That(py, Does.Contain("compact_side=_PREVIEW_ARROW_SIDE"));
		// Caption flips with the view: layout on layout, Depth on depth, and the fallback goes back to layout.
		Assert.That(py, Does.Contain("def _set_preview_caption(text: str) -> None:"));
		Assert.That(py, Does.Contain("_panel.set_art_icon_label(_el[\"preview\"], text)"));
		int showAt = py.IndexOf("def show_depth_view()", System.StringComparison.Ordinal);
		int layoutAt = py.IndexOf("def show_layout_view()", System.StringComparison.Ordinal);
		Assert.That(showAt, Is.GreaterThanOrEqualTo(0));
		Assert.That(layoutAt, Is.GreaterThanOrEqualTo(0));
		int depthEnd = py.IndexOf("\ndef ", showAt + 10, System.StringComparison.Ordinal);
		string depthBody = py.Substring(showAt, (depthEnd > 0 ? depthEnd : py.Length) - showAt);
		Assert.That(depthBody, Does.Contain("_set_preview_caption(_PREVIEW_CAPTION_DEPTH)"));
		Assert.That(depthBody, Does.Contain("_set_preview_caption(_PREVIEW_CAPTION_LAYOUT)"));
		int layoutEnd = py.IndexOf("\ndef ", layoutAt + 10, System.StringComparison.Ordinal);
		string layoutBody = py.Substring(layoutAt, (layoutEnd > 0 ? layoutEnd : py.Length) - layoutAt);
		Assert.That(layoutBody, Does.Contain("_set_preview_caption(_PREVIEW_CAPTION_LAYOUT)"));
		string sock = Read("_gm/Features/AddonSystem/Addon_SocketServer.cs");
		Assert.That(sock, Does.Contain("case \"spz.ui.set_art_icon_label\""));
		Assert.That(sock, Does.Contain("uiMgr.SetArtIconLabel(artElem, artText)"));
		Assert.That(sock, Does.Contain("@params[\"compact_side\"]"));
		string spzPy = Read("StreamingAssets/AddonSystem/spz.py");
		Assert.That(spzPy, Does.Contain("payload[\"compact_side\"] = float(compact_side)"));
		Assert.That(spzPy, Does.Contain("\"spz.ui.set_art_icon_label\""));
	}

	[Test]
	public void LiveDepthArtIcon_BindHasNoWhiteFlashOrGrayGap() {
		// Depth bind must not leave the white PNG face with no sprite, and must draw depth on its first frame.
		string ui = Read("_gm/Features/AddonSystem/AddonUI_MGR.cs");
		int bindAt = ui.IndexOf("public bool SetArtIconLiveDepth(", System.StringComparison.Ordinal);
		Assert.That(bindAt, Is.GreaterThanOrEqualTo(0));
		int labelAt = ui.IndexOf("public bool SetArtIconLabel(", bindAt, System.StringComparison.Ordinal);
		string body = ui.Substring(bindAt, labelAt - bindAt);
		Assert.That(body, Does.Contain("face.color = LiveDepthNeutralFaceColor;"));
		Assert.That(body, Does.Contain("overlay.texture = depthNow;"));
		// Release goes back to the neutral tone, never to a stale PNG white.
		int releaseAt = ui.IndexOf("void ReleaseLiveDepth(string elementId)", System.StringComparison.Ordinal);
		Assert.That(releaseAt, Is.GreaterThanOrEqualTo(0));
		Assert.That(ui.Substring(releaseAt, 700), Does.Contain("live.face.color = LiveDepthNeutralFaceColor;"));
		Assert.That(ui, Does.Contain("static readonly Color LiveDepthNeutralFaceColor"));
	}

	[Test]
	public void LiveDepthArtIcon_KeepsDepthTextureAspectWhenPanelResizes() {
		// Face rect stretches with panel width (fullscreen / right panel show-hide) and the depth RT follows the
		// viewport size, so the overlay must be aspect-fitted to the depth texture, not stretched into the face.
		string ui = Read("_gm/Features/AddonSystem/AddonUI_MGR.cs");
		int bindAt = ui.IndexOf("public bool SetArtIconLiveDepth(", System.StringComparison.Ordinal);
		Assert.That(bindAt, Is.GreaterThanOrEqualTo(0));
		int labelAt = ui.IndexOf("public bool SetArtIconLabel(", bindAt, System.StringComparison.Ordinal);
		string bind = ui.Substring(bindAt, labelAt - bindAt);
		Assert.That(bind, Does.Contain("overlayGo.AddComponent<AspectRatioFitter>()"));
		Assert.That(bind, Does.Contain("AspectRatioFitter.AspectMode.FitInParent"));
		Assert.That(bind, Does.Contain("fit.aspectRatio = DepthTextureAspect(depthNow);"));
		int lateAt = ui.IndexOf("void LateUpdate()", System.StringComparison.Ordinal);
		Assert.That(lateAt, Is.GreaterThanOrEqualTo(0));
		Assert.That(ui.Substring(lateAt, 600), Does.Contain("live.fit.aspectRatio = aspect;"));
	}

	[Test]
	public void LiveDepthArtIcon_CopiesControlNetThumbPattern() {
		// Same texture, shader, keyword and lock as ControlNetUnit_Thumb_UI, bound to an art-icon face.
		string ui = Read("_gm/Features/AddonSystem/AddonUI_MGR.cs");
		Assert.That(ui, Does.Contain("public bool SetArtIconLiveDepth(string elementId, bool on)"));
		Assert.That(ui, Does.Contain("cams._SD_depthCam_RT_R32_contrast"));
		Assert.That(ui, Does.Contain("Unlit/UI_Tintable_R_or_RGBA"));
		Assert.That(ui, Does.Contain("\"SHOW_R_CHANNEL_ONLY\", true"));
		Assert.That(ui, Does.Contain("LockOrUnlock_ByType(CameraTexType.DepthUserCamera, live.lockOwner, isLock: true)"));
		Assert.That(ui, Does.Contain("LockOrUnlock_ByType(CameraTexType.DepthUserCamera, live.lockOwner, isLock: false)"));
		// Live depth must draw through a RawImage overlay. An Image with a custom material and no sprite
		// has mainTexture == white, which the Canvas binds into _MainTex (white square regression).
		Assert.That(ui, Does.Contain("overlay.texture = depth;"));
		Assert.That(ui, Does.Contain("AddComponent<RawImage>()"));
		Assert.That(ui, Does.Not.Contain("face.material = mat;"));
		string sock = Read("_gm/Features/AddonSystem/Addon_SocketServer.cs");
		Assert.That(sock, Does.Contain("case \"spz.ui.set_art_icon_live_depth\""));
		Assert.That(sock, Does.Contain("uiMgr.SetArtIconLiveDepth(artElem, liveOn)"));
		string spzPy = Read("StreamingAssets/AddonSystem/spz.py");
		Assert.That(spzPy, Does.Contain("def set_art_icon_live_depth(self, element_id, on=True):"));
		Assert.That(spzPy, Does.Contain("\"spz.ui.set_art_icon_live_depth\""));
	}
}
