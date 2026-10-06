using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using spz;

public sealed class SdGenArtMeshRoutingTests {

	[TearDown]
	public void TearDown(){
		ControlNetArchitectureRouter.ClearTestKeys();
		ForgeNeoCheckpointRouter.ClearTestKeys();
	}

	[Test]
	public void Sdxl_IsSubjectScaleCoupled_WithClassicDepthPath(){
		var p = SdGenArtMeshRouting.Resolve("juggernautXL_ragnarokBy.safetensors");
		Assert.That(p.MeshDepthPath, Is.EqualTo(GenArtMeshDepthPath.SdxlClassicDepth));
		Assert.That(p.SubjectScaleCoupledToViewport, Is.True);
		Assert.That(p.IndependentSubjectScale, Is.False);
		Assert.That(p.RequiresMeshControlNetCatalog, Is.True);
	}

	[Test]
	public void Flux1Dev_IsIndependentSubjectScale_UnionPath(){
		var p = SdGenArtMeshRouting.Resolve("flux1-dev-fp8.safetensors");
		Assert.That(p.MeshDepthPath, Is.EqualTo(GenArtMeshDepthPath.Flux1UnionDepth));
		Assert.That(p.SubjectScaleCoupledToViewport, Is.False);
		Assert.That(p.IndependentSubjectScale, Is.True);
		Assert.That(p.RequiresMeshControlNetCatalog, Is.True);
	}

	[Test]
	public void Krea2_HeaderKeys_DiTWithoutMeshCn_NotSdxlCoupled(){
		ForgeNeoCheckpointRouter.SetTestKeys("random-dump.safetensors", new List<string> {
			"txtfusion.projector.weight",
			"blocks.0.attn.wq.weight",
		});
		var p = SdGenArtMeshRouting.Resolve("random-dump.safetensors");
		Assert.That(p.MeshDepthPath, Is.EqualTo(GenArtMeshDepthPath.DiTWithoutForgeMeshCn));
		Assert.That(p.BypassesForgeMeshControlNet, Is.True);
		Assert.That(p.SubjectScaleCoupledToViewport, Is.False);
		Assert.That(p.UsesGenResolutionMeshDepth, Is.False);
	}

	[Test]
	public void Img2ImgDepthPlate_IsOneRoute_NotAPerModelPayloadBranch(){
		var plate = new GenArtMeshRoutingProfile(
			GenArtMeshDepthPath.Krea2DepthLoRA,
			ForgeNeoUnetArchitecture.Kind.Unknown,
			subjectScaleCoupledToViewport: false,
			usesGenResolutionMeshDepth: true,
			"test");
		Assert.That(plate.UsesImg2ImgDepthPlate, Is.True);
		Assert.That(plate.AcceptsExtraReferenceImage, Is.True);
		Assert.That(plate.RequiresMeshControlNetCatalog, Is.False);
		var union = new GenArtMeshRoutingProfile(
			GenArtMeshDepthPath.Flux1UnionDepth,
			ForgeNeoUnetArchitecture.Kind.Unknown,
			subjectScaleCoupledToViewport: false,
			usesGenResolutionMeshDepth: true,
			"test");
		Assert.That(union.UsesImg2ImgDepthPlate, Is.False);
		Assert.That(SdGenArtMeshRouting.IsImg2ImgDepthPlatePath(GenArtMeshDepthPath.Krea2DepthLoRA), Is.True);
		Assert.That(SdGenArtMeshRouting.IsImg2ImgDepthPlatePath(GenArtMeshDepthPath.KleinStructureChannel), Is.False);
	}

	[Test]
	public void Krea2DepthLoRA_ForgeOnlyLoadsFromLoraFolder(){
		Assert.That(SD_Krea2DepthChannel.ForgeLoadsLoRAFromSubdir("Lora"), Is.True);
		Assert.That(SD_Krea2DepthChannel.ForgeLoadsLoRAFromSubdir("loras"), Is.True);
		Assert.That(SD_Krea2DepthChannel.ForgeLoadsLoRAFromSubdir("models/Lora"), Is.True);
		Assert.That(SD_Krea2DepthChannel.ForgeLoadsLoRAFromSubdir("ControlNet/Krea2"), Is.False);
	}

