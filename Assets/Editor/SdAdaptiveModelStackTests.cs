using System.Collections.Generic;
using NUnit.Framework;
using spz;

public sealed class SdAdaptiveModelStackTests {

	[TearDown]
	public void TearDown(){
		SdAdaptiveModelStack.ResetForTests();
		ControlNetArchitectureRouter.ClearTestKeys();
		ForgeNeoCheckpointRouter.ClearTestKeys();
	}

	[Test]
	public void ChooseBest_PrefersFlux1WhenUnionProIsInstalled(){
		string[] ckpts = {
			"juggernautXL_ragnarokBy",
			"flux1-dev-fp8",
		};
		string[] cn = { "diffusers_xl_depth_full", "FLUX.1-dev-ControlNet-Union-Pro" };
		string best = SdAdaptiveModelStack.ChooseBestCheckpoint(ckpts, cn, "juggernautXL_ragnarokBy");
		Assert.That(best, Is.EqualTo("flux1-dev-fp8"));
	}

	[Test]
	public void ChooseBest_IgnoresACurrentNameThatIsNotInstalled(){
		string[] ckpts = { "juggernautXL_ragnarokBy" };
		string[] cn = { "diffusers_xl_depth_full", "FLUX.1-dev-ControlNet-Union-Pro" };
		string best = SdAdaptiveModelStack.ChooseBestCheckpoint(ckpts, cn, "flux1-dev-fp8");
		Assert.That(best, Is.EqualTo("juggernautXL_ragnarokBy"));
	}

	[Test]
	public void ChooseBest_EmptyControlNetCatalog_PrefersKleinOverXl(){
		string[] ckpts = { "juggernautXL_ragnarokBy", "flux-2-klein-4b" };
		string best = SdAdaptiveModelStack.ChooseBestCheckpoint(ckpts, new string[0], "juggernautXL_ragnarokBy");
		Assert.That(best, Is.EqualTo("flux-2-klein-4b"));
	}

	[Test]
	public void ChooseBest_KeepsXlWhenFluxControlNetIsMissing(){
		string[] ckpts = { "juggernautXL_ragnarokBy", "flux1-dev-fp8" };
		string[] cn = { "diffusers_xl_depth_full" };
		string best = SdAdaptiveModelStack.ChooseBestCheckpoint(ckpts, cn, "juggernautXL_ragnarokBy");
		Assert.That(best, Is.EqualTo("juggernautXL_ragnarokBy"));
	}

	[Test]
	public void Recommend_SchnellStaysCfg1AndFewSteps(){
		var r = SdAdaptiveModelStack.Recommend("flux1-schnell-fp8");
		Assert.That(r.Steps, Is.EqualTo(4));
		Assert.That(r.Cfg, Is.EqualTo(1f));
	}

	[Test]
	public void Recommend_Flux1DevAndKontextUseCfg1(){
		var dev = SdAdaptiveModelStack.Recommend("flux1-dev-fp8");
		Assert.That(dev.Sampler, Is.EqualTo("Euler"));
		Assert.That(dev.Scheduler, Is.EqualTo("Simple"));
		Assert.That(dev.Steps, Is.EqualTo(20));
		Assert.That(dev.Cfg, Is.EqualTo(1f));
		var kontext = SdAdaptiveModelStack.Recommend("flux1-dev-kontext_fp8_scaled");
		Assert.That(kontext.Steps, Is.EqualTo(20));
		Assert.That(kontext.Cfg, Is.EqualTo(1f));
		var flux2 = SdAdaptiveModelStack.Recommend("FLUX.2-dev.safetensors");
		Assert.That(flux2.Cfg, Is.EqualTo(3.5f));
		var qwen = SdAdaptiveModelStack.Recommend("qwen-image-fp8.safetensors");
		Assert.That(qwen.Steps, Is.EqualTo(8));
		Assert.That(qwen.Cfg, Is.EqualTo(1f));
		var zImage = SdAdaptiveModelStack.Recommend("z-image-turbo.safetensors");
		Assert.That(zImage.Steps, Is.EqualTo(9));
		Assert.That(zImage.Cfg, Is.EqualTo(1f));
	}

