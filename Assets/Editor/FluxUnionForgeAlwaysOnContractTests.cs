using System;
using System.IO;
using NUnit.Framework;
using spz;

/// <summary>
/// FLUX.1 Union-Pro Gen Art uses the same Forge alwayson ControlNet path as SDXL Union:
/// baked Depth image, module None, type_filter Depth. Not a separate ComfyUI server.
/// </summary>
public sealed class FluxUnionForgeAlwaysOnContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Helper_SendsForgeAlwaysOn_NotComfyFluxUnion() {
		string helper = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs");
		Assert.That(helper, Does.Contain("Send_GenerateRequest"));
		Assert.That(helper, Does.Not.Contain("FluxUnionComfyGenArt"));
		Assert.That(helper, Does.Not.Contain("CryptomatteComfyApply.CoGenerate"));
		Assert.That(helper, Does.Not.Contain("Comfy FLUX Union"));
	}

	[Test]
	public void FluxUnion_WireMatchesSdxlBakedDepth() {
		var flux = ControlNetForgeWire.Resolve(new ControlNetForgeWire.WireRequest {
			checkpointName = "flux1-dev-fp8.safetensors",
			controlNetModelName = "FLUX.1-dev-ControlNet-Union-Pro.safetensors",
			whatToSend = WhatImageToSend_CTRLNET.Depth,
			uiPreprocessorModule = "depth_midas",
		});
		var sdxl = ControlNetForgeWire.Resolve(new ControlNetForgeWire.WireRequest {
			checkpointName = "juggernautXL_ragnarokBy.safetensors",
			controlNetModelName = "controlnet_sdxl_union_promax",
			whatToSend = WhatImageToSend_CTRLNET.Depth,
			uiPreprocessorModule = "depth_midas",
		});
		Assert.That(flux.family, Is.EqualTo(ControlNetForgeWire.WireFamily.UnionMultimode));
		Assert.That(sdxl.family, Is.EqualTo(ControlNetForgeWire.WireFamily.UnionMultimode));
		Assert.That(flux.module, Is.EqualTo(sdxl.module));
		Assert.That(flux.typeFilter, Is.EqualTo(sdxl.typeFilter));
		Assert.That(flux.typeFilter, Is.EqualTo("Depth"));
		Assert.That(flux.module, Is.EqualTo("None"));
	}

	[Test]
	public void UnitArgs_IncludeEnabledAndTypeFilter() {
		string unit = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs");
		Assert.That(unit, Does.Contain("type_filter = wire.typeFilter"));
		Assert.That(unit, Does.Contain("enabled = true,"));
		Assert.That(unit, Does.Contain("keepFluxDepthControl"));
		Assert.That(unit, Does.Contain("low_vram = _lowVRAM_toggle.isOn || keepFluxDepthControl"));
		Assert.That(unit, Does.Contain("IsFlux1AlwaysOnCandidate(cnModel)"));
		Assert.That(unit, Does.Contain("IsAnimaLlLiteAlwaysOnCandidate(cnModel)"));
		Assert.That(unit, Does.Contain("ignoreDepthOrNormals"));
	}

	[Test]
	public void Flux1_ArmUnionDepthOnGenerate_NotPerFrameGate() {
		string list = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs");
		Assert.That(list, Does.Contain("TryEnsureFlux1UnionDepthUnitArmed"));
		Assert.That(list, Does.Contain("TryEnsureFlux2FunUnionDepthUnitArmed"));
		Assert.That(list, Does.Contain("TryEnsureAnimaLlLiteDepthUnitArmed"));
		Assert.That(list, Does.Contain("ControlNetArchitectureRouter.IsFlux1AlwaysOnCandidate"));
		Assert.That(list, Does.Contain("FindPreferredFlux1UnionModelIndex"));
		Assert.That(list, Does.Contain("FirstNonCryptomatteUnit"));
		Assert.That(list, Does.Contain("u.IsCryptomatteWhatToSend()) continue"));
		Assert.That(list, Does.Contain("TryHealFamilyMismatchedModels();"));
		int heal = list.IndexOf("TryHealFamilyMismatchedModels();");
		int arm = list.IndexOf("TryEnsureFlux1UnionDepthUnitArmed();");
		Assert.That(arm, Is.GreaterThan(heal));
		string hub = Read("Assets", "_gm", "Features", "StableDiffusion", "StableDiffusion_Hub.cs");
		Assert.That(hub, Does.Contain("TryEnsureFlux1UnionDepthUnitArmed"));
		int gen = hub.IndexOf("void OnGenerateButton");
		int deny = hub.IndexOf("DenyWithMessage_ifCantGenerate", gen);
		int armHub = hub.IndexOf("TryEnsureFlux1UnionDepthUnitArmed", gen);
		Assert.That(armHub, Is.GreaterThan(gen));
		Assert.That(armHub, Is.LessThan(deny));
		int gateAt = hub.IndexOf("bool has_Depth_or_Norm_or_RefOnly()");
		int gateEnd = hub.IndexOf("public void Generate(", gateAt);
		string gate = hub.Substring(gateAt, gateEnd - gateAt);
		Assert.That(gate, Does.Not.Contain("TryEnsureFlux1UnionDepthUnitArmed"));
		Assert.That(gate, Does.Not.Contain("TryHealFamilyMismatchedModels"));
		Assert.That(gate, Does.Contain("CheckpointLooksInstantXControlNetHost"));
		Assert.That(gate, Does.Contain("HasFlux1AlwaysOnCandidate"));
		Assert.That(gate, Does.Contain("HasFlux2FunAlwaysOnCandidate"));
		Assert.That(gate, Does.Contain("HasAnimaLlLiteAlwaysOnCandidate"));
		Assert.That(list, Does.Contain("HasFlux1AlwaysOnCandidate"));
	}

	[Test]
	public void Flux1_EmptyAlwaysOn_FailsClosedNotUnconstrained() {
		string maker = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs");
		Assert.That(maker, Does.Contain("forgeControlNetAttachFailed"));
		Assert.That(maker, Does.Contain("CheckpointLooksAnima"));
		Assert.That(maker, Does.Contain("Gen Art aborted: ControlNet did not attach"));
		int img2 = maker.IndexOf("Create_img2img_payload");
		int failImg = maker.IndexOf("forgeControlNetAttachFailed = true", img2);
		string img2fail = maker.Substring(failImg, 280);
		Assert.That(img2fail, Does.Not.Contain("ignoreDepthOrNormals"));
		string helper = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs");
		Assert.That(helper, Does.Contain("forgeControlNetAttachFailed"));
		Assert.That(helper, Does.Contain("DiscardFailedGeneration"));
		Assert.That(helper, Does.Contain("JsonLooksLikeCudaOom"));
		Assert.That(helper, Does.Contain("TruncateStatusPayload"));
		Assert.That(helper, Does.Contain("LooksLikeFailedForgeImagePayload"));
		Assert.That(helper, Does.Contain("generation returned an empty result"));
		Assert.That(helper, Does.Contain("AbortFailedPrep"));
		Assert.That(helper, Does.Contain("LooksLikeFailedForgeImagePayload(progressResponse.current_image)"));
		string payload = Read("Assets", "_gm", "Features", "StableDiffusion", "Serialization", "SD_JSON_Payloads.cs");
		Assert.That(payload, Does.Contain("forgeControlNetAttachFailed"));
		Assert.That(payload, Does.Contain("public string error;"));
	}

	[Test]
	public void Flux1_GenArtStaysTxt2img_NotClayImg2Img() {
		string hub = Read("Assets", "_gm", "Features", "StableDiffusion", "StableDiffusion_Hub.cs");
		Assert.That(hub, Does.Contain("bool flux1GenArt = !isMakingBackgrounds"));
		Assert.That(hub, Does.Contain("colorInpaintFeedsNetwork"));
		Assert.That(hub, Does.Contain("WorkflowRibbon_CurrMode.Inpaint_Color"));
		Assert.That(hub, Does.Contain("&& !colorInpaintFeedsNetwork"));
		Assert.That(hub, Does.Contain("do_img2Img = false"));
		Assert.That(hub, Does.Contain("orange silhouette"));
		string unit = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs");
		Assert.That(unit, Does.Contain("ContentCam reconstructs the clay"));
		Assert.That(unit, Does.Contain("getDisposableTexture_toSend(intermediates, whatToSend)"));
		Assert.That(SD_OptionsPacket.CheckpointLooksFlux1Kontext("flux1-dev-kontext_fp8_scaled"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksFlux1Kontext("flux1-dev-fp8"), Is.False);
		Assert.That(SD_OptionsPacket.CheckpointLooksInstantXControlNetHost("flux1-dev-kontext_fp8_scaled"), Is.True);
		var stitch = new System.Collections.Generic.Dictionary<string, AlwaysOn_Value>();
		SD_KleinStructureChannel.EnsureOffUnlessAttached(stitch);
		Assert.That(stitch.ContainsKey(SD_KleinStructureChannel.AlwaysOnScriptName), Is.True);
		var off = (ImageStitch_AlwaysOnArgs)stitch[SD_KleinStructureChannel.AlwaysOnScriptName];
		Assert.That(off.args[0], Is.EqualTo(false));
		SD_KleinStructureChannel.EnsureOffUnlessAttached(stitch);
		Assert.That(stitch.Count, Is.EqualTo(1));
		string maker = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs");
		Assert.That(maker, Does.Contain("EnsureOffUnlessAttached"));
		Assert.That(maker, Does.Not.Contain("!kleinGenArt && SD_OptionsPacket.CheckpointLooksFlux1Kontext"));
		string skybox = Read("Assets", "_gm", "Features", "Skybox + Background", "HDR_PanoSkybox_MGR.cs");
		Assert.That(skybox, Does.Contain("EnsureOffUnlessAttached"));
		Assert.That(maker, Does.Contain("ApplyFlux1ForgeSamplingGuards"));
		Assert.That(maker, Does.Not.Contain("payload == null || isMakingBackgrounds"));
		Assert.That(skybox, Does.Contain("TryUseFlowFamilySampler"));
		Assert.That(maker, Does.Contain("TryClampFlux1ForgeSampling"));
		Assert.That(maker, Does.Contain("TryUseFlowFamilySampler"));
		string dpm = "DPM++ 2M";
		string automatic = "automatic";
		Assert.That(SD_OptionsPacket.TryUseFlowFamilySampler("flux1-dev-fp8.safetensors", ref dpm, ref automatic), Is.True);
		Assert.That(dpm, Is.EqualTo("Euler"));
		Assert.That(automatic, Is.EqualTo("Simple"));
		string euler = "Euler";
		string autoSched = "automatic";
		Assert.That(SD_OptionsPacket.TryUseFlowFamilySampler("flux1-dev-fp8.safetensors", ref euler, ref autoSched), Is.False);
		Assert.That(euler, Is.EqualTo("Euler"));
		string xlSampler = "DPM++ 2M";
		string xlSched = "automatic";
		Assert.That(SD_OptionsPacket.TryUseFlowFamilySampler("juggernautXL_ragnarokBy", ref xlSampler, ref xlSched), Is.False);
		Assert.That(xlSampler, Is.EqualTo("DPM++ 2M"));
		string qwenSampler = "DPM++ 2M";
		string qwenSched = "automatic";
		Assert.That(SD_OptionsPacket.TryUseFlowFamilySampler("qwen-image-fp8.safetensors", ref qwenSampler, ref qwenSched), Is.True);
		Assert.That(qwenSampler, Is.EqualTo("Euler"));
		int qwenSteps = 20;
		float qwenCfg = 3.5f;
		Assert.That(SD_OptionsPacket.TryClampTurboDitForgeSampling("qwen-image-fp8.safetensors", ref qwenSteps, ref qwenCfg), Is.True);
		Assert.That(qwenSteps, Is.EqualTo(8));
		Assert.That(qwenCfg, Is.EqualTo(1f));
		int zSteps = 20;
		float zCfg = 4f;
		Assert.That(SD_OptionsPacket.TryClampTurboDitForgeSampling("z-image-turbo.safetensors", ref zSteps, ref zCfg), Is.True);
		Assert.That(zSteps, Is.EqualTo(9));
		Assert.That(zCfg, Is.EqualTo(1f));
		Assert.That(maker, Does.Contain("TryClampTurboDitForgeSampling"));
		Assert.That(skybox, Does.Contain("TryClampTurboDitForgeSampling"));
		string kreaSampler = "DPM++ 2M";
		string kreaSched = "automatic";
		Assert.That(SD_OptionsPacket.TryUseFlowFamilySampler("krea2_turbo_fp8_scaled", ref kreaSampler, ref kreaSched), Is.True);
		Assert.That(kreaSampler, Is.EqualTo("Euler"));
		string kleinSampler = "DPM++ 2M";
		string kleinSched = "Karras";
		Assert.That(SD_OptionsPacket.TryUseFlowFamilySampler("flux-2-klein-4b", ref kleinSampler, ref kleinSched), Is.True);
		Assert.That(kleinSched, Is.EqualTo("Simple"));
		Assert.That(maker, Does.Contain("TryClampFlux2ForgeSampling"));
		Assert.That(maker, Does.Contain("skipSoftInpaintFlux1"));
		Assert.That(maker, Does.Contain("CheckpointLooksAnima"));
		string opts = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Options_Fetcher.cs");
		Assert.That(opts, Does.Contain("CheckpointLooksFlux1Schnell"));
		int steps = 30;
		float cfg = 7.5f;
		Assert.That(SD_OptionsPacket.TryClampFlux1ForgeSampling("flux1-schnell-fp8.safetensors", ref steps, ref cfg), Is.True);
		Assert.That(steps, Is.EqualTo(8));
		Assert.That(cfg, Is.EqualTo(1f));
		int devSteps = 20;
		float devCfg = 7.5f;
		Assert.That(SD_OptionsPacket.TryClampFlux1ForgeSampling("flux1-dev-fp8.safetensors", ref devSteps, ref devCfg), Is.True);
		Assert.That(devSteps, Is.EqualTo(20));
		Assert.That(devCfg, Is.EqualTo(1f));
		int okSteps = 20;
		float okCfg = 1f;
		Assert.That(SD_OptionsPacket.TryClampFlux1ForgeSampling("flux1-dev-fp8.safetensors", ref okSteps, ref okCfg), Is.False);
		int kontextSteps = 20;
		float kontextCfg = 3.5f;
		Assert.That(SD_OptionsPacket.TryClampFlux1ForgeSampling("flux1-dev-kontext_fp8_scaled", ref kontextSteps, ref kontextCfg), Is.True);
		Assert.That(kontextCfg, Is.EqualTo(1f));
		int f2Steps = 20;
		float f2Cfg = 7.5f;
		Assert.That(SD_OptionsPacket.TryClampFlux2ForgeSampling("FLUX.2-dev.safetensors", ref f2Steps, ref f2Cfg), Is.True);
		Assert.That(f2Steps, Is.EqualTo(20));
		Assert.That(f2Cfg, Is.EqualTo(3.5f));
		int kleinSteps = 20;
		float kleinCfg = 7.5f;
		Assert.That(SD_OptionsPacket.TryClampFlux2ForgeSampling("flux-2-klein-4b.safetensors", ref kleinSteps, ref kleinCfg), Is.False);
		int animaSteps = 20;
		float animaCfg = 7.5f;
		Assert.That(SD_OptionsPacket.TryClampAnimaForgeSampling("Anima-2B.safetensors", ref animaSteps, ref animaCfg), Is.True);
		Assert.That(animaCfg, Is.EqualTo(4f));
		int kreaSteps = 8;
		float kreaCfg = 7.5f;
		Assert.That(SD_OptionsPacket.TryClampKrea2ForgeSampling("krea2_turbo_fp8_scaled.safetensors", ref kreaSteps, ref kreaCfg), Is.True);
		Assert.That(kreaSteps, Is.EqualTo(8));
		Assert.That(kreaCfg, Is.EqualTo(1f));
		int kreaAnimaLeftover = 20;
		float kreaAnimaCfg = 4f;
		Assert.That(SD_OptionsPacket.TryClampKrea2ForgeSampling("krea2_turbo_fp8_scaled.safetensors", ref kreaAnimaLeftover, ref kreaAnimaCfg), Is.True);
		Assert.That(kreaAnimaLeftover, Is.EqualTo(8));
		Assert.That(kreaAnimaCfg, Is.EqualTo(1f));
		float kreaOk = 1f;
		Assert.That(SD_OptionsPacket.TryClampKrea2ForgeSampling("krea2_turbo_fp8_scaled.safetensors", ref kreaSteps, ref kreaOk), Is.False);
		int kleinDistillSteps = 20;
		float kleinDistillCfg = 4f;
		Assert.That(SD_OptionsPacket.TryClampKleinForgeSampling("flux-2-klein-4b.safetensors", ref kleinDistillSteps, ref kleinDistillCfg), Is.True);
		Assert.That(kleinDistillSteps, Is.EqualTo(4));
		Assert.That(kleinDistillCfg, Is.EqualTo(1f));
		Assert.That(maker, Does.Contain("TryClampKleinForgeSampling"));
	}

	[Test]
	public void CryptomatteShouldApply_StillNeverPostsComfy() {
		Assert.That(CryptomatteComfyApply.ShouldApply(new SD_GenRequestArgs_byproducts()), Is.False);
	}

	[Test]
	public void ForgeNeo_LoadsInstantXFluxUnion_AndRemapsSdxlDepthIndex() {
		string hook = Read("sd-webui-forge-neo", "modules_forge", "supported_controlnet.py");
		Assert.That(hook, Does.Contain("controlnet_x_embedder.weight"));
		Assert.That(hook, Does.Contain("FluxControlNetPatcher"));
		string loader = Read("sd-webui-forge-neo", "modules_forge", "supported_controlnet_flux.py");
		Assert.That(loader, Does.Contain("vae.encode"));
		Assert.That(loader, Does.Contain("instantx_mode_from_sdxl_union"));
		string nn = Read("sd-webui-forge-neo", "backend", "nn", "flux_controlnet.py");
		Assert.That(nn, Does.Contain("SDXL_UNION_TO_INSTANTX_FLUX"));
		Assert.That(nn, Does.Contain("1: 2"));
		Assert.That(nn, Does.Contain("3: 0"));
		Assert.That(nn, Does.Contain("control_type is not None and control_type != []"));
		Assert.That(nn, Does.Contain("flux_cn_compute_dtype"));
		Assert.That(loader, Does.Contain("flux_cn_compute_dtype"));
		Assert.That(loader, Does.Contain("guidance.to(dtype=dtype)"));
		Assert.That(loader, Does.Contain("using_forge_operations"));
		Assert.That(loader, Does.Contain("Do not upcast the full residual"));
		Assert.That(loader, Does.Contain("Device placement is owned"));
		Assert.That(loader, Does.Not.Contain("item.to(x_noisy.dtype)"));
		Assert.That(loader, Does.Not.Contain("self.control_model.to(device="));
		int opsCtx = loader.IndexOf("with using_forge_operations", StringComparison.Ordinal);
		int ctor = loader.IndexOf("model = InstantXFluxControlNet(", StringComparison.Ordinal);
		Assert.That(ctor, Is.GreaterThan(opsCtx), "InstantX must be constructed inside using_forge_operations (plain Linears break lowvram weight swap).");
		string fluxNn = Read("sd-webui-forge-neo", "backend", "nn", "flux.py");
		Assert.That(fluxNn, Does.Contain("add.dtype != img.dtype"));
	}

	[Test]
	public void ServPrefs_MigrateStaleForgeAltPortsTo7860() {
		string panel = Read("Assets", "_gm", "Features", "Connection", "ConnectionPanel_UI.cs");
		Assert.That(panel, Does.Contain("8188"));
		Assert.That(panel, Does.Contain("7878"));
		Assert.That(panel, Does.Contain("17860"));
		Assert.That(panel, Does.Contain("Migrating Stable Diffusion port prefs"));
	}
}
