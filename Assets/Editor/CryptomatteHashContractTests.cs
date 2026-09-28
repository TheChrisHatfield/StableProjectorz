using System.IO;
using NUnit.Framework;
using spz;

/// <summary>
/// Psyop cryptomatte ids against face_cu_0001.exr and the object-layer header key.
/// Spec: docs/specs/spz-cryptomatte/spec.md
/// </summary>
public sealed class CryptomatteHashContractTests {

	[Test]
	public void EyeR_MatchesGoldenExrId() {
		Assert.That(CryptomatteHash.IdToHex(CryptomatteHash.Mm3HashFloatBits("EYE_R")), Is.EqualTo("f8dd0af3"));
	}

	[Test]
	public void EyeL_MatchesGoldenExrId() {
		Assert.That(CryptomatteHash.IdToHex(CryptomatteHash.Mm3HashFloatBits("EYE_L")), Is.EqualTo("94a1064b"));
	}

	[Test]
	public void ObjectLayerHash_MatchesGoldenHeader() {
		Assert.That(CryptomatteHash.LayerHash("ViewLayer.CryptoObject"), Is.EqualTo("542cafa"));
	}

	[Test]
	public void NullAssetName_HashesToZeroBits() {
		Assert.That(CryptomatteHash.IdToHex(CryptomatteHash.Mm3HashFloatBits("(null)")), Is.EqualTo("00000000"));
		Assert.That(CryptomatteHash.BitsToFloat(CryptomatteHash.Mm3HashFloatBits("(null)")), Is.EqualTo(0f));
	}

	[Test]
	public void SameName_HashesTheSameWayTwice() {
		uint a = CryptomatteHash.Mm3HashFloatBits("GIRL_BODY.010");
		uint b = CryptomatteHash.Mm3HashFloatBits("GIRL_BODY.010");
		Assert.That(a, Is.EqualTo(b));
		Assert.That(CryptomatteHash.Mm3HashFloatBits("EYE_R"), Is.Not.EqualTo(CryptomatteHash.Mm3HashFloatBits("EYE_L")));
	}

	[Test]
	public void MultiViewKey_UsesCameraSlot_NotASpace() {
		Assert.That(CryptomatteHash.SanitizeObjectName("EYE_R  f8dd0af3"), Is.EqualTo("EYE_R"));
		Assert.That(CryptomatteHash.SanitizeObjectName("1. arm_cam0  3a87ec2b"), Is.EqualTo("arm_cam0"));
		Assert.That(CryptomatteHash.SanitizeObjectName("arm_cam0"), Is.EqualTo("arm_cam0"));
		Assert.That(CryptomatteHash.ManifestKey("EYE_R", null), Is.EqualTo("EYE_R"));
		Assert.That(CryptomatteHash.ManifestKey("arm", 0), Is.EqualTo("arm_cam0"));
		Assert.That(CryptomatteHash.ManifestKey("arm", 1), Is.EqualTo("arm_cam1"));
		uint cam0 = CryptomatteHash.Mm3HashFloatBits(CryptomatteHash.ManifestKey("arm", 0));
		uint cam1 = CryptomatteHash.Mm3HashFloatBits(CryptomatteHash.ManifestKey("arm", 1));
		Assert.That(cam0, Is.Not.EqualTo(cam1));
		Assert.That(CryptomatteHash.IdToHex(cam0), Is.EqualTo("3a87ec2b"));
		Assert.That(CryptomatteHash.ManifestKey("arm_cam0", 0), Is.EqualTo("arm_cam0"));
		Assert.That(CryptomatteHash.ManifestKey("arm_cam0", null), Is.EqualTo("arm_cam0"));
		Assert.That(() => CryptomatteHash.ManifestKey("arm_cam0", 1), Throws.TypeOf<System.ArgumentException>());
		Assert.That(CryptomatteCapture.ViewCameraIndexFromExrPath(@"C:\out\cryptomatte_cam4.exr"), Is.EqualTo(4));
		Assert.That(CryptomatteCapture.ViewCameraIndexFromExrPath("mesh.exr"), Is.EqualTo(-1));
	}

	[Test]
	public void ExrHeader_ContainsObjectLayerKey() {
		string path = Path.Combine(Path.GetTempPath(), "spz_crypto_header.exr");
		CryptomatteExrWriter.WriteObjectMatte(
			path, 1, 1, new[] { 1f }, new[] { 1f }, new[] { "EYE_R" },
			new[] { 1f }, new[] { 1f }, new[] { "Paint" }, new[] { "(null)" });
		byte[] bytes = File.ReadAllBytes(path);
		string text = System.Text.Encoding.ASCII.GetString(bytes);
		Assert.That(bytes[0], Is.EqualTo(0x76));
		Assert.That(text, Does.Contain("cryptomatte/542cafa/name"));
		Assert.That(text, Does.Contain("ViewLayer.CryptoObject00.r"));
		Assert.That(text, Does.Contain("ViewLayer.CryptoMaterial00.r"));
		Assert.That(text, Does.Contain("ViewLayer.CryptoAsset00.r"));
		Assert.That(text, Does.Contain("ViewLayer.Combined.R"));
		Assert.That(text, Does.Contain("f8dd0af3"));
		Assert.That(text, Does.Contain("\"(null)\":\"00000000\""));
		string paint = CryptomatteHash.IdToHex(CryptomatteHash.Mm3HashFloatBits("Paint"));
		Assert.That(text, Does.Contain(paint));
		string side = File.ReadAllText(Path.ChangeExtension(path, ".json"));
		Assert.That(side, Does.Contain("\"coverage\":\"hard\""));
		CryptomatteExrWriter.ZipSelfCheck();
		Assert.That(text, Does.Contain("compression"));
	}

