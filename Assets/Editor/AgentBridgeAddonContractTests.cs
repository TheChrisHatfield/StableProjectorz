using System.IO;
using NUnit.Framework;

/// <summary>
/// Agent bridge is add-on gated (SpzMcpSPZ / "SPZ MCP"): host listens only when enabled + Listen,
/// settings flow through spz.cmd.agent_bridge_*, StaticEvents exposes introspection for tools.
/// </summary>
public sealed class AgentBridgeAddonContractTests {

	static string RepoPath(params string[] parts) {
		string path = Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts));
		return Path.GetFullPath(path);
	}

	[Test]
	public void StaticEvents_HasIntrospectionAndTryInvokeDynamic() {
		string path = RepoPath("Assets", "_gm", "_Core", "Logic", "Callbacks + Events", "StaticEvents.cs");
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("public static List<string> GetRegisteredIds()"));
		Assert.That(src, Does.Contain("public static Type[] GetParameterTypes(string id)"));
		Assert.That(src, Does.Contain("public static bool TryInvokeDynamic(string id, object[] args, out string error)"));
	}

	[Test]
	public void Bridge_GatesOnAddonAndListen_NotSpzConfig() {
		string path = RepoPath("Assets", "_gm", "Features", "AgentBridge", "SPZ_Agent_Bridge.cs");
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("SpzMcpSPZ"));
		Assert.That(src, Does.Contain("IsAddonEnabledStatic"));
		Assert.That(src, Does.Contain("OnAddonEnabledStateChanged"));
		Assert.That(src, Does.Contain("ApplySettings"));
		Assert.That(src, Does.Contain("SyncListeningState"));
		Assert.That(src, Does.Not.Contain("--agent-bridge"),
			"Primary control must be the add-on, not spz.config flags.");
		Assert.That(src, Does.Contain("IPAddress.Loopback"));
	}

	[Test]
	public void SocketServer_ExposesAgentBridgeSettingsCommands() {
		string path = RepoPath("Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("spz.cmd.agent_bridge_get_status"));
		Assert.That(src, Does.Contain("spz.cmd.agent_bridge_apply_settings"));
		Assert.That(src, Does.Contain("TryExecuteAgentBridgeCommand"));
		Assert.That(src, Does.Contain("bridge.ApplySettings"));
		string bridgePath = RepoPath("Assets", "_gm", "Features", "AgentBridge", "SPZ_Agent_Bridge.cs");
		string bridgeSrc = File.ReadAllText(bridgePath);
		Assert.That(bridgeSrc, Does.Contain("Enable it in Add-on Manager first."));
	}

	[Test]
	public void LiteAddon_ExistsWithPanelControls() {
		string addonJson = RepoPath("Assets", "StreamingAssets", "Addons", "SpzMcpSPZ", "addon.json");
		string initPy = RepoPath("Assets", "StreamingAssets", "Addons", "SpzMcpSPZ", "__init__.py");
		Assert.That(File.Exists(addonJson), Is.True, addonJson);
		Assert.That(File.Exists(initPy), Is.True, initPy);
		string json = File.ReadAllText(addonJson);
		Assert.That(json, Does.Contain("\"displayName\": \"SPZ MCP\""));
		Assert.That(json, Does.Contain("\"author\": \"StableProjectorz, RedDwarf\""));
		string py = File.ReadAllText(initPy);
		Assert.That(py, Does.Contain("ADDON_ID = \"SpzMcpSPZ\""));
		Assert.That(py, Does.Contain("ADDON_TITLE = \"SPZ MCP\""));
		Assert.That(py, Does.Contain("agent_bridge.get_status"));
		Assert.That(py, Does.Contain("agent_bridge.apply_settings"));
		Assert.That(py, Does.Contain("Enable Listen"));
		Assert.That(py, Does.Contain("Apply Settings"));
	}

	[Test]
	public void Tools_UseStaticEventsIntrospection() {
		string path = RepoPath("Assets", "_gm", "Features", "AgentBridge", "SPZ_Agent_Tools.cs");
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("StaticEvents.GetRegisteredIds()"));
		Assert.That(src, Does.Contain("StaticEvents.TryInvokeDynamic"));
		Assert.That(src, Does.Contain("\"describe\""));
	}

	[Test]
	public void Tools_ExposeExpandedSdControlSurface() {
		string path = RepoPath("Assets", "_gm", "Features", "AgentBridge", "SPZ_Agent_Tools.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("\"get_sd_gen_settings\""));
		Assert.That(src, Does.Contain("\"set_sd_gen_settings\""));
		Assert.That(src, Does.Contain("\"list_sd_options\""));
		Assert.That(src, Does.Contain("\"set_controlnet_unit\""));
		Assert.That(src, Does.Contain("what_to_send"));
		Assert.That(src, Does.Contain("TrySetWhatImageToSend"));
		Assert.That(src, Does.Contain("\"generate\""));
		Assert.That(src, Does.Contain("ConfirmGenerateStarted_crtn"));
		Assert.That(src, Does.Contain("aborted before the request was sent"));
		Assert.That(src, Does.Contain("sawBusy"));
		Assert.That(src, Does.Contain("never entered prep"));
		Assert.That(src, Does.Contain("prepare_flux_klein_test"));
		Assert.That(src, Does.Contain("klein_customfile_preferred"));
		Assert.That(src, Does.Contain("klein_contentcam_armed"));
		Assert.That(src, Does.Contain("DenyWithMessage_ifCantGenerate"));
		Assert.That(src, Does.Contain("does not match checkpoint"));
		Assert.That(src, Does.Contain("CustomFile but no image is loaded"));
		Assert.That(File.ReadAllText(RepoPath(
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs")),
			Does.Contain("invalid width/height"));
		Assert.That(src, Does.Contain("positive_prompt"));
		Assert.That(src, Does.Contain("TrySelectVAEByName"));
		Assert.That(File.ReadAllText(RepoPath(
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Neural_Models.cs")),
			Does.Contain("TrySelectModelByName"));
		Assert.That(File.ReadAllText(RepoPath(
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Neural_Models.cs")),
			Does.Contain("TryHealFamilyMismatchedModels"));
		Assert.That(File.ReadAllText(RepoPath(
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Samplers.cs")),
			Does.Contain("TrySelectSamplerByName"));
		Assert.That(File.ReadAllText(RepoPath(
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_VAE.cs")),
			Does.Contain("TrySelectVAEByName"));
	}

	[Test]
	public void Tools_ExposeFullAutonomySpzCmdSurface() {
		string tools = File.ReadAllText(RepoPath("Assets", "_gm", "Features", "AgentBridge", "SPZ_Agent_Tools.cs"));
		Assert.That(tools, Does.Contain("\"list_spz_commands\""));
		Assert.That(tools, Does.Contain("\"spz_cmd\""));
		Assert.That(tools, Does.Contain("\"get_generation_status\""));
		Assert.That(tools, Does.Contain("\"stop_generation\""));
		Assert.That(tools, Does.Contain("\"focus_camera\""));
		Assert.That(tools, Does.Contain("ProcessRequestDirect"));
		Assert.That(tools, Does.Contain("DefersResponseUntilCryptomattePackIdle"));
		Assert.That(tools, Does.Contain("BeginCryptomattePackPublish"));
		Assert.That(tools, Does.Contain("\"prepare_cryptomatte_pipeline\""));
		Assert.That(tools, Does.Contain("\"get_cryptomatte_pipeline\""));
		Assert.That(tools, Does.Contain("BuildCryptomattePipelineReport"));
		Assert.That(tools, Does.Contain("timeoutMs: 360000"));
		string bridge = File.ReadAllText(RepoPath("Assets", "_gm", "Features", "AgentBridge", "SPZ_Agent_Bridge.cs"));
		Assert.That(bridge, Does.Contain("waitTool.desc.timeoutMs"));
		string proto = File.ReadAllText(RepoPath("Assets", "_gm", "Features", "AgentBridge", "SPZ_Agent_Protocol.cs"));
		Assert.That(proto, Does.Contain("PROTOCOL_VERSION = 3"));
		string socket = File.ReadAllText(RepoPath("Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs"));
		Assert.That(socket, Does.Contain("public JObject ProcessRequestDirect"));
		Assert.That(socket, Does.Contain("ProcessRequestDirect cannot wait for Arm/Write slices"));
	}

	[Test]
	public void Tools_ExposePaintPaletteLayerStrokeSurface() {
		string tools = File.ReadAllText(RepoPath("Assets", "_gm", "Features", "AgentBridge", "SPZ_Agent_Tools.cs"));
		Assert.That(tools, Does.Contain("\"get_brush_settings\""));
		Assert.That(tools, Does.Contain("\"list_brushes\""));
		Assert.That(tools, Does.Contain("\"set_brush\""));
		Assert.That(tools, Does.Contain("\"get_paint_layers\""));
		Assert.That(tools, Does.Contain("\"manage_paint_layer\""));
		Assert.That(tools, Does.Contain("\"get_palette\""));
		Assert.That(tools, Does.Contain("\"list_palettes\""));
		Assert.That(tools, Does.Contain("\"load_palette\""));
		Assert.That(tools, Does.Contain("\"set_swatch\""));
		Assert.That(tools, Does.Contain("\"paint_stroke\""));
		Assert.That(tools, Does.Contain("Tool_PaintStroke"));
		Assert.That(tools, Does.Contain("spz.cmd.paint_viewport_stroke"));

		string socket = File.ReadAllText(RepoPath("Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs"));
		Assert.That(socket, Does.Contain("[\"addon_rpc_version\"] = \"1.19\""));
		Assert.That(socket, Does.Contain("spz.cmd.list_brushes"));
		Assert.That(socket, Does.Contain("spz.cmd.set_brush_color"));
		Assert.That(socket, Does.Contain("spz.cmd.set_brush_stamp_name"));
		Assert.That(socket, Does.Contain("spz.cmd.add_paint_layer"));
		Assert.That(socket, Does.Contain("spz.cmd.get_palette"));
		Assert.That(socket, Does.Contain("spz.cmd.apply_swatch_to_brush"));
		Assert.That(socket, Does.Contain("spz.cmd.paint_viewport_stroke"));

		string fast = File.ReadAllText(RepoPath("Assets", "_gm", "Features", "AddonSystem", "FastPath_API.cs"));
		Assert.That(fast, Does.Contain("PaintViewportStroke"));
		Assert.That(fast, Does.Contain("PopulateBrushCatalog"));
		Assert.That(fast, Does.Contain("PopulatePalette"));
		Assert.That(fast, Does.Contain("AddPaintLayer"));

		string painter = File.ReadAllText(RepoPath("Assets", "_gm", "Features", "Paint", "MaskPainter.cs"));
		Assert.That(painter, Does.Contain("TryApiPaintStroke"));
		Assert.That(painter, Does.Contain("_apiStrokeActive"));
	}

	[Test]
	public void Klein_CoOptsControlNetImageAsImg2ImgInit() {
		string list = File.ReadAllText(RepoPath(
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs"));
		Assert.That(list, Does.Contain("TryGetDisposableKleinImg2ImgInit"));
		Assert.That(list, Does.Contain("HasKleinImg2ImgInitSource"));
		Assert.That(list, Does.Contain("TryPeekKleinImg2ImgInitSource"));
		Assert.That(list, Does.Contain("leftover ContentCam/CustomFile"));
		Assert.That(list, Does.Contain("SD_KleinStructureChannel"));
		string hub = File.ReadAllText(RepoPath(
			"Assets", "_gm", "Features", "StableDiffusion", "StableDiffusion_Hub.cs"));
		Assert.That(hub, Does.Contain("HasKleinImg2ImgInitSource()"));
		Assert.That(hub, Does.Contain("SD_KleinStructureChannel.CanCaptureMeshDepth()"));
		Assert.That(hub, Does.Contain("!isMakingBackgrounds"));
		string agent = File.ReadAllText(RepoPath(
			"Assets", "_gm", "Features", "AgentBridge", "SPZ_Agent_Tools.cs"));
		Assert.That(agent, Does.Contain("SD_KleinStructureChannel.HasMeshDepthRt()"));
		Assert.That(agent, Does.Contain("klein_structure_ready"));
		Assert.That(agent, Does.Contain("klein_refcontrol_lora"));
		Assert.That(agent, Does.Contain("&& SD_KleinStructureChannel.HasMeshDepthRt()"));
		Assert.That(agent, Does.Contain("klein_vae_ok"));
		Assert.That(agent, Does.Contain("klein_customfile_loaded"));
		Assert.That(agent, Does.Contain("TryGetDisposableLoadedCustomFileBitmap"));
		string payload = File.ReadAllText(RepoPath(
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs"));
		Assert.That(payload, Does.Contain("TryPeekKleinImg2ImgInitSource"));
		Assert.That(payload, Does.Contain("TryAttachMeshDepthStructure"));
		Assert.That(payload, Does.Contain("Klein img2img init from ControlNet"));
		Assert.That(payload, Does.Contain("do not TryGet again"));
		Assert.That(payload, Does.Contain("!forceFullWhiteMask"));
		Assert.That(payload, Does.Contain("cameras/mask painter/workflow not ready"));
		Assert.That(payload, Does.Contain("PrepareImg2ImgEncodePair"));
		Assert.That(payload, Does.Contain("payloadW"));
		Assert.That(payload, Does.Contain("SD input panel not ready"));
		string texTools = File.ReadAllText(RepoPath(
			"Assets", "_gm", "Features", "TextureTools", "TextureTools_SPZ.cs"));
		Assert.That(texTools, Does.Contain("PrepareImg2ImgEncodePair"));
		Assert.That(texTools, Does.Contain("FitTexture2D_CropAndResize_KeepSrc"));
		Assert.That(texTools, Does.Contain("ResizeTexture2D_Exact_KeepSrc"));
		Assert.That(texTools, Does.Contain("TextureFormat.RGBA32"));
		Assert.That(texTools, Does.Contain("ReadPixels"));
		string genReq = File.ReadAllText(RepoPath(
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs"));
		Assert.That(genReq, Does.Contain("img2img aborted: missing init image"));
		string imgs = File.ReadAllText(RepoPath(
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_ImagesDisplay.cs"));
		Assert.That(imgs, Does.Contain("HasValidKleinImg2ImgInit"));
		Assert.That(imgs, Does.Contain("Agent/MCP / restore path"));
		Assert.That(imgs, Does.Contain("EncodeToPNG / TextureToBase64 need a CPU-readable"));
		string unit = File.ReadAllText(RepoPath(
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs"));
		Assert.That(unit, Does.Contain("isActivated"));
		Assert.That(unit, Does.Contain("is_currModel_none"));
		Assert.That(unit, Does.Contain("TryGetDisposableKleinImg2ImgInit"));
		Assert.That(unit, Does.Contain("Bail out before allocating disposable bitmaps"));
		Assert.That(unit, Does.Contain("CustomFile copies are not stored on intermediates"));
		Assert.That(list, Does.Contain("if (unit == null || !unit.isActivated || !unit.IsCryptomatteWhatToSend()) continue"));
	}

	[Test]
	public void StaticEvents_TryInvokeDynamic_RuntimeReportsUnknownId() {
		Assert.That(spz.StaticEvents.TryInvokeDynamic("__agent_bridge_missing_event__", null, out string error), Is.False);
		Assert.That(error, Does.Contain("not registered"));
	}
}