	[Test]
	public void Krea2DepthLoRA_FileLivesUnderModels(){
		string rel = SD_Krea2DepthChannel.FileUnderModels("Lora", SD_Krea2DepthChannel.DepthLoRAFileName);
		Assert.That(rel.Replace('\\', '/'), Is.EqualTo("models/Lora/depth-control-lora.safetensors"));
		string cn = SD_Krea2DepthChannel.FileUnderModels("ControlNet/Krea2", SD_Krea2DepthChannel.DepthLoRAFileName);
		Assert.That(cn.Replace('\\', '/'), Is.EqualTo("models/ControlNet/Krea2/depth-control-lora.safetensors"));
	}

	[Test]
	public void Krea2ColorInpaint_KeepsSoftInpaint(){
		string src = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs"));
		Assert.That(src, Does.Contain("!StableDiffusion_Hub.IsKrea2DepthGenArt()"));
		Assert.That(src, Does.Not.Contain("!StableDiffusion_Hub.IsActiveCheckpointKrea2()"));
		Assert.That(src, Does.Contain("Soft Inpaint skipped on Krea-2 (depth init is not a color plate)."));
		Assert.That(src, Does.Contain("SD_Krea2DepthChannel.TryAttachReferenceImage"));
	}

	[Test]
	public void Krea2DepthLoRA_AcceptsWebUiRootAndModelsRoot(){
		string file = SD_Krea2DepthChannel.DepthLoRAFileName;
		string[] fromRoot = SD_Krea2DepthChannel.CandidateWeightPaths(@"E:\neo", "Lora", file);
		Assert.That(fromRoot.Length, Is.EqualTo(1));
		Assert.That(fromRoot[0].Replace('\\', '/'), Is.EqualTo("E:/neo/models/Lora/" + file));
		string[] fromModels = SD_Krea2DepthChannel.CandidateWeightPaths(@"E:\neo\models", "Lora", file);
		Assert.That(fromModels.Length, Is.EqualTo(2));
		Assert.That(fromModels[1].Replace('\\', '/'), Is.EqualTo("E:/neo/models/Lora/" + file));
	}

	[Test]
	public void Krea2DepthLoRA_FindsTheFileInsideALoraSubfolder(){
		SD_Krea2DepthChannel.ClearNamedFileScanCacheForTests();
		string root = Path.Combine(Path.GetTempPath(), "spz-lora-" + Path.GetRandomFileName());
		string nestedDir = Path.Combine(root, "pack");
		Directory.CreateDirectory(nestedDir);
		string nested = Path.Combine(nestedDir, SD_Krea2DepthChannel.DepthLoRAFileName);
		try {
			File.WriteAllBytes(nested, new byte[] { 1 });
			Assert.That(SD_Krea2DepthChannel.TryFindNamedFileUnder(
				root, SD_Krea2DepthChannel.DepthLoRAFileName, out string found), Is.True);
			Assert.That(found, Is.EqualTo(nested));
			Assert.That(SD_Krea2DepthChannel.TryFindNamedFileUnder(
				root, "missing.safetensors", out _), Is.False);
		} finally {
			SD_Krea2DepthChannel.ClearNamedFileScanCacheForTests();
			if (Directory.Exists(root)) Directory.Delete(root, true);
		}
	}

	[Test]
	public void Krea2ColorInpaint_KeepsPaintInsteadOfDepthPlate(){
		Assert.That(SD_Krea2DepthChannel.ShouldUseDepthPlateInit(
			WorkflowRibbon_CurrMode.Inpaint_Color), Is.False);
		Assert.That(SD_Krea2DepthChannel.ShouldUseDepthPlateInit(
			WorkflowRibbon_CurrMode.WhereEmpty), Is.False);
		Assert.That(SD_Krea2DepthChannel.ShouldUseDepthPlateInit(
			WorkflowRibbon_CurrMode.ProjectionsMasking), Is.True);
	}

	[Test]
	public void Krea2DepthPlate_EncodeKeepsGenResolution(){
		TextureTools_SPZ.ChooseImg2ImgEncodeSize(1024, 1024, 512, 512, fitMaskToInit: true, out int w, out int h);
		Assert.That(w, Is.EqualTo(1024));
		Assert.That(h, Is.EqualTo(1024));
		TextureTools_SPZ.ChooseImg2ImgEncodeSize(1024, 1024, 512, 512, fitMaskToInit: false, out int maskW, out int maskH);
		Assert.That(maskW, Is.EqualTo(512));
		Assert.That(maskH, Is.EqualTo(512));
	}

