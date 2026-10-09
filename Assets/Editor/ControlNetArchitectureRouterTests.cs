using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using spz;

public sealed class ControlNetArchitectureRouterTests {

	[TearDown]
	public void TearDown(){
		ControlNetArchitectureRouter.ClearTestKeys();
		ForgeNeoCheckpointRouter.ClearTestKeys();
	}

	[Test]
	public void InstantXKeys_AreFluxUnion_EvenWhenNamedKrea(){
		var keys = new List<string> {
			"controlnet_x_embedder.weight",
			"controlnet_mode_embedder.weight",
			"controlnet_blocks.0.weight",
		};
		var arch = ControlNetArchitecture.ClassifyFromKeys(keys);
		Assert.That(arch.kind, Is.EqualTo(ControlNetArchitecture.Kind.InstantXFluxUnion));
		Assert.That(arch.IsInstantXFlux, Is.True);
		Assert.That(arch.ToWireFamily(), Is.EqualTo(ControlNetForgeWire.WireFamily.UnionMultimode));

		ControlNetArchitectureRouter.SetTestKeys("Krea-2-depth-controlnet.safetensors", keys);
		Assert.That(ControlNetArchitectureRouter.IsFlux1AlwaysOnCandidate("Krea-2-depth-controlnet"), Is.True);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"Krea-2-depth-controlnet.safetensors", "flux1-schnell-fp8.safetensors"), Is.False);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"Krea-2-depth-controlnet.safetensors", "juggernautXL_ragnarokBy.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"Krea-2-depth-controlnet.safetensors", "chroma-unlocked.safetensors"), Is.False);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"Krea-2-depth-controlnet.safetensors", "Krea-2-Raw.safetensors"), Is.True);

		var r = ControlNetForgeWire.Resolve(new ControlNetForgeWire.WireRequest {
			checkpointName = "flux1-dev-fp8.safetensors",
			controlNetModelName = "Krea-2-depth-controlnet.safetensors",
			whatToSend = WhatImageToSend_CTRLNET.Depth,
			uiPreprocessorModule = "depth_midas",
		});
		Assert.That(r.family, Is.EqualTo(ControlNetForgeWire.WireFamily.UnionMultimode));
		Assert.That(r.module, Is.EqualTo("None"));
		Assert.That(r.typeFilter, Is.EqualTo("Depth"));
	}

	[Test]
	public void InstantXWithoutModeEmbedder_IsDedicatedFlux(){
		var arch = ControlNetArchitecture.ClassifyFromKeys(new[] {
			"controlnet_x_embedder.weight",
			"controlnet_blocks.0.weight",
		});
		Assert.That(arch.kind, Is.EqualTo(ControlNetArchitecture.Kind.InstantXFluxDedicated));
		Assert.That(arch.ToWireFamily(), Is.EqualTo(ControlNetForgeWire.WireFamily.FluxDedicated));
	}

	[Test]
	public void DiffusersInstantXDump_WithoutLiteralXEmbedderGateKey_StillInstantX(){
		var arch = ControlNetArchitecture.ClassifyFromKeys(new[] {
			"x_embedder.weight",
			"transformer_blocks.0.attn.to_q.weight",
			"single_transformer_blocks.0.attn.to_q.weight",
			"controlnet_mode_embedder.weight",
			"controlnet_blocks.0.weight",
		});
		Assert.That(arch.kind, Is.EqualTo(ControlNetArchitecture.Kind.InstantXFluxUnion));
		Assert.That(ControlNetArchitecture.LooksLikeInstantXFluxControlNet(new[] {
			"pos_embed_input.weight",
			"transformer_blocks.0.weight",
			"controlnet_blocks.0.weight",
		}), Is.True);
	}

	[Test]
	public void FluxUnetWithoutControlNetResiduals_IsNotInstantX(){
		var arch = ControlNetArchitecture.ClassifyFromKeys(new[] {
			"x_embedder.weight",
			"transformer_blocks.0.attn.to_q.weight",
			"single_transformer_blocks.0.attn.to_q.weight",
			"img_in.weight",
		});
		Assert.That(arch.IsInstantXFlux, Is.False);
	}

	[Test]
	public void XLabsFluxIpAdapter_IsNotMeshDepthInstantX(){
		var arch = ControlNetArchitecture.ClassifyFromKeys(new[] {
			"ip_adapter_proj_model.proj.weight",
			"double_blocks.0.ip_adapter_double_stream_k_proj.weight",
		});
		Assert.That(arch.kind, Is.EqualTo(ControlNetArchitecture.Kind.FluxIpAdapter));
		Assert.That(arch.IsInstantXFlux, Is.False);
		Assert.That(arch.IsForgeFluxControlNet, Is.True);
		Assert.That(ControlNetArchitectureRouter.IsFlux1AlwaysOnCandidate("xlabs_flux_ip.safetensors"), Is.False);
		ControlNetArchitectureRouter.SetTestKeys("xlabs_flux_ip.safetensors", new[] {
			"ip_adapter_proj_model.proj.weight",
			"double_blocks.0.ip_adapter_double_stream_k_proj.weight",
		});
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"xlabs_flux_ip.safetensors", "flux1-schnell-fp8.safetensors"), Is.False);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"xlabs_flux_ip.safetensors", "juggernautXL_ragnarokBy.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.IsFlux1AlwaysOnCandidate("xlabs_flux_ip.safetensors"), Is.False);
	}

	[Test]
	public void NestedModelPrefix_XLabsIpAdapter_StillIpNotInstantX(){
		var arch = ControlNetArchitecture.ClassifyFromKeys(new[] {
			"model.ip_adapter_proj_model.proj.weight",
			"model.double_blocks.0.ip_adapter_double_stream_k_proj.weight",
		});
		Assert.That(arch.kind, Is.EqualTo(ControlNetArchitecture.Kind.FluxIpAdapter));
		Assert.That(arch.IsInstantXFlux, Is.False);
	}

	[Test]
	public void FluxReduxAndIpAdapterFilenames_AreNotFlux1AlwaysOnCandidates(){
		Assert.That(ControlNetForgeWire.ControlNetModelLooksFluxDedicated(
			"FLUX.1-Redux-dev.safetensors"), Is.False);
		Assert.That(ControlNetForgeWire.ControlNetModelLooksFluxDedicated(
			"flux-ip-adapter-depth.safetensors"), Is.False);
		Assert.That(ControlNetArchitectureRouter.IsFlux1AlwaysOnCandidate(
			"FLUX.1-Redux-dev.safetensors"), Is.False);
		Assert.That(ControlNetArchitectureRouter.IsFlux1AlwaysOnCandidate(
			"flux-ip-adapter-depth.safetensors"), Is.False);
		Assert.That(ControlNetForgeWire.ControlNetModelLooksFluxDedicated(
			"XLabs-AI/flux-controlnet-depth-v3"), Is.True);
	}

	[Test]
	public void ClassicCldmKeys_AreNotFlux(){
		var arch = ControlNetArchitecture.ClassifyFromKeys(new[] {
			"zero_convs.0.0.weight",
			"input_hint_block.0.weight",
		});
		Assert.That(arch.kind, Is.EqualTo(ControlNetArchitecture.Kind.ClassicCldm));
		Assert.That(arch.IsInstantXFlux, Is.False);
	}

	[Test]
	public void ConvertInstantXNativeDump_ImgInDoubleBlocksPlusResiduals_IsInstantX(){
		var arch = ControlNetArchitecture.ClassifyFromKeys(new[] {
			"img_in.weight",
			"double_blocks.0.img_attn.qkv.weight",
			"single_blocks.0.linear1.weight",
			"pos_embed_input.weight",
			"controlnet_blocks.0.weight",
			"controlnet_single_blocks.0.weight",
		});
		Assert.That(arch.kind, Is.EqualTo(ControlNetArchitecture.Kind.InstantXFluxDedicated));
	}

	[Test]
	public void NestedModelPrefix_ControlNetBlocks_StillInstantX(){
		var arch = ControlNetArchitecture.ClassifyFromKeys(new[] {
			"x_embedder.weight",
			"transformer_blocks.0.attn.to_q.weight",
			"model.controlnet_blocks.0.weight",
		});
		Assert.That(arch.kind, Is.EqualTo(ControlNetArchitecture.Kind.InstantXFluxDedicated));
	}

	[Test]
	public void PosEmbedInputWithoutControlNetResiduals_IsNotInstantX(){
		Assert.That(ControlNetArchitecture.LooksLikeInstantXFluxControlNet(new[] {
			"pos_embed_input.weight",
			"transformer_blocks.0.weight",
		}), Is.False);
	}

	[Test]
	public void InstantXKeys_WinOverFlux2Filename_ForFlux1AlwaysOn(){
		ControlNetArchitectureRouter.SetTestKeys("FLUX.2-named-but-instantx.safetensors", new[] {
			"controlnet_x_embedder.weight",
			"controlnet_mode_embedder.weight",
		});
		Assert.That(ControlNetUnit_Dropdowns.ControlNetModelLooksFlux2("FLUX.2-named-but-instantx.safetensors"), Is.False);
		Assert.That(ControlNetArchitectureRouter.IsFlux1AlwaysOnCandidate("FLUX.2-named-but-instantx.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.ShouldAutoArmDepth(
			"FLUX.2-named-but-instantx.safetensors", "flux1-schnell-fp8.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.ShouldAutoArmDepth(
			"FLUX.2-named-but-instantx.safetensors", "flux2-dev.safetensors"), Is.False);
	}

	[Test]
	public void FunUnionFilename_WithoutInstantXKeys_ArmsFlux2NotFlux1(){
		Assert.That(ControlNetArchitectureRouter.IsFlux1AlwaysOnCandidate(
			"FLUX.2-dev-Fun-Controlnet-Union.safetensors"), Is.False);
		Assert.That(ControlNetArchitectureRouter.ShouldAutoArmDepth(
			"FLUX.2-dev-Fun-Controlnet-Union.safetensors", "flux2-dev.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.ShouldAutoArmDepth(
			"FLUX.2-dev-Fun-Controlnet-Union.safetensors", "flux1-schnell-fp8.safetensors"), Is.False);
	}

	[Test]
	public void FunUnionControlImgInKeys_RouteWithoutFilename(){
		ControlNetArchitectureRouter.SetTestKeys("renamed-fun.safetensors", new[] {
			"control_img_in.weight",
			"control_blocks.0.before_proj.weight",
		});
		Assert.That(ControlNetArchitecture.ClassifyFromKeys(new[] {
			"control_img_in.weight",
		}).kind, Is.EqualTo(ControlNetArchitecture.Kind.Flux2FunUnion));
		Assert.That(ControlNetUnit_Dropdowns.ControlNetModelLooksFlux2("renamed-fun.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.IsFlux1AlwaysOnCandidate("renamed-fun.safetensors"), Is.False);
		Assert.That(ControlNetArchitectureRouter.ShouldAutoArmDepth(
			"renamed-fun.safetensors", "flux2-dev.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"renamed-fun.safetensors", "flux1-schnell-fp8.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"renamed-fun.safetensors", "flux2-dev.safetensors"), Is.False);
		int ix = ControlNetUnit_Dropdowns.FindPreferredFlux2ModelIndex(new[] {
			"control_v11f1p_sd15_depth.safetensors",
			"renamed-fun.safetensors",
		});
		Assert.That(ix, Is.EqualTo(1));
	}

	[Test]
	public void PreferredFlux1Index_SkipsXLabsIpAdapter(){
		ControlNetArchitectureRouter.SetTestKeys("xlabs_flux_ip.safetensors", new[] {
			"ip_adapter_proj_model.proj.weight",
			"double_blocks.0.ip_adapter_double_stream_k_proj.weight",
		});
		ControlNetArchitectureRouter.SetTestKeys("Krea-2-depth-controlnet.safetensors", new[] {
			"controlnet_x_embedder.weight",
			"controlnet_mode_embedder.weight",
		});
		int ix = ControlNetArchitectureRouter.FindPreferredFlux1Index(new[] {
			"xlabs_flux_ip.safetensors",
			"Krea-2-depth-controlnet.safetensors",
		});
		Assert.That(ix, Is.EqualTo(1));
	}

	[Test]
	public void SafetensorsHeader_ReadsTensorNamesWithoutWeights(){
		string path = Path.Combine(Path.GetTempPath(), "spz_cn_header_" + Guid.NewGuid().ToString("N") + ".safetensors");
		try {
			WriteTinySafetensorsHeader(path, new[] { "controlnet_x_embedder.weight", "controlnet_mode_embedder.weight" });
			Assert.That(ControlNetSafetensorsHeader.TryReadTensorNames(path, out var names, out string fail), Is.True, fail);
			Assert.That(names, Does.Contain("controlnet_x_embedder.weight"));
			var arch = ControlNetArchitecture.ClassifyFromKeys(names);
			Assert.That(arch.kind, Is.EqualTo(ControlNetArchitecture.Kind.InstantXFluxUnion));
		} finally {
			if (File.Exists(path)) File.Delete(path);
		}
	}

	[Test]
	public void PreferredFlux1Index_PrefersInstantXKreaOverSdxlUnionName(){
		ControlNetArchitectureRouter.SetTestKeys("Krea-2-depth-controlnet.safetensors", new[] {
			"controlnet_x_embedder.weight",
			"controlnet_mode_embedder.weight",
		});
		int ix = ControlNetArchitectureRouter.FindPreferredFlux1Index(new[] {
			"controlnet_sdxl_union_promax",
			"Krea-2-depth-controlnet.safetensors",
			"FLUX.1-dev-ControlNet-Union-Pro.safetensors",
		});
		Assert.That(ix, Is.EqualTo(1));
	}

	[Test]
	public void ModelListHasFlux1_CachesAndSeesKreaInstantX(){
		ControlNetArchitectureRouter.SetTestKeys("Krea-2-depth-controlnet.safetensors", new[] {
			"controlnet_x_embedder.weight",
			"controlnet_mode_embedder.weight",
		});
		Assert.That(ControlNetArchitectureRouter.ModelListHasFlux1AlwaysOnCandidate(new[] {
			"control_v11f1p_sd15_depth",
			"Krea-2-depth-controlnet.safetensors",
		}), Is.True);
		Assert.That(ControlNetArchitectureRouter.ModelListHasFlux1AlwaysOnCandidate(new[] {
			"control_v11f1p_sd15_depth",
			"Krea-2-depth-controlnet.safetensors",
		}), Is.True, "second call must use list-identity cache");
	}

	[Test]
	public void ListUi_UsesArchitectureRouterNotFilenameOnly(){
		string list = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs"));
		Assert.That(list, Does.Contain("ControlNetArchitectureRouter.IsFlux1AlwaysOnCandidate"));
		Assert.That(list, Does.Contain("ControlNetArchitectureRouter.ShouldAutoArmDepth"));
		Assert.That(list, Does.Contain("ModelListHasFlux1AlwaysOnCandidate"));
		Assert.That(list, Does.Contain("ModelListHasFlux2FunCandidate"));
		Assert.That(list, Does.Contain("ModelListHasAnimaLlLiteCandidate"));
		Assert.That(list, Does.Contain("HasAnimaLlLiteAlwaysOnCandidate"));
		string wire = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetForgeWire.cs"));
		Assert.That(wire, Does.Contain("ControlNetArchitectureRouter.WireFamilyFor"));
		string unit = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs"));
		Assert.That(unit, Does.Contain("keepFluxDepthControl"));
		Assert.That(unit, Does.Contain("ControlNetArchitectureRouter.IsFlux1AlwaysOnCandidate(cnModel)"));
		Assert.That(unit, Does.Contain("cnArch.IsInstantXFlux"));
		Assert.That(unit, Does.Contain("InstantX Flux ControlNet needs a FLUX.1 / Chroma / SVDQ-Flux checkpoint"));
		Assert.That(unit, Does.Contain("XLabs Flux IP-Adapter is not mesh-depth InstantX"));
		Assert.That(unit, Does.Contain("InstantX / Fun-Union / Anima mesh-depth is not sent from a Cryptomatte slot"));
		Assert.That(unit, Does.Contain("IsAnimaLlLiteAlwaysOnCandidate(cnModel)"));
		Assert.That(unit, Does.Contain("Anima LLLite DiT needs an Anima checkpoint"));
		string more = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet",
			"Controlnet Download More NeuralNets (Slide widget).prefab"));
		Assert.That(more, Does.Contain("Shakker-Labs/FLUX.1-dev-ControlNet-Union-Pro"));
	}

	[Test]
	public void AnimaLlLiteDit_PairsWithAnimaCheckpointNotFlux1(){
		var arch = ControlNetArchitecture.ClassifyFromKeys(new[] {
			"lllite_dit.blocks.0.weight",
		});
		Assert.That(arch.kind, Is.EqualTo(ControlNetArchitecture.Kind.AnimaLlLite));
		ControlNetArchitectureRouter.SetTestKeys("anima-lllite.safetensors", new[] {
			"lllite_dit.blocks.0.weight",
		});
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"anima-lllite.safetensors", "Anima-2B.safetensors"), Is.False);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"anima-lllite.safetensors", "flux1-schnell-fp8.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.IsAnimaLlLiteAlwaysOnCandidate(
			"foo_lllite_dit.safetensors"), Is.True);
		Assert.That(ControlNetUnit_Dropdowns.ControlNetModelLooksAnimaLlLiteByFileName(
			"anima-lllite-depth-1"), Is.True);
		Assert.That(ControlNetUnit_Dropdowns.ControlNetModelLooksAnimaLlLiteByFileName(
			"control_lllite_sd15"), Is.False);
		Assert.That(ControlNetUnit_Dropdowns.ControlNetModelLooksAnimaLlLiteByFileName(
			"animation_lllite"), Is.False);
		Assert.That(ControlNetUnit_Dropdowns.ControlNetModelLooksAnimaLlLiteByFileName(
			"animal-lllite-depth"), Is.False);
		Assert.That(ControlNetUnit_Dropdowns.FindPreferredAnimaLlLiteIndex(new[] {
			"None",
			"diffusers_xl_depth_full.safetensors",
			"anima-lllite-depth-1.safetensors",
		}), Is.EqualTo(2));
		Assert.That(ControlNetArchitectureRouter.IsAnimaLlLiteAlwaysOnCandidate(
			"anima-lllite-depth-1.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.ShouldAutoArmDepth(
			"anima-lllite-depth-1.safetensors", "anima-base-v1.0"), Is.True);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"anima-lllite-depth-1.safetensors", "anima-base-v1.0"), Is.False);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"anima-lllite-depth-1.safetensors", "flux1-dev-fp8.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.ModelListHasAnimaLlLiteCandidate(new[] {
			"control_v11f1p_sd15_depth.safetensors",
			"foo_lllite_dit.safetensors",
		}), Is.True);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"foo_lllite_dit.safetensors", "Anima-2B.safetensors"), Is.False);
		ControlNetArchitectureRouter.SetTestKeys("anima-lllite.safetensors", new[] {
			"lllite_dit.blocks.0.weight",
		});
		Assert.That(ControlNetUnit_Dropdowns.FindPreferredDepthModelIndex(new[] {
			"control_v11f1p_sd15_depth.safetensors",
			"anima-lllite.safetensors",
		}, "Anima-2B.safetensors"), Is.EqualTo(1));
		Assert.That(ControlNetUnit_Dropdowns.FindPreferredDepthModelIndex(new[] {
			"control_v11f1p_sd15_depth.safetensors",
			"diffusers_xl_depth_full.safetensors",
		}, "Krea-2-Raw.safetensors"), Is.EqualTo(-1));
		Assert.That(ControlNetUnit_Dropdowns.FindPreferredDepthModelIndex(new[] {
			"anima-lllite-depth-1.safetensors",
			"depth-control-lora.safetensors",
			"control_v11f1p_sd15_depth.safetensors",
		}, "realisticvisionv51"), Is.EqualTo(2));
		Assert.That(ControlNetUnit_Dropdowns.FindPreferredDepthModelIndex(new[] {
			"anima-lllite-depth-1.safetensors",
			"flux-depth-controlnet-v3.safetensors",
			"diffusers_xl_depth_full.safetensors",
		}, "juggernautXL_ragnarok"), Is.EqualTo(2));
		Assert.That(ControlNetUnit_Dropdowns.FindPreferredDepthModelIndex(new[] {
			"control_v11f1p_sd15_depth.safetensors",
		}, "flux-2-klein-4b.safetensors"), Is.EqualTo(-1));
	}

	[Test]
	public void ForgeNeoFilenameFamilies_MatchPresetArchCatalog(){
		Assert.That(SD_OptionsPacket.CheckpointLooksLumina2("Neta-Lumina-v1.safetensors"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksZImage("Z-Image-Turbo.safetensors"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksWan("Wan2.2-T2V.safetensors"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksQwenImage("Qwen-Image.safetensors"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksQwenImage("qwen3_4b_flux2_klein.safetensors"), Is.False);
		Assert.That(SD_OptionsPacket.CheckpointLooksKrea2("Krea-2-Raw.safetensors"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksInstantXControlNetHost("chroma.safetensors"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksInstantXControlNetHost("Krea-2-Raw.safetensors"), Is.False);
		Assert.That(SD_OptionsPacket.CheckpointLooksAnima("animation-model.safetensors"), Is.False);
		Assert.That(SD_OptionsPacket.CheckpointLooksAnima("animal-xl.safetensors"), Is.False);
		Assert.That(SD_OptionsPacket.CheckpointLooksAnima("anima-base-v1.0"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksKrea2("notkrea2.safetensors"), Is.False);
		Assert.That(SD_OptionsPacket.CheckpointLooksKrea2("krea2_turbo_fp8"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksKrea2("Krea2VividlySurreal"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksKrea2("krea20-other"), Is.False);
		Assert.That(SdGenArtMeshRouting.AllowsGenArtWithoutControlNetUnit("Krea2VividlySurreal"), Is.True);
		Assert.That(SdGenArtMeshRouting.AllowsGenArtWithoutControlNetUnit("juggernautXL_ragnarok"), Is.False);
		Assert.That(ControlNetUnit_Dropdowns.FindPreferredDepthModelIndex(new[] {
			"diffusers_xl_depth_full.safetensors",
			"control_v11f1p_sd15_depth.safetensors",
		}, "Krea2VividlySurreal"), Is.EqualTo(-1));
		Assert.That(SD_OptionsPacket.CheckpointLooksFlux1("notflux1.safetensors"), Is.False);
		Assert.That(SD_OptionsPacket.CheckpointLooksFlux1Schnell("flux1-schnell-fp8"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksFlux1Schnell("flux1-notschnell"), Is.False);
		Assert.That(ControlNetUnit_Dropdowns.ControlNetModelLooksFlux2ByFileName(
			"FLUX.2-dev-Fun-Controlnet-Union"), Is.True);
		Assert.That(ControlNetUnit_Dropdowns.ControlNetModelLooksFlux2ByFileName(
			"notflux2-depth"), Is.False);
		Assert.That(ControlNetUnit_Dropdowns.ControlNetModelLooksFlux1Union(
			"notflux1-union-pro"), Is.False);
		Assert.That(ControlNetForgeWire.ControlNetModelLooksFluxDedicated("notflux-depth"), Is.False);
		Assert.That(ControlNetForgeWire.ControlNetModelLooksFluxDedicated(
			"flux-depth-controlnet-v3"), Is.True);
	}

	[Test]
	public void LoRAOnlySafetensors_IsNotACheckpoint(){
		string[] loraKeys = {
			"diffusion_model.blocks.0.attn.wq.lora_A.weight",
			"diffusion_model.blocks.0.attn.wq.lora_B.weight",
			"diffusion_model.txtfusion.layerwise_blocks.0.attn.gate.lora_A.weight",
			"diffusion_model.txtfusion.layerwise_blocks.0.attn.gate.lora_B.weight",
		};
		Assert.That(ForgeNeoUnetArchitecture.ClassifyFromKeys(loraKeys).kind,
			Is.EqualTo(ForgeNeoUnetArchitecture.Kind.NetworkLoRA));
		Assert.That(ForgeNeoUnetArchitecture.ClassifyFromKeys(new[] {
			"txtfusion.projector.weight",
			"first.weight",
			"blocks.0.attn.wq.lora_A.weight",
		}).kind, Is.EqualTo(ForgeNeoUnetArchitecture.Kind.Krea2));

		ForgeNeoCheckpointRouter.SetTestKeys("Krea2VividlySurreal.safetensors", loraKeys);
		Assert.That(SD_OptionsPacket.CheckpointFileIsNetworkLoRA("Krea2VividlySurreal.safetensors"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksKrea2("Krea2VividlySurreal.safetensors"), Is.False);
		Assert.That(SdGenArtMeshRouting.AllowsGenArtWithoutControlNetUnit("Krea2VividlySurreal.safetensors"), Is.False);
		string msg = SD_OptionsPacket.NetworkLoRASelectedAsCheckpointMessage("Krea2VividlySurreal.safetensors");
		Assert.That(msg, Does.Contain("not a checkpoint"));
		Assert.That(msg, Does.Contain("<lora:Krea2VividlySurreal:1>"));
		string hub = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets/_gm/Features/StableDiffusion/StableDiffusion_Hub.cs"));
		Assert.That(hub, Does.Contain("CheckpointFileIsNetworkLoRA"));
		Assert.That(hub, Does.Contain("NetworkLoRASelectedAsCheckpointMessage"));
		string models = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets/_gm/Features/StableDiffusion/Input Panel/SD_Neural_Models.cs"));
		Assert.That(models, Does.Contain("CheckpointFileIsNetworkLoRA(model_name)"));
		Assert.That(models, Does.Contain("CheckpointFileIsNetworkLoRA(selectedModel_name)"));
		Assert.That(models, Does.Contain("CheckpointFileIsNetworkLoRA(selectedModel)"));
	}

	[Test]
	public void BitsAndBytesNf4_IsNotSentAsFlux(){
		string[] packed = {
			"double_blocks.0.img_attn.norm.key_norm.scale",
			"img_in.weight",
			"txt_in.weight",
			"double_blocks.0.img_attn.qkv.weight.quant_state.bitsandbytes__nf4",
		};
		Assert.That(ForgeNeoUnetArchitecture.ClassifyFromKeys(packed).kind,
			Is.EqualTo(ForgeNeoUnetArchitecture.Kind.BitsAndBytesNf4));
		ForgeNeoCheckpointRouter.SetTestKeys("flux1-dev-bnb-nf4-v2", packed);
		Assert.That(SD_OptionsPacket.CheckpointFileIsBitsAndBytesNf4("flux1-dev-bnb-nf4-v2"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksFlux1("flux1-dev-bnb-nf4-v2"), Is.False);
		string msg = SD_OptionsPacket.BitsAndBytesNf4SelectedAsCheckpointMessage("flux1-dev-bnb-nf4-v2");
		Assert.That(msg, Does.Contain("NF4"));
		Assert.That(msg, Does.Contain("FP8"));
		Assert.That(msg, Does.Contain("not an error"));
		Assert.That(msg, Does.Contain("skipped on purpose"));
		string models = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets/_gm/Features/StableDiffusion/Input Panel/SD_Neural_Models.cs"));
		Assert.That(models, Does.Contain("payload.sd_model_checkpoint = \"\""));
		string options = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets/_gm/Features/StableDiffusion/Input Panel/SD_Options_Fetcher.cs"));
		Assert.That(options, Does.Contain("droppedForbidden"));
		ForgeNeoCheckpointRouter.SetTestKeys("flux1-dev-fp8", new[] {
			"double_blocks.0.img_attn.norm.key_norm.scale",
			"img_in.weight",
		});
		Assert.That(SD_OptionsPacket.CheckpointFileIsBitsAndBytesNf4("flux1-dev-fp8"), Is.False);
		Assert.That(SD_OptionsPacket.CheckpointLooksFlux1("flux1-dev-fp8"), Is.True);
	}

	[Test]
	public void Flux2DevWidth_IsNotSentAsKlein(){
		string[] flux2 = {
			"double_blocks.0.img_attn.norm.key_norm.scale",
			"img_in.weight",
			"double_stream_modulation_img.lin.weight",
			"txt_in.weight",
		};
		var wide = new Dictionary<string, int> { { "txt_in.weight", 6144 } };
		var klein4 = new Dictionary<string, int> { { "txt_in.weight", 3072 } };
		ForgeNeoCheckpointRouter.SetTestKeys("flux2-dev-fp8_scaled", flux2, wide);
		Assert.That(SD_OptionsPacket.CheckpointFileIsUnsupportedFlux2Width("flux2-dev-fp8_scaled"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksFlux2Dev("flux2-dev-fp8_scaled"), Is.True);
		string msg = SD_OptionsPacket.UnsupportedFlux2WidthMessage("flux2-dev-fp8_scaled");
		Assert.That(msg, Does.Contain("6144"));
		Assert.That(msg, Does.Contain("not an error"));
		Assert.That(msg, Does.Contain("skipped on purpose"));
		ForgeNeoCheckpointRouter.SetTestKeys("flux-2-klein-4b", flux2, klein4);
		Assert.That(SD_OptionsPacket.CheckpointFileIsUnsupportedFlux2Width("flux-2-klein-4b"), Is.False);
		ForgeNeoCheckpointRouter.SetTestKeys("flux2-dev-unread", flux2);
		Assert.That(SD_OptionsPacket.CheckpointFileIsUnsupportedFlux2Width("flux2-dev-unread"), Is.False);
		string hub = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets/_gm/Features/StableDiffusion/StableDiffusion_Hub.cs"));
		Assert.That(hub, Does.Contain("CheckpointFileIsUnsupportedFlux2Width"));
		string models = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets/_gm/Features/StableDiffusion/Input Panel/SD_Neural_Models.cs"));
		Assert.That(models, Does.Contain("CheckpointFileIsUnsupportedFlux2Width(model_name)"));
		Assert.That(models, Does.Contain("CheckpointFileIsUnsupportedFlux2Width(activeModel_name)"));
	}

	[Test]
	public void CheckpointHeaderKeys_OverrideFilename_ForPairing(){
		ForgeNeoCheckpointRouter.SetTestKeys("random-dump.safetensors", new[] {
			"txtfusion.projector.weight",
			"first.weight",
			"blocks.0.attn.wq.weight",
		});
		Assert.That(ForgeNeoUnetArchitecture.ClassifyFromKeys(new[] {
			"txtfusion.projector.weight",
			"first.weight",
			"blocks.0.attn.wq.weight",
		}).kind, Is.EqualTo(ForgeNeoUnetArchitecture.Kind.Krea2));
		Assert.That(SD_OptionsPacket.CheckpointLooksKrea2("random-dump.safetensors"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksInstantXControlNetHost("random-dump.safetensors"), Is.False);

		ForgeNeoCheckpointRouter.SetTestKeys("also-random.safetensors", new[] {
			"double_blocks.0.img_attn.norm.key_norm.weight",
			"img_in.weight",
			"distilled_guidance_layer.norms.0.scale",
		});
		ControlNetArchitectureRouter.SetTestKeys("Krea-2-depth-controlnet.safetensors", new[] {
			"controlnet_x_embedder.weight",
			"controlnet_mode_embedder.weight",
		});
		Assert.That(SD_OptionsPacket.CheckpointLooksInstantXControlNetHost("also-random.safetensors"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksChroma("also-random.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"Krea-2-depth-controlnet.safetensors", "also-random.safetensors"), Is.False);

		ForgeNeoCheckpointRouter.SetTestKeys("mystery.safetensors", new[] {
			"double_blocks.0.img_attn.norm.key_norm.weight",
			"img_in.weight",
			"txt_in.weight",
		});
		Assert.That(SD_OptionsPacket.CheckpointLooksFlux1("mystery.safetensors"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksInstantXControlNetHost("mystery.safetensors"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksKrea2("mystery.safetensors"), Is.False);
	}

	[Test]
	public void CheckpointHeaderScan_IncludesSubfolders(){
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ForgeNeoCheckpointRouter.cs"));
		Assert.That(src, Does.Contain("SearchOption.AllDirectories"));
		Assert.That(src, Does.Contain("\"*.safetensors\""));
		Assert.That(src, Does.Contain("EnsureDirCache(folder, force: true)"));
		Assert.That(src, Does.Contain("DirCacheForceGapTicks"));
		string cn = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetArchitectureRouter.cs"));
		Assert.That(cn, Does.Contain("SearchOption.AllDirectories"));
		Assert.That(cn, Does.Contain("\"*.safetensors\""));
		Assert.That(cn, Does.Contain("EnsureDirCache(folder, force: true)"));
		Assert.That(cn, Does.Contain("DirCacheForceGapTicks"));
	}

	[Test]
	public void UnknownControlNet_MismatchesInstantXHostAndDitWithout(){
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"mystery-cn.safetensors", "flux1-schnell-fp8.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"mystery-cn.safetensors", "Krea-2-Raw.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"mystery-cn.safetensors", "realisticvisionv51_v51vae.safetensors"), Is.False);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"controlnet_sdxl_union_promax", "flux1-schnell-fp8.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"controlnet_sdxl_union_promax", "juggernautXL_ragnarokBy.safetensors"), Is.False);
	}

	[Test]
	public void FunUnionCatalog_IsFlux2AlwaysOnNotFlux1(){
		Assert.That(ControlNetArchitectureRouter.IsFlux2FunAlwaysOnCandidate(
			"FLUX.2-dev-Fun-Controlnet-Union.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.ModelListHasFlux2FunCandidate(new[] {
			"control_v11f1p_sd15_depth.safetensors",
			"FLUX.2-dev-Fun-Controlnet-Union.safetensors",
		}), Is.True);
		Assert.That(ControlNetArchitectureRouter.ModelListHasFlux1AlwaysOnCandidate(new[] {
			"FLUX.2-dev-Fun-Controlnet-Union.safetensors",
		}), Is.False);
	}

	static void WriteTinySafetensorsHeader(string path, string[] tensorNames){
		var sb = new StringBuilder();
		sb.Append('{');
		for (int i = 0; i < tensorNames.Length; i++){
			if (i > 0) sb.Append(',');
			sb.Append('"').Append(tensorNames[i]).Append("\":{\"dtype\":\"F16\",\"shape\":[1],\"data_offsets\":[0,2]}");
		}
		sb.Append('}');
		byte[] json = Encoding.UTF8.GetBytes(sb.ToString());
		using (var fs = File.Create(path)){
			byte[] len = BitConverter.GetBytes((ulong)json.Length);
			if (!BitConverter.IsLittleEndian) Array.Reverse(len);
			fs.Write(len, 0, 8);
			fs.Write(json, 0, json.Length);
		}
	}
}