	[Test]
	public void Save_SilosOnlyWhenTheOpenFileLeftTheAppliedRecipe(){
		var baseline = new SdStackSnapshot("flux1-dev-fp8", "Euler", "Simple", 20, 3.5f, "ae.safetensors");
		var same = baseline;
		var otherVae = new SdStackSnapshot("flux1-dev-fp8", "Euler", "Simple", 20, 3.5f, "qwen_image_vae.safetensors");
		Assert.That(SdAdaptiveModelStack.ShouldSiloOnSave(false, true, baseline, same), Is.False);
		Assert.That(SdAdaptiveModelStack.ShouldSiloOnSave(false, true, baseline, otherVae), Is.True);
		Assert.That(SdAdaptiveModelStack.ShouldSiloOnSave(true, true, baseline, same), Is.True);
		Assert.That(SdAdaptiveModelStack.ShouldSiloOnSave(false, false, baseline, otherVae), Is.False);
		var emptyVae = new SdStackSnapshot("flux1-dev-fp8", "Euler", "Simple", 20, 3.5f, "");
		var pickedVae = new SdStackSnapshot("flux1-dev-fp8", "Euler", "Simple", 20, 3.5f, "ae.safetensors");
		Assert.That(SdAdaptiveModelStack.SnapshotsMatch(emptyVae, pickedVae), Is.False);
		var shortAe = new SdStackSnapshot("flux1-dev-fp8", "Euler", "Simple", 20, 3.5f, "ae");
		var qwenVae = new SdStackSnapshot("flux1-dev-fp8", "Euler", "Simple", 20, 3.5f, "qwen_image_vae.safetensors");
		var qwenStem = new SdStackSnapshot("flux1-dev-fp8", "Euler", "Simple", 20, 3.5f, "qwen_image");
		Assert.That(SdAdaptiveModelStack.SnapshotsMatch(shortAe, qwenVae), Is.False);
		Assert.That(SdAdaptiveModelStack.SnapshotsMatch(qwenStem, qwenVae), Is.True);
		var classicVae = new SdStackSnapshot("flux1-dev-fp8", "Euler", "Simple", 20, 3.5f, "vae.safetensors");
		Assert.That(SdAdaptiveModelStack.SnapshotsMatch(classicVae, qwenVae), Is.False);
		var aeFile = new SdStackSnapshot("flux1-dev-fp8", "Euler", "Simple", 20, 3.5f, "ae.safetensors");
		Assert.That(SdAdaptiveModelStack.SnapshotsMatch(shortAe, aeFile), Is.True);
		Assert.That(SD_VAE.VaeLabelContainsToken("qwen_image_vae.safetensors", "ae"), Is.False);
		Assert.That(SD_VAE.VaeLabelContainsToken("ae.safetensors", "ae"), Is.True);
		Assert.That(SD_VAE.VaeLabelContainsToken("qwen_image_vae.safetensors", "qwen_image"), Is.True);
	}

	[Test]
	public void FileLoad_DoesNotCountAsAUserEdit(){
		SdAdaptiveModelStack.BeginFileLoad();
		SdAdaptiveModelStack.NotifyUserAdjustedStack();
		SdAdaptiveModelStack.EndFileLoad();
		Assert.That(SdAdaptiveModelStack.UserHeldStackBeforeApply, Is.False);
		SdAdaptiveModelStack.NotifyUserAdjustedStack();
		Assert.That(SdAdaptiveModelStack.UserHeldStackBeforeApply, Is.True);
		SdAdaptiveModelStack.ResetForTests();
		using (SdAdaptiveModelStack.SuppressUserAdjust())
			SdAdaptiveModelStack.NotifyUserAdjustedStack();
		Assert.That(SdAdaptiveModelStack.UserHeldStackBeforeApply, Is.False);
	}

	[Test]
	public void CatalogContainsCheckpoint_IgnoresAMissingSavedName(){
		Assert.That(SD_Neural_Models.CatalogContainsCheckpoint(
			new[] { "flux1-dev-fp8", "juggernautXL_ragnarokBy" },
			"deleted-model.safetensors"), Is.False);
		Assert.That(SD_Neural_Models.CatalogContainsCheckpoint(
			new[] { "krea2_turbo_fp8_scaled" },
			"krea2_turbo_fp8_scaled.safetensors"), Is.True);
	}