	[Test]
	public void Krea2_UsesFullFrameGenResolutionDepth(){
		Assert.That(UserCameras_MGR.CheckpointWantsIndependentSdDepth("krea2_turbo_fp8_scaled"), Is.True);
		Assert.That(UserCameras_MGR.CheckpointWantsIndependentSdDepth("juggernautXL_ragnarokBy"), Is.False);
		Assert.That(UserCameras_MGR.CheckpointWantsIndependentSdDepth("flux1-dev-fp8"), Is.True);
	}

	[Test]
	public void Krea2DepthDenoise_UsesDefaultWhenRedoIsZero(){
		Assert.That(SD_Krea2DepthChannel.ResolveImg2ImgDenoise(0f), Is.EqualTo(0.45f).Within(0.001f));
		Assert.That(SD_Krea2DepthChannel.ResolveImg2ImgDenoise(0.7f), Is.EqualTo(0.7f).Within(0.001f));
		Assert.That(SD_Krea2DepthChannel.ResolveImg2ImgDenoise(2f), Is.EqualTo(0.85f).Within(0.001f));
	}

	[Test]
	public void Krea2DepthLoRA_ClassifiesFromKeys_AndPairsWithKrea2Checkpoint(){
		ControlNetArchitectureRouter.SetTestKeys("depth-control-lora.safetensors", new List<string> {
			"blocks.0.attn.gate.A",
			"blocks.0.attn.gate.B",
		});
		Assert.That(ControlNetArchitectureRouter.IsKrea2DepthLoRACandidate("depth-control-lora.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"depth-control-lora.safetensors", "Krea-2-Raw.safetensors"), Is.True);
		Assert.That(ControlNetArchitectureRouter.ShouldAutoArmDepth(
			"depth-control-lora.safetensors", "Krea-2-Raw.safetensors"), Is.False);
		Assert.That(ControlNetUnit_Dropdowns.FindPreferredDepthModelIndex(new[] {
			"diffusers_xl_depth_full.safetensors",
			"depth-control-lora.safetensors",
		}, "krea2_turbo_fp8_scaled.safetensors"), Is.EqualTo(-1));
		Assert.That(ControlNetArchitectureRouter.IsFamilyMismatch(
			"depth-control-lora.safetensors", "flux1-dev-fp8.safetensors"), Is.True);
	}

	[Test]
	public void Klein_StructureChannel_GenResWithoutUnionCn(){
		var p = SdGenArtMeshRouting.Resolve("flux-2-klein-4b.safetensors");
		Assert.That(p.MeshDepthPath, Is.EqualTo(GenArtMeshDepthPath.KleinStructureChannel));
		Assert.That(p.UsesKleinStructureChannel, Is.True);
		Assert.That(p.SubjectScaleCoupledToViewport, Is.False);
		Assert.That(p.UsesGenResolutionMeshDepth, Is.True);
	}

	[Test]
	public void Flux1_WithMismatchedCn_DisablesGenResDepthFlag(){
		ControlNetArchitectureRouter.SetTestKeys("Krea-2-depth-controlnet.safetensors", new List<string> {
			"controlnet_x_embedder.weight",
			"controlnet_mode_embedder.weight",
		});
		var p = SdGenArtMeshRouting.Resolve(
			"flux1-dev-fp8.safetensors",
			"Krea-2-depth-controlnet.safetensors");
		Assert.That(p.MeshDepthPath, Is.EqualTo(GenArtMeshDepthPath.Flux1UnionDepth));
		Assert.That(p.UsesGenResolutionMeshDepth, Is.False);
	}

	[Test]
	public void Flux1_WithUnionCn_EnablesGenResDepthFlag(){
		ControlNetArchitectureRouter.SetTestKeys("FLUX.1-dev-ControlNet-Union-Pro.safetensors", new List<string> {
			"controlnet_x_embedder.weight",
			"controlnet_mode_embedder.weight",
		});
		var p = SdGenArtMeshRouting.Resolve(
			"flux1-dev-fp8.safetensors",
			"FLUX.1-dev-ControlNet-Union-Pro.safetensors");
		Assert.That(p.UsesGenResolutionMeshDepth, Is.True);
	}
}