	[Test]
	public void AddonCommand_IsRegisteredOnTheSocket() {
		string socket = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs"));
		Assert.That(socket, Does.Contain("spz.cmd.cryptomatte_id"));
		Assert.That(socket, Does.Contain("spz.cmd.cryptomatte_arm"));
		Assert.That(socket, Does.Contain("spz.cmd.cryptomatte_write"));
		Assert.That(socket, Does.Contain("spz.cmd.cryptomatte_list_ids"));
		Assert.That(socket, Does.Contain("spz.cmd.cryptomatte_preview"));
		Assert.That(socket, Does.Contain("CryptomatteListIdsResult"));
		Assert.That(socket, Does.Contain("DefersResponseUntilCryptomattePackIdle"));
		Assert.That(socket, Does.Contain("ProcessRequestDirect cannot wait for Arm/Write slices"));
		Assert.That(socket, Does.Contain("BeginCommandAndRespondWhenCryptomattePackIdle"));
		Assert.That(socket, Does.Contain("CoCryptomatteWrite"));
		Assert.That(socket, Does.Contain("CoCryptomatteListIds"));
		Assert.That(socket, Does.Contain("BeginRestoreTick"));
		Assert.That(socket, Does.Contain("GetFrameBudget"));
		Assert.That(socket, Does.Contain("RegisterRestoreBanditObservation"));
		Assert.That(socket, Does.Contain("BeginCollapseCompositeSession"));
		Assert.That(socket, Does.Contain("inner.MoveNext()"));
		Assert.That(socket, Does.Contain("files == null"));
		Assert.That(socket, Does.Contain("maxSlices = 1"));
		Assert.That(socket, Does.Contain("CryptomatteArmPrepareKeepLock"));
		Assert.That(socket, Does.Contain("BeginSlicedArm"));
		Assert.That(socket, Does.Contain("SetArmSlice"));
		Assert.That(socket, Does.Contain("InvokeArmedDepth"));
		string capture = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "Cryptomatte", "CryptomatteCapture.cs"));
		Assert.That(capture, Does.Contain("InvokeArmedDepth"));
		Assert.That(capture, Does.Contain("if (!_arm || !_depthTick) return"));
		Assert.That(socket, Does.Contain("FocusArmSliceCamera"));
		Assert.That(socket, Does.Contain("TrySetCurrentViewCameraIndex(restoreView)"));
		Assert.That(socket, Does.Contain("TrySetTextInputByLabel"));
		string addonUiSrc = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "AddonUI_MGR.cs"));
		Assert.That(addonUiSrc, Does.Contain("TrySetTextInputByLabel"));
		Assert.That(addonUiSrc, Does.Contain("grow.Refit()"));
		Assert.That(addonUiSrc, Does.Contain("TextInput_"));
		string sched = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "Undo", "PaintUndo_Scheduler.cs"));
		Assert.That(sched, Does.Contain("if (maxSlices < 1) maxSlices = 1"));
		string http = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "Addon_HttpServer.cs"));
		Assert.That(http, Does.Contain("BeginCryptomattePackPublish"));
		Assert.That(http, Does.Contain("DefersResponseUntilCryptomattePackIdle"));
		string agentTools = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AgentBridge", "SPZ_Agent_Tools.cs"));
		Assert.That(agentTools, Does.Contain("DefersResponseUntilCryptomattePackIdle"));
		Assert.That(agentTools, Does.Contain("BeginCryptomattePackPublish"));
		Assert.That(socket, Does.Contain("CryptomatteHash.ManifestKey"));
		string addon = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "StreamingAssets", "Addons", "CryptomatteSPZ", "__init__.py"));
		Assert.That(addon, Does.Contain("spz.cmd.cryptomatte_id"));
		Assert.That(addon, Does.Contain("spz.cmd.cryptomatte_arm"));
		Assert.That(addon, Does.Contain("spz.cmd.cryptomatte_write"));
		Assert.That(addon, Does.Contain("spz.cmd.cryptomatte_list_ids"));
		Assert.That(addon, Does.Contain("def list_object_ids"));
		Assert.That(addon, Does.Contain("add_dropdown("));
		Assert.That(addon, Does.Contain("\"layer_mode\""));
		Assert.That(addon, Does.Contain("\"id_normalize\""));
		Assert.That(addon, Does.Contain("add_toggle("));
		Assert.That(addon, Does.Contain("\"debug_preview\""));
		Assert.That(addon, Does.Contain("\"save_npy\""));
		Assert.That(addon, Does.Contain("npy_prefix"));
		Assert.That(addon, Does.Contain("exr_file"));
		Assert.That(addon, Does.Contain("List object IDs"));
		Assert.That(addon, Does.Contain("raise ValueError(\"L is locked to 3\")"));
		Assert.That(addon, Does.Contain("must be true or false"));
		Assert.That(addon, Does.Contain("must be one of {options}"));
		Assert.That(addon, Does.Contain("Blender objects in this matte"));
		Assert.That(addon, Does.Contain("cam.get(\"hexes\")"));
		Assert.That(addon, Does.Contain("for i, cam_name in enumerate(cam.get(\"names\")"));
		Assert.That(addon, Does.Contain("def register"));
		Assert.That(addon, Does.Contain("def preview_id"));
		Assert.That(addon, Does.Contain("def preview_next_cam"));
		Assert.That(addon, Does.Contain("def preview_prev_cam"));
		Assert.That(addon, Does.Contain("spz.cmd.cryptomatte_preview"));
		Assert.That(addon, Does.Contain("Next clown cam"));
		string cnPreview = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_ImagesDisplay.cs"));
		Assert.That(cnPreview, Does.Contain("CryptomatteCapture.LastPreviewPath"));
		Assert.That(cnPreview, Does.Contain("path == _cryptoPreviewPath"));
		Assert.That(cnPreview, Does.Contain("GetLastWriteTimeUtc"));
		Assert.That(addon, Does.Contain("add_art_icon"));
		Assert.That(addon, Does.Contain("ADDON_ID = \"CryptomatteSPZ\""));
		Assert.That(addon, Does.Contain("ADDON_TITLE = \"SPZ Cryptomatte\""));
		Assert.That(addon, Does.Contain("_DEPTH_PREVIEW_PX = 354"));
		Assert.That(addon, Does.Contain("preview_row"));
		Assert.That(addon, Does.Contain("preview_host"));
		Assert.That(addon, Does.Contain("type(_panel)(_panel._client, preview_row"));
		Assert.That(addon, Does.Contain("if not _el[\"preview\"] and preview_host is not _panel"));
		string uiMgr = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "AddonUI_MGR.cs"));
		Assert.That(uiMgr, Does.Contain("DepthPreviewScreenSize = 354f"));
		Assert.That(uiMgr, Does.Contain("RememberAddonUiGameObject"));
		Assert.That(uiMgr, Does.Contain("IndexOf(\"cryptomatte\""));
		Assert.That(uiMgr, Does.Contain("FilterMode.Point"));
		Assert.That(addon, Does.Contain("add_text_input(\"Object\", \"\")"));
		string addonJson = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "StreamingAssets", "Addons", "CryptomatteSPZ", "addon.json"));
		Assert.That(addonJson, Does.Contain("C=6"));
		Assert.That(addonJson, Does.Not.Contain("does not pack crypto_c6"));
		string wire = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Render", "VisualizeFinalMat_Helper.cs"));
		Assert.That(wire, Does.Contain("ui != null && ui._useWireframe_onSelected"));
		Assert.That(addon, Does.Contain("EXR folder"));
		Assert.That(addon, Does.Contain("isinstance(result, dict)"));
		string shader = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "Cryptomatte", "Resources", "CryptomatteId.shader"));
		Assert.That(shader, Does.Contain("_CryptoVP"));
		Assert.That(shader, Does.Contain("Cull Off"));
		Assert.That(shader, Does.Not.Contain("Cull Back"));
		Assert.That(shader, Does.Not.Contain("UNITY_MATRIX_MVP"));
		Assert.That(shader, Does.Not.Contain("UNITY_MATRIX_VP"));
		Assert.That(shader, Does.Not.Contain("Upgrade NOTE"));
		Assert.That(capture, Does.Contain("SD_3D_Mesh"));
		Assert.That(socket, Does.Contain("cameraParams"));
		Assert.That(socket, Does.Contain("CameraTexType.DepthUserCamera"));
		Assert.That(socket, Does.Contain("Depth render target is missing"));
		Assert.That(socket, Does.Contain("EnsureSdDepthRts"));
		Assert.That(socket, Does.Contain("waitRt"));
		string camTex = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "UserCameras_MGR_CamTextures.cs"));
		Assert.That(camTex, Does.Contain("EnsureSdDepthRts"));
		Assert.That(camTex, Does.Contain("depthCam_keepRendering.isLocked()"));
		Assert.That(socket, Does.Contain("_SD_depthCam_RT_R32_linear"));
	}

	[Test]
	public void ArmAndWrite_AreLongRunningRpc() {
		string socket = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs"));
		int longOp = socket.IndexOf("static bool IsLongRunningMethod", System.StringComparison.Ordinal);
		Assert.That(longOp, Is.GreaterThanOrEqualTo(0));
		string longBody = socket.Substring(longOp, System.Math.Min(900, socket.Length - longOp));
		Assert.That(longBody, Does.Contain("spz.cmd.cryptomatte_arm"));
		Assert.That(longBody, Does.Contain("spz.cmd.cryptomatte_write"));
		Assert.That(longBody, Does.Contain("spz.cmd.cryptomatte_list_ids"));
		Assert.That(longBody, Does.Contain("spz.cmd.cryptomatte_id"));
		Assert.That(longBody, Does.Contain("spz.cmd.cryptomatte_status"));
		string spz = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "StreamingAssets", "AddonSystem", "spz.py"));
		int pyLong = spz.IndexOf("_LONG_OP_METHODS", System.StringComparison.Ordinal);
		string pyBody = spz.Substring(pyLong, System.Math.Min(900, spz.Length - pyLong));
		Assert.That(pyBody, Does.Contain("spz.cmd.cryptomatte_arm"));
		Assert.That(pyBody, Does.Contain("spz.cmd.cryptomatte_write"));
		Assert.That(pyBody, Does.Contain("spz.cmd.cryptomatte_list_ids"));
		Assert.That(pyBody, Does.Contain("spz.cmd.cryptomatte_id"));
		Assert.That(pyBody, Does.Contain("spz.cmd.cryptomatte_status"));
		string addon = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "StreamingAssets", "Addons", "CryptomatteSPZ", "__init__.py"));
		Assert.That(addon, Does.Contain("def _start_job"));
		Assert.That(addon, Does.Contain("CryptomatteSPZ-write"));
		Assert.That(addon, Does.Contain("CryptomatteSPZ-arm"));
		Assert.That(socket, Does.Contain("ReadObjectAndPackC6"));
		Assert.That(socket, Does.Contain("ReadNpyCHW"));
		Assert.That(socket, Does.Contain("CryptomatteRequireL3"));
		Assert.That(socket, Does.Contain("EndsWith(\".exr\""));
		Assert.That(socket, Does.Contain("CryptomatteCapture.AbortArm()"));
		string capture = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "Cryptomatte", "CryptomatteCapture.cs"));
		Assert.That(capture, Does.Contain("AbortArm"));
		Assert.That(capture, Does.Contain("_lastArmedSlotCount = 0"));
		Assert.That(capture, Does.Contain("ModelRenderers"));
		Assert.That(capture, Does.Contain("_meshRenderer"));
		Assert.That(addon, Does.Contain("if not exr_file:"));
		Assert.That(capture, Does.Contain("No 3D model is loaded"));
		Assert.That(capture, Does.Contain("GetComponentInParent<SD_3D_Mesh>(true)"));
		Assert.That(capture, Does.Contain("UniqueObjectKey"));
		Assert.That(capture, Does.Contain("while (keys.Contains(key))"));
		Assert.That(capture, Does.Contain("Directory.Exists(full)"));
		Assert.That(capture, Does.Contain("cryptomatte_cam*.exr"));
		Assert.That(capture, Does.Contain("SetMatrix(\"_CryptoVP\""));
		Assert.That(capture, Does.Contain("CompactMattesByViewCamera"));
		Assert.That(capture, Does.Contain("if (!drew) continue"));
		Assert.That(capture, Does.Contain("CaptureViewCameraSlots"));
		Assert.That(capture, Does.Contain("WantedNumViewCameras"));
		Assert.That(capture, Does.Contain("CaptureNumViewCameras"));
		Assert.That(capture, Does.Contain("IsHoldingViewCameras"));
		Assert.That(capture, Does.Contain("PreviewEdgePx"));
		Assert.That(capture, Does.Contain("AlignDepthCameraToViewSlot"));
		Assert.That(capture, Does.Contain("BindImmediateClip"));
		Assert.That(capture, Does.Contain("depthCamera.aspect = width / (float)height"));
		string depthCam = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "Depth", "Depth_UserCamera.cs"));
		Assert.That(depthCam, Does.Contain("fullFrameDepth"));
		Assert.That(depthCam, Does.Contain("SdDepthUsesIndependentFullFrame"));
		Assert.That(depthCam, Does.Contain("Quiet / Multi View Z"));
		Assert.That(depthCam, Does.Contain("CryptomatteCapture.IsArmed"));
		Assert.That(depthCam, Does.Contain("_view_camera_inParent != null"));
		Assert.That(depthCam, Does.Contain("_view_camera_inParent.myCamera == null"));
		Assert.That(capture, Does.Contain("GetGPUProjectionMatrix"));
		Assert.That(capture, Does.Contain("PopCaptureViewCameras"));
		Assert.That(socket, Does.Contain("FocusArmSliceCamera(slice[0])"));
		Assert.That(socket, Does.Contain("yield return null"));
		Assert.That(capture, Does.Contain("FocusArmSliceCamera"));
		Assert.That(capture, Does.Contain("EnsureCaptureViewCamerasEnabled"));
		Assert.That(capture, Does.Contain("CaptureSlotCount"));
		Assert.That(capture, Does.Contain("EnableExactly_N_ViewCameras(want)"));
		Assert.That(capture, Does.Contain("new Vector2(0.5f, 0.5f)"));
		Assert.That(capture, Does.Not.Contain("return view._projectionMat_center"));
		Assert.That(capture, Does.Contain("povInfos"));
		Assert.That(capture, Does.Contain("ArmedViewCameraSlots"));
		Assert.That(capture, Does.Contain("HasParkedViewCameras"));
		Assert.That(capture, Does.Contain("NoteUnreachableSlot"));
		Assert.That(capture, Does.Contain("_mattes.Count >= MaxCameras"));
		Assert.That(capture, Does.Contain("LastArmedSlotCount"));
		Assert.That(capture, Does.Contain("ArmedPushCount"));
		Assert.That(socket, Does.Contain("ArmedPushCount"));
		Assert.That(socket, Does.Contain("only reached"));
		Assert.That(socket, Does.Not.Contain("return CryptomatteArmFail(\"Cryptomatte only reached"));
		Assert.That(socket, Does.Contain("static JObject CryptomatteArmResult"));
		Assert.That(socket, Does.Contain("CryptomatteWriteResult"));
		Assert.That(socket, Does.Contain("CryptomatteListIdsResult"));
		Assert.That(socket, Does.Contain("cameraParams?.Invoke()"));
		Assert.That(capture, Does.Not.Contain("FindObjectsOfType<Camera>"));
		Assert.That(socket, Does.Contain("TryPushCaptureViewCameras"));
		Assert.That(capture, Does.Contain("LastWrittenExrs"));
		Assert.That(capture, Does.Contain("WrittenExrFilesStillOnDisk"));
		Assert.That(capture, Does.Contain("SiblingCamExrs"));
		Assert.That(capture, Does.Contain("GlobCamExrs"));
		Assert.That(capture, Does.Contain("ManifestCameraCount"));
		Assert.That(socket, Does.Contain("exr_files"));
		Assert.That(socket, Does.Contain("npy_paths"));
		Assert.That(socket, Does.Contain("[\"camera_count\"]"));
		Assert.That(capture, Does.Contain("Geometry Hidden"));
		Assert.That(capture, Does.Contain(" (Instance)"));
		Assert.That(capture, Does.Contain("KnownCaptureCameraIndices"));
		Assert.That(socket, Does.Contain("KnownCaptureCameraIndices"));
		Assert.That(socket, Does.Contain("TrySplitCameraSuffix"));
		Assert.That(socket, Does.Contain("[\"ids\"]"));
		Assert.That(addon, Does.Contain("\"\" if cam_n > 1"));
		Assert.That(addon, Does.Contain("cam_ids"));
		Assert.That(capture, Does.Contain("!File.Exists(p)"));
		Assert.That(capture, Does.Not.Contain("set.Add(i);"));
		Assert.That(socket, Does.Contain("leftoverSum"));
		Assert.That(socket, Does.Contain("could not reach"));
		Assert.That(socket, Does.Contain("UnreachableViewCameras > 0"));
		Assert.That(capture, Does.Contain("PreviewMatteIndex"));
		Assert.That(capture, Does.Contain("CurrentViewCameraIndex"));
		Assert.That(capture, Does.Contain("depthCamera.nearClipPlane = near"));
		Assert.That(capture, Does.Contain("depthCamera.aspect = aspect"));
		Assert.That(capture, Does.Contain("SlotHasDepthCam"));
		Assert.That(capture, Does.Contain("view.depthCam != null"));
		Assert.That(capture, Does.Contain("LiveCaptureSlots"));
		Assert.That(capture, Does.Contain("if (mgr.GetViewCamera(i) != null) slots.Add(i)"));
		Assert.That(addon, Does.Contain("leftover is not None"));
		Assert.That(addon, Does.Contain("view_camera_indices"));
		Assert.That(addon, Does.Contain("Cryptomatte is already running"));
		Assert.That(addon, Does.Contain("duration=120.0"));
		Assert.That(addon, Does.Contain("if _panel is None"));
		Assert.That(socket, Does.Contain("No cryptomatte captured yet"));
		Assert.That(capture, Does.Contain("shader.isSupported"));
		Assert.That(capture, Does.Contain("int srcY = y * srcH / dstH"));
		string writer = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "Cryptomatte", "CryptomatteExrWriter.cs"));
		Assert.That(writer, Does.Contain("manifest does not fit in one EXR string"));
		Assert.That(writer, Does.Contain("ViewLayer.Combined.R"));
		Assert.That(capture, Does.Contain("drawnCount"));
		Assert.That(capture, Does.Contain("_beauties"));
		Assert.That(capture, Does.Contain("DrawBeauty"));
		Assert.That(socket, Does.Contain("[\"object_names\"]"));
		Assert.That(socket, Does.Contain("[\"object_hexes\"]"));
		Assert.That(socket, Does.Contain("ReadObjectManifest(onDisk[i], false)"));
		Assert.That(writer, Does.Contain("Width = decoded.Width"));
		Assert.That(addon, Does.Contain("result.get(\"object_names\")"));
		Assert.That(addon, Does.Contain("first EXR names"));
		Assert.That(addon, Does.Contain("result.get(\"warning\")"));
		Assert.That(capture, Does.Contain("ResolveDirectory"));
		Assert.That(capture, Does.Contain("!Path.IsPathRooted(directory)"));
		Assert.That(capture, Does.Contain("TemporaryPreventWireframe_onSelected"));
		Assert.That(capture, Does.Contain("allowMSAA = false"));
		Assert.That(addon, Does.Contain("set_value"));
		Assert.That(capture, Does.Contain("mesh3d._sharedMesh"));
		Assert.That(socket, Does.Contain("[\"warning\"]"));
		Assert.That(socket, Does.Contain("MaybeSetPackedCameraWarning"));
		Assert.That(capture, Does.Contain("WritePreviewPng(directory)"));
		Assert.That(capture, Does.Contain("CyclePreviewPng"));
		Assert.That(capture, Does.Contain("cryptomatte_preview_cam"));
		Assert.That(capture, Does.Contain("EnsureDiskClownPreviews"));
		Assert.That(capture, Does.Contain("PackStrategyAC6(exrPath, false)"));
		Assert.That(capture, Does.Contain("_lastPreviewPath = src"));
		Assert.That(socket, Does.Contain("spz.cmd.cryptomatte_preview"));
		Assert.That(socket, Does.Contain("CryptomattePreviewResult"));
		Assert.That(capture, Does.Contain("dir = ResolveDirectory(directory)"));
		Assert.That(capture, Does.Contain("maxSlices = 1"));
		Assert.That(capture, Does.Contain("WriteOneMatteExr"));
		Assert.That(capture, Does.Contain("PaintUndo_Scheduler"));
		Assert.That(capture, Does.Contain("RestoreBudgetPolicy.Thompson"));
		Assert.That(capture, Does.Contain("TryBeginPackJob"));
		Assert.That(capture, Does.Contain("Writing cryptomatte EXR..."));
		Assert.That(capture, Does.Contain("Capturing cryptomatte..."));
		Assert.That(capture, Does.Contain("StageMatteExr"));
		Assert.That(capture, Does.Contain("FlushStagedExr"));
		Assert.That(capture, Does.Contain("Mathf.Max(1, CapturedWidth)"));
		Assert.That(capture, Does.Contain("BeginSlicedArm"));
		Assert.That(capture, Does.Contain("!_armSliced || _armSlice == 0"));
		Assert.That(capture, Does.Contain("Listing cryptomatte object IDs..."));
		Assert.That(capture, Does.Contain("ShowStickyMsg"));
		Assert.That(capture, Does.Contain("ReportProgress"));
		Assert.That(addon, Does.Contain("CryptomatteSPZ-status"));
		Assert.That(addon, Does.Contain("CryptomatteSPZ-id"));
		Assert.That(socket, Does.Contain("Type an object name"));
		Assert.That(socket, Does.Contain("id_normalize must be uint32_to_unit or raw_float"));
		Assert.That(capture, Does.Contain("ResolveExrFile"));
		Assert.That(capture, Does.Contain("int srcY = y * srcH / dstH"));
		Assert.That(capture, Does.Not.Contain("_lastPreviewPath = null"));
		Assert.That(writer, Does.Contain("NamesInPixels"));
		Assert.That(writer, Does.Contain("ObjectManifestNames"));
		Assert.That(writer, Does.Contain("IsManifestHex"));
		Assert.That(writer, Does.Contain("requireCoverage"));
		Assert.That(socket, Does.Contain("ReadObjectAndPackC6(path, normalizeId, false"));
		Assert.That(socket, Does.Contain("EXR object cryptomatte manifest is empty"));
		Assert.That(writer, Does.Contain("ManifestNames"));
		Assert.That(socket, Does.Contain("SanitizeObjectName"));
		Assert.That(capture, Does.Contain("GetComponentInParent<SD_3D_Mesh>"));
		Assert.That(capture, Does.Contain("CleanMeshLabel"));
		Assert.That(addon, Does.Contain("No cryptomatte capture"));
		Assert.That(socket, Does.Contain("[\"hexes\"]"));
		Assert.That(socket, Does.Not.Contain("EXR was written without ViewLayer.Combined"));
		Assert.That(capture, Does.Contain("Cryptomatte beauty pass skipped"));
		Assert.That(capture, Does.Contain("NoteManifestPixelMismatch"));
		Assert.That(addon, Does.Contain("result.get(\"warning\")"));
		Assert.That(capture, Does.Contain("EXR folder must stay under Cryptomatte"));
		Assert.That(capture, Does.Contain("RenderTexture.active = prev"));
		Assert.That(capture, Does.Contain("Path.ChangeExtension(file, \".json\")"));
		Assert.That(capture, Does.Contain("raw.Length % count != 0"));
		Assert.That(capture, Does.Contain("readback size did not match"));
		Assert.That(socket, Does.Contain("hard-coverage sidecar"));
		Assert.That(socket, Does.Contain("dirTok.Type == JTokenType.String"));
		Assert.That(socket, Does.Contain("CryptomatteHash.SanitizeObjectName"));
		Assert.That(capture, Does.Contain("SkippedEmptyCameras"));
		Assert.That(capture, Does.Contain("viewCameraIndex < 0"));
		Assert.That(socket, Does.Contain("AppendCryptomatteWarning"));
		Assert.That(socket, Does.Contain("ClearLastError"));
		Assert.That(socket, Does.Contain("AppendCryptomatteWarning(result, CryptomatteCapture.LastError)"));
		Assert.That(writer, Does.Contain("string.IsNullOrEmpty(name)"));
		string depthLoop = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs"));
		int sdDepth = depthLoop.IndexOf("void OnUpdate_SD_DepthCams_render", System.StringComparison.Ordinal);
		Assert.That(sdDepth, Is.GreaterThanOrEqualTo(0));
		string sdBody = depthLoop.Substring(sdDepth, System.Math.Min(3200, depthLoop.Length - sdDepth));
		Assert.That(sdBody, Does.Contain("_Act_WillRender_viewCamDepth_ids?.Invoke(true)"));
		Assert.That(sdBody, Does.Contain("_Act_WillRender_viewCamDepth_ids?.Invoke(false)"));
		Assert.That(sdBody, Does.Contain("TryEnsureViewCameraLive"));
		Assert.That(sdBody, Does.Contain("ArmedViewCameraSlots"));
		Assert.That(sdBody, Does.Contain("NoteUnreachableSlot"));
		Assert.That(sdBody, Does.Contain("r32_linear == null || r32_contrast == null"));
		Assert.That(sdBody, Does.Contain("vcam.depthCam == null"));
		Assert.That(depthLoop, Does.Contain("if (v.depthCam != null) v.depthCam.OnUpdateParams()"));
		Assert.That(depthLoop, Does.Contain("int liveOk = 0"));
		Assert.That(depthLoop, Does.Contain("ToggleViewCamera(ix, false, doCallback: false)"));
		Assert.That(sdBody.IndexOf("r32_linear == null", System.StringComparison.Ordinal), Is.LessThan(
			sdBody.IndexOf("OnUpdate_SD_ContentDepth_Started", System.StringComparison.Ordinal)));
	}

	[Test]
	public void WrittenExr_CoCoPixelScanFindsObjectId() {
		string path = Path.Combine(Path.GetTempPath(), "spz_crypto_pixels.exr");
		float id = CryptomatteHash.BitsToFloat(CryptomatteHash.Mm3HashFloatBits("EYE_R"));
		CryptomatteExrWriter.WriteObjectMatte(
			path, 2, 2,
			new[] { id, id, id, id },
			new[] { 1f, 1f, 1f, 1f },
			new[] { "EYE_R" },
			new[] { 0f, 0f, 0f, 0f },
			new[] { 0f, 0f, 0f, 0f },
			new[] { "Paint" },
			new[] { "SET_1" });
		var read = CryptomatteExrWriter.ReadObjectManifest(path, true);
		Assert.That(read.PixelsDecoded, Is.True);
		Assert.That(read.NameCount, Is.EqualTo(1));
		Assert.That(read.FirstName, Is.EqualTo("EYE_R"));
		Assert.That(read.FirstHex, Is.EqualTo("f8dd0af3"));
		Assert.That(read.IdsFoundInPixels, Is.EqualTo(1));
		Assert.That(read.UniqueIdCount, Is.EqualTo(1));
		Assert.That(read.LeftoverIdCount, Is.EqualTo(0));
		Assert.That(read.NamesInPixels, Is.EquivalentTo(new[] { "EYE_R" }));
		Assert.That(read.ManifestNames, Is.EquivalentTo(new[] { "EYE_R" }));
		Assert.That(CryptomatteExrWriter.ObjectManifestNames(read), Is.EquivalentTo(new[] { "EYE_R" }));
		Assert.That(read.ManifestHexes[0], Is.EqualTo(CryptomatteHash.IdToHex(CryptomatteHash.Mm3HashFloatBits("EYE_R"))));
		Assert.That(read.HasCombined, Is.True);
		Assert.That(read.RankCount, Is.EqualTo(3));
		string side = File.ReadAllText(Path.ChangeExtension(path, ".json"));
		Assert.That(side, Does.Contain("\"coverage\":\"hard\""));
		var rawPack = CryptomatteExrWriter.PackStrategyAC6(path, false);
		Assert.That(rawPack.Channels, Is.EqualTo(6));
		Assert.That(rawPack.Height, Is.EqualTo(2));
		Assert.That(rawPack.Width, Is.EqualTo(2));
		Assert.That(rawPack.Chw.Length, Is.EqualTo(24));
		Assert.That(rawPack.Cov0Sum, Is.EqualTo(4f));
		Assert.That(rawPack.Chw[0], Is.EqualTo(id));
		Assert.That(rawPack.Chw[8], Is.EqualTo(0f));
		Assert.That(rawPack.Chw[12], Is.EqualTo(0f));
		Assert.That(rawPack.Chw[16], Is.EqualTo(0f));
		Assert.That(rawPack.Chw[20], Is.EqualTo(0f));
		CryptomatteExrWriter.ManifestRead packedRead;
		CryptomatteExrWriter.CryptoC6 once;
		CryptomatteExrWriter.ReadObjectAndPackC6(path, true, out packedRead, out once);
		Assert.That(packedRead.IdsFoundInPixels, Is.EqualTo(1));
		Assert.That(once.Channels, Is.EqualTo(6));
		Assert.That(once.Chw[0], Is.GreaterThan(0f).And.LessThan(1f));
		var unitPack = CryptomatteExrWriter.PackStrategyAC6(path, true);
		Assert.That(unitPack.Chw[0], Is.GreaterThan(0f).And.LessThan(1f));
		string npy = CryptomatteExrWriter.NpyPathBesideExr(path, "crypto_pack_c6");
		CryptomatteExrWriter.WriteNpyCHW(npy, unitPack.Chw, unitPack.Channels, unitPack.Height, unitPack.Width);
		byte[] npyBytes = File.ReadAllBytes(npy);
		Assert.That(npyBytes[0], Is.EqualTo(0x93));
		Assert.That(System.Text.Encoding.ASCII.GetString(npyBytes, 1, 5), Is.EqualTo("NUMPY"));
		Assert.That(npyBytes.Length, Is.GreaterThan(24 * 4));
		var npyRound = CryptomatteExrWriter.ReadNpyCHW(npy);
		Assert.That(npyRound.Channels, Is.EqualTo(6));
		Assert.That(npyRound.Height, Is.EqualTo(2));
		Assert.That(npyRound.Width, Is.EqualTo(2));
		Assert.That(npyRound.Chw.Length, Is.EqualTo(24));
		Assert.That(npyRound.Cov0Sum, Is.EqualTo(unitPack.Cov0Sum).Within(0.001f));
		string socket = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs"));
		Assert.That(socket, Does.Contain("Strategy A pack was not C=6"));
		Assert.That(socket, Does.Contain("ReadObjectAndPackC6(file, normalizeId, false"));
		Assert.That(socket, Does.Contain("skipped a camera EXR"));
		Assert.That(socket, Does.Contain("C=6 npy did not round-trip"));
		Assert.That(socket, Does.Contain("L is locked to 3"));
		Assert.That(socket, Does.Contain("must be true or false"));
		string captureSrc = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "Cryptomatte", "CryptomatteCapture.cs"));
		Assert.That(captureSrc, Does.Contain("EnsureInsideCryptomatteRoot"));
		string addon = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "StreamingAssets", "Addons", "CryptomatteSPZ", "__init__.py"));
		Assert.That(addon, Does.Not.Contain("C=6 npy pack stays in Comfy"));
	}

	[Test]
	public void PreviewId_UsesTheSameSingleCameraTokenAsCapture() {
		Assert.That(CryptomatteCapture.ManifestCameraToken(null), Is.Null);
		Assert.That(CryptomatteCapture.ManifestCameraToken(0), Is.Null);
		Assert.That(CryptomatteCapture.ManifestCameraToken(2), Is.Null);
	}

	[Test]
	public void ResolveDirectory_PutsRelativeFoldersUnderPersistentCryptomatte() {
		string empty = CryptomatteCapture.ResolveDirectory("  ");
		Assert.That(Path.IsPathRooted(empty), Is.True);
		Assert.That(empty, Does.Contain("Cryptomatte"));
		string rel = CryptomatteCapture.ResolveDirectory("shots");
		Assert.That(rel, Does.Contain("Cryptomatte"));
		Assert.That(rel, Does.Contain("shots"));
		Assert.That(CryptomatteCapture.ResolveDirectory("\"shots\""), Does.Contain("shots"));
		Assert.That(() => CryptomatteCapture.ResolveDirectory(".."), Throws.TypeOf<System.InvalidOperationException>());
		Assert.That(() => CryptomatteCapture.ResolveExrFile("..\\out.exr"), Throws.TypeOf<System.InvalidOperationException>());
	}

	[Test]
	public void ResolveExrFiles_GlobsSiblingCamExrsFromOneCamPath() {
		string dir = Path.Combine(Path.GetTempPath(), "spz_crypto_glob_cams");
		Directory.CreateDirectory(dir);
		string cam0 = Path.Combine(dir, "cryptomatte_cam0.exr");
		string cam2 = Path.Combine(dir, "cryptomatte_cam2.exr");
		File.WriteAllText(cam0, "x");
		File.WriteAllText(cam2, "x");
		string[] files = CryptomatteCapture.ResolveExrFiles(cam0);
		Assert.That(files.Length, Is.EqualTo(2));
		Assert.That(CryptomatteCapture.ViewCameraIndexFromExrPath(files[0]), Is.EqualTo(0));
		Assert.That(CryptomatteCapture.ViewCameraIndexFromExrPath(files[1]), Is.EqualTo(2));
	}

	[Test]
	public void ManifestNames_ComeFromHeaderJsonEvenIfSomeAreOffscreen() {
		string path = Path.Combine(Path.GetTempPath(), "spz_crypto_firsthex.exr");
		float eye = CryptomatteHash.BitsToFloat(CryptomatteHash.Mm3HashFloatBits("EYE_R"));
		CryptomatteExrWriter.WriteObjectMatte(
			path, 1, 1,
			new[] { eye },
			new[] { 1f },
			new[] { "HIDDEN", "EYE_R" },
			new[] { 0f },
			new[] { 0f },
			new[] { "Paint" },
			new[] { "SET_1" });
		var read = CryptomatteExrWriter.ReadObjectManifest(path, true);
		Assert.That(read.FirstName, Is.EqualTo("HIDDEN"));
		Assert.That(read.FirstHex, Is.EqualTo(CryptomatteHash.IdToHex(CryptomatteHash.Mm3HashFloatBits("HIDDEN"))));
		Assert.That(read.ManifestNames, Is.EquivalentTo(new[] { "HIDDEN", "EYE_R" }));
		Assert.That(CryptomatteExrWriter.ObjectManifestNames(read), Is.EquivalentTo(new[] { "HIDDEN", "EYE_R" }));
		Assert.That(read.NamesInPixels, Is.EquivalentTo(new[] { "EYE_R" }));
	}
}