	[Test]
	public void UserCheckpointPick_WaitsForCatalogsInsteadOfReplacingTheModel(){
		SdAdaptiveModelStack.BeginFileLoad();
		Assert.That(SdAdaptiveModelStack.ApplyForUserCheckpointPick("anima-base-v1.0"), Is.False);
		SdAdaptiveModelStack.EndFileLoad();
		Assert.That(SdAdaptiveModelStack.HasPendingUserCheckpoint, Is.False);

		Assert.That(SdAdaptiveModelStack.ApplyForUserCheckpointPick("anima-base-v1.0"), Is.False);
		Assert.That(SdAdaptiveModelStack.HasPendingUserCheckpoint, Is.True);
		Assert.That(SdAdaptiveModelStack.UserHeldStackBeforeApply, Is.False);
		Assert.That(SdAdaptiveModelStack.TryApplyStartupDefaults(), Is.False);
		Assert.That(SdAdaptiveModelStack.HasPendingUserCheckpoint, Is.True);
		Assert.That(SdAdaptiveModelStack.SiloFlagForSave(), Is.True);
	}

	[Test]
	public void ModuleTable_TrustsTheHeaderOverAKleinFilename(){
		ForgeNeoCheckpointRouter.SetTestKeys("flux-2-klein-4b", new[] {
			"blocks.0.mlp.layer1.weight",
			"llm_adapter.blocks.0.cross_attn.q_proj.weight",
		});
		Assert.That(SD_OptionsPacket.CheckpointNeedsKleinModules("flux-2-klein-4b"), Is.False);
		Assert.That(SdCheckpointModuleTable.TryResolve("flux-2-klein-4b", out var namedKlein), Is.True);
		Assert.That(namedKlein.VaeModule, Is.EqualTo(SD_OptionsPacket.Krea2VaeModule));
		Assert.That(namedKlein.TextEncoderModule, Is.EqualTo(""));

		ForgeNeoCheckpointRouter.SetTestKeys("custom-checkpoint", new[] {
			"txtfusion.projector.weight",
		});
		Assert.That(SdCheckpointModuleTable.TryResolve("custom-checkpoint", out var krea), Is.True);
		Assert.That(krea.VaeModule, Is.EqualTo(SD_OptionsPacket.Krea2VaeModule));
		Assert.That(krea.ResolveOutboundVae("Automatic"), Is.EqualTo(SD_OptionsPacket.Krea2VaeModule));
		Assert.That(krea.ResolveOutboundVae("ae.safetensors"), Is.EqualTo("ae.safetensors"));
		Assert.That(krea.ResolveOutboundVae("flux2_klein_4b_vae.safetensors"),
			Is.EqualTo(SD_OptionsPacket.Krea2VaeModule));
		Assert.That(SD_OptionsPacket.CheckpointNeedsKleinModules("notklein-flux2"), Is.False);

		ForgeNeoCheckpointRouter.SetTestKeys("flux-2-klein-4b", new[] {
			"double_blocks.0.img_attn.norm.key_norm.scale",
			"img_in.weight",
			"double_stream_modulation_img.lin.weight",
		});
		Assert.That(SdCheckpointModuleTable.TryResolve("flux-2-klein-4b", out var klein), Is.True);
		Assert.That(klein.TextEncoderModule, Is.EqualTo(SD_OptionsPacket.KleinTextEncoderModule));
		Assert.That(klein.ResolveOutboundVae("None"), Is.EqualTo(SD_OptionsPacket.KleinVaeModule));
		Assert.That(klein.ResolveOutboundVae("flux2_klein_4b_vae.safetensors"),
			Is.EqualTo("flux2_klein_4b_vae.safetensors"));

		Assert.That(SdCheckpointModuleTable.TryResolve("flux1-dev-kontext_fp8_scaled", out var kontext), Is.True);
		Assert.That(kontext.AdditionalModules, Is.EqualTo(new[] {
			SD_OptionsPacket.Flux1ClipModule,
			SD_OptionsPacket.Flux1T5Module,
			SD_OptionsPacket.Flux1VaeModule,
		}));
		Assert.That(kontext.ResolveOutboundVae("Automatic"), Is.EqualTo(SD_OptionsPacket.Flux1VaeModule));
		Assert.That(kontext.ResolveOutboundVae("ae.safetensors"), Is.EqualTo("ae.safetensors"));
		Assert.That(SdCheckpointModuleTable.TryResolve("juggernautXL_ragnarokBy", out _), Is.False);

		var renamed = new[] {
			new SdForgeExternalModules.ListedModule("t5xxl.safetensors", SdForgeExternalModules.ModuleKind.ClipL),
			new SdForgeExternalModules.ListedModule("clip_l.safetensors", SdForgeExternalModules.ModuleKind.VaeSdxl),
			new SdForgeExternalModules.ListedModule("notes.safetensors", SdForgeExternalModules.ModuleKind.T5),
			new SdForgeExternalModules.ListedModule("export.safetensors", SdForgeExternalModules.ModuleKind.VaeFlux1),
		};
		Assert.That(SdCheckpointModuleTable.TryResolve("flux1-dev-kontext_fp8_scaled", renamed, out var picked), Is.True);
		Assert.That(picked.AdditionalModules, Is.EqualTo(new[] {
			"t5xxl.safetensors", "notes.safetensors", "export.safetensors",
		}));
		Assert.That(SdForgeExternalModules.Classify(
			new[] { "text_model.encoder.layers.11.layer_norm1.weight" },
			null, out _), Is.EqualTo(SdForgeExternalModules.ModuleKind.ClipL));
		Assert.That(SdForgeExternalModules.Classify(
			new[] { "encoder.block.0.layer.0.SelfAttention.k.weight" },
			null, out _), Is.EqualTo(SdForgeExternalModules.ModuleKind.T5));
		Assert.That(SdForgeExternalModules.Classify(
			new[] { "decoder.mid.block_1.norm1.weight" },
			null, out _), Is.EqualTo(SdForgeExternalModules.ModuleKind.VaeFlux1));

		ForgeNeoCheckpointRouter.SetTestKeys("bundled-flux", new[] {
			"double_blocks.0.img_attn.norm.key_norm.scale",
			"img_in.weight",
			"text_encoders.clip_l.transformer.text_model.final_layer_norm.weight",
			"text_encoders.t5xxl.transformer.encoder.final_layer_norm.weight",
			"vae.decoder.conv_in.weight",
		});
		Assert.That(SdCheckpointModuleTable.TryResolve("bundled-flux", out _), Is.False);

		ForgeNeoCheckpointRouter.SetTestKeys("anima-base", new[] {
			"blocks.0.mlp.layer1.weight",
			"llm_adapter.blocks.0.cross_attn.q_proj.weight",
		});
		Assert.That(SdCheckpointModuleTable.TryResolve("anima-base", out var animaUnread), Is.True);
		Assert.That(animaUnread.TextEncoderModule, Is.EqualTo(""));
		Assert.That(animaUnread.VaeModule, Is.EqualTo(SD_OptionsPacket.Krea2VaeModule));
		Assert.That(animaUnread.ResolveOutboundVae("Automatic"), Is.EqualTo(SD_OptionsPacket.Krea2VaeModule));
		string vaeSrc = System.IO.File.ReadAllText(System.IO.Path.Combine(
			UnityEngine.Application.dataPath, "_gm", "Features", "StableDiffusion", "Input Panel", "SD_VAE.cs"));
		Assert.That(vaeSrc, Does.Contain("TryListInstalled"));
		var animaFiles = new[] {
			new SdForgeExternalModules.ListedModule("renamed.safetensors", SdForgeExternalModules.ModuleKind.Qwen3, 2560),
			new SdForgeExternalModules.ListedModule("also_renamed.safetensors", SdForgeExternalModules.ModuleKind.Qwen3, 1024),
			new SdForgeExternalModules.ListedModule("vae_renamed.safetensors", SdForgeExternalModules.ModuleKind.VaeQwen),
		};
		Assert.That(SdCheckpointModuleTable.TryResolve("anima-base", animaFiles, out var anima), Is.True);
		Assert.That(anima.TextEncoderModule, Is.EqualTo("also_renamed.safetensors"));
		Assert.That(anima.VaeModule, Is.EqualTo("vae_renamed.safetensors"));
		Assert.That(anima.ResolveOutboundVae("Automatic"), Is.EqualTo("vae_renamed.safetensors"));
		var animaTextFolder = new[] {
			new SdForgeExternalModules.ListedModule("qwen_wide.safetensors", SdForgeExternalModules.ModuleKind.Qwen3, 2560),
			new SdForgeExternalModules.ListedModule("qwen_vl.safetensors", SdForgeExternalModules.ModuleKind.Qwen3Vl, 2560),
		};
		Assert.That(SdCheckpointModuleTable.TryAnimaMissingTextEncoderMessage(
			"anima-base-v1.0", animaTextFolder, out string animaMissing), Is.True);
		Assert.That(animaMissing, Does.Contain("not an error"));
		Assert.That(animaMissing, Does.Contain("1024"));
		Assert.That(SdCheckpointModuleTable.TryAnimaMissingTextEncoderMessage(
			"anima-base-v1.0", null, out _), Is.False);
		Assert.That(SdCheckpointModuleTable.TryAnimaMissingTextEncoderMessage(
			"flux1-dev", animaTextFolder, out _), Is.False);
		Assert.That(SdCheckpointModuleTable.TryAnimaMissingTextEncoderMessage(
			"anima-base-v1.0",
			new[] { new SdForgeExternalModules.ListedModule("qwen_06.safetensors", SdForgeExternalModules.ModuleKind.Qwen3, 1024) },
			out _), Is.False);
		ForgeNeoCheckpointRouter.SetTestKeys("anima-bundled", new[] {
			"blocks.0.mlp.layer1.weight",
			"llm_adapter.blocks.0.cross_attn.q_proj.weight",
			"text_encoders.qwen3_06b.transformer.model.layers.0.weight",
		});
		Assert.That(SdCheckpointModuleTable.TryAnimaMissingTextEncoderMessage(
			"anima-bundled", animaTextFolder, out _), Is.False);
		string hubSrc = System.IO.File.ReadAllText(System.IO.Path.Combine(
			UnityEngine.Application.dataPath, "_gm", "Features", "StableDiffusion", "StableDiffusion_Hub.cs"));
		Assert.That(hubSrc, Does.Contain("TryAnimaMissingTextEncoderMessage"));
		Assert.That(hubSrc, Does.Contain("Anima is loading"));
		string modelsSrc = System.IO.File.ReadAllText(System.IO.Path.Combine(
			UnityEngine.Application.dataPath, "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Neural_Models.cs"));
		Assert.That(modelsSrc, Does.Contain("TryAnimaMissingTextEncoderMessage"));
		Assert.That(modelsSrc, Does.Contain("animaWaiting"));
		Assert.That(modelsSrc, Does.Contain("CheckpointFileIsUnsupportedFlux2Width(safe)"));
		string optionsSrc = System.IO.File.ReadAllText(System.IO.Path.Combine(
			UnityEngine.Application.dataPath, "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Options_Fetcher.cs"));
		Assert.That(optionsSrc, Does.Contain("animaOmitted"));
		Assert.That(SD_Neural_Models.CheckpointStemsMatch(
			"anima-base-v1.0", "models/Stable-diffusion/anima-base-v1.0.safetensors"), Is.True);
		Assert.That(SD_Neural_Models.CheckpointStemsMatch("anima-base-v1.0", "flux1-dev-fp8"), Is.False);
		Assert.That(SdCheckpointModuleTable.TryResolve("qwen-image", out var qwenUnread), Is.True);
		Assert.That(qwenUnread.VaeModule, Is.EqualTo(SD_OptionsPacket.Krea2VaeModule));
		Assert.That(qwenUnread.TextEncoderModule, Is.EqualTo(SD_OptionsPacket.Krea2TextEncoderModule));

		var ditFiles = new[] {
			new SdForgeExternalModules.ListedModule("qwen_wide.safetensors", SdForgeExternalModules.ModuleKind.Qwen3, 2560),
			new SdForgeExternalModules.ListedModule("qwen_narrow.safetensors", SdForgeExternalModules.ModuleKind.Qwen3, 1024),
			new SdForgeExternalModules.ListedModule("ae_renamed.safetensors", SdForgeExternalModules.ModuleKind.VaeFlux1),
			new SdForgeExternalModules.ListedModule("qwen_vae.safetensors", SdForgeExternalModules.ModuleKind.VaeQwen),
		};
		Assert.That(SdCheckpointModuleTable.TryResolve("Z-Image-Turbo.safetensors", ditFiles, out var zimage), Is.True);
		Assert.That(zimage.TextEncoderModule, Is.EqualTo("qwen_wide.safetensors"));
		Assert.That(zimage.VaeModule, Is.EqualTo("ae_renamed.safetensors"));
		Assert.That(SdCheckpointModuleTable.TryResolve("Neta-Lumina-v1.safetensors", ditFiles, out var lumina), Is.True);
		Assert.That(lumina.VaeModule, Is.EqualTo("ae_renamed.safetensors"));
		Assert.That(lumina.TextEncoderModule, Is.EqualTo(""));

		var flux2Keys = new[] {
			"double_blocks.0.img_attn.norm.key_norm.scale",
			"img_in.weight",
			"double_stream_modulation_img.lin.weight",
		};
		var qwenFiles = new[] {
			new SdForgeExternalModules.ListedModule("small.safetensors", SdForgeExternalModules.ModuleKind.Qwen3, 2560),
			new SdForgeExternalModules.ListedModule("large.safetensors", SdForgeExternalModules.ModuleKind.Qwen3, 4096),
		};
		ForgeNeoCheckpointRouter.SetTestKeys("studio-klein", flux2Keys,
			new Dictionary<string, int> { { "img_in.weight", 4096 } });
		Assert.That(SdCheckpointModuleTable.TryResolve("studio-klein", qwenFiles, out var wide), Is.True);
		Assert.That(wide.TextEncoderModule, Is.EqualTo("large.safetensors"));

		ForgeNeoCheckpointRouter.SetTestKeys("flux-2-klein-9b", flux2Keys,
			new Dictionary<string, int> { { "model.diffusion_model.img_in.weight", 3072 } });
		Assert.That(SdCheckpointModuleTable.TryResolve("flux-2-klein-9b", qwenFiles, out var narrow), Is.True);
		Assert.That(narrow.TextEncoderModule, Is.EqualTo("small.safetensors"));

		ForgeNeoCheckpointRouter.SetTestKeys("chroma-hd", new[] {
			"double_blocks.0.img_attn.norm.key_norm.scale",
			"img_in.weight",
			"distilled_guidance_layer.norms.0.scale",
		});
		Assert.That(SdCheckpointModuleTable.TryResolve("chroma-hd", out var chroma), Is.True);
		Assert.That(chroma.AdditionalModules, Is.EqualTo(new[] {
			SD_OptionsPacket.Flux1T5Module,
			SD_OptionsPacket.Flux1VaeModule,
		}));

		ForgeNeoCheckpointRouter.ClearTestKeys();
		Assert.That(SD_OptionsPacket.CheckpointNeedsKleinModules("flux-2-klein-4b"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointNeedsKleinModules("flux2-dev"), Is.False);
	}

	[Test]
	public void RecipeSampler_DoesNotBindEulerToEulerA(){
		Assert.That(SdAdaptiveModelStack.FindExactCatalogName(new[] { "Euler a", "Euler" }, "Euler"), Is.EqualTo(1));
		Assert.That(SdAdaptiveModelStack.FindExactCatalogName(new[] { "Euler a" }, "Euler"), Is.EqualTo(-1));
		Assert.That(SdAdaptiveModelStack.CatalogLooksLive(1, "Diffusion Model Not Yet Connected"), Is.False);
		Assert.That(SdAdaptiveModelStack.CatalogLooksLive(2, "Euler"), Is.True);
	}

	[Test]
	public void Anima_KeepsTheQwenImageVae(){
		Assert.That(SdAdaptiveModelStack.VaeIsForeignToCheckpoint(
			"qwen_image_vae.safetensors", "anima-base-v1.0"), Is.False);
		Assert.That(SdAdaptiveModelStack.VaeIsForeignToCheckpoint(
			"qwen_image_vae.safetensors", "krea2_turbo_fp8_scaled"), Is.False);
		Assert.That(SdAdaptiveModelStack.VaeIsForeignToCheckpoint(
			"qwen_image_vae.safetensors", "flux1-dev-fp8"), Is.True);
		Assert.That(SdAdaptiveModelStack.VaeIsForeignToCheckpoint(
			"ae.safetensors", "anima-base-v1.0"), Is.True);
		Assert.That(SdAdaptiveModelStack.VaeIsForeignToCheckpoint(
			"ae.safetensors", "flux1-dev-fp8"), Is.False);
		Assert.That(SdAdaptiveModelStack.VaeIsForeignToCheckpoint(
			"ae.safetensors", "krea2_turbo_fp8_scaled"), Is.True);
		Assert.That(SdAdaptiveModelStack.VaeIsForeignToCheckpoint(
			"ae.safetensors", "Z-Image-Turbo.safetensors"), Is.False);
		var anima = SdAdaptiveModelStack.Recommend("anima-base-v1.0");
		Assert.That(anima.Steps, Is.EqualTo(20));
		Assert.That(anima.Cfg, Is.EqualTo(4f));
		Assert.That(anima.Sampler, Is.EqualTo("Euler"));
	}

	[Test]
	public void Flux2HiddenSize_SelectsKleinModulesWithoutTheFilename(){
		Assert.That(SD_OptionsPacket.CheckpointNeedsKleinModules("flux2-dev"), Is.False);
		string[] flux2Keys = {
			"double_blocks.0.img_attn.norm.key_norm.scale",
			"img_in.weight",
			"double_stream_modulation_img.lin.weight",
		};
		ForgeNeoCheckpointRouter.SetTestKeys("renamed-stack", flux2Keys,
			new Dictionary<string, int> { { "txt_in.weight", 3072 } });
		Assert.That(SD_OptionsPacket.CheckpointNeedsKleinModules("renamed-stack"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksFlux2Dev("renamed-stack"), Is.False);
		Assert.That(SD_OptionsPacket.CheckpointFileIsUnsupportedFlux2Width("renamed-stack"), Is.False);
		Assert.That(SdGenArtMeshRouting.AllowsGenArtWithoutControlNetUnit("renamed-stack"), Is.True);
		Assert.That(SdCheckpointModuleTable.TryResolve("renamed-stack", out var klein4), Is.True);
		Assert.That(klein4.TextEncoderModule, Is.EqualTo(SD_OptionsPacket.KleinTextEncoderModule));
		Assert.That(klein4.VaeModule, Is.EqualTo(SD_OptionsPacket.KleinVaeModule));

		ForgeNeoCheckpointRouter.SetTestKeys("renamed-stack", flux2Keys,
			new Dictionary<string, int> { { "txt_in.weight", 6144 } });
		Assert.That(SD_OptionsPacket.CheckpointNeedsKleinModules("renamed-stack"), Is.False);
		Assert.That(SD_OptionsPacket.CheckpointFileIsUnsupportedFlux2Width("renamed-stack"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksFlux2Dev("renamed-stack"), Is.True);
	}

	[Test]
	public void Tooltips_KontextStackMentionsAeEulerSimple(){
		const string ckpt = "flux1-dev-kontext_fp8_scaled";
		string model = SdAdaptiveStackTooltips.Model(ckpt);
		string vae = SdAdaptiveStackTooltips.Vae(ckpt);
		string sampler = SdAdaptiveStackTooltips.Sampler(ckpt);
		string scheduler = SdAdaptiveStackTooltips.Scheduler(ckpt);
		Assert.That(model, Does.Contain("Kontext"));
		Assert.That(model, Does.Contain("Euler"));
		Assert.That(model, Does.Contain("Simple"));
		Assert.That(model, Does.Contain("ae.safetensors"));
		Assert.That(model, Does.Contain("CFG 1"));
		Assert.That(model, Does.Not.Contain("SD 1.5"));
		Assert.That(vae, Does.Contain("ae.safetensors"));
		Assert.That(vae, Does.Contain("Kontext"));
		Assert.That(sampler, Does.Contain("Euler"));
		Assert.That(sampler, Does.Contain("Karras"));
		Assert.That(scheduler, Does.Contain("Simple").IgnoreCase);
		Assert.That(scheduler, Does.Contain("Karras"));
		Assert.That(SdAdaptiveStackTooltips.RefreshTip, Does.Contain("rescan"));
	}

	[Test]
	public void Tooltips_BindTargetsCaptionLabelNotOnlyDropdownRoot(){
		string src = System.IO.File.ReadAllText(System.IO.Path.Combine(
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel",
			"SdAdaptiveStackTooltips.cs"));
		Assert.That(src, Does.Contain("GetComponentInChildren<CanShowTooltip_UI>"));
		Assert.That(src, Does.Contain("Find(\"Label\")"));
	}

	[Test]
	public void Tooltips_SdxlStillNamesXlControlNet(){
		string model = SdAdaptiveStackTooltips.Model("juggernautXL_ragnarokBy");
		Assert.That(model, Does.Contain("SDXL"));
		Assert.That(model, Does.Contain("XL depth"));
		Assert.That(SdAdaptiveStackTooltips.Sampler("juggernautXL_ragnarokBy"), Does.Contain("DPM++ 2M"));
	}

	[Test]
	public void Recommend_Krea2UsesEightSteps(){
		var r = SdAdaptiveModelStack.Recommend("krea2_turbo_fp8_scaled");
		Assert.That(r.Steps, Is.EqualTo(8));
		Assert.That(r.Cfg, Is.EqualTo(1f));
		Assert.That(r.VaeContains, Does.Contain("qwen_image"));
	}
}
