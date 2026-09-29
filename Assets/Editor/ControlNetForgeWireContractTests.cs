using System.IO;
using NUnit.Framework;
using spz;

public sealed class ControlNetForgeWireContractTests {
	[Test]
	public void FluxUnion_ViewportDepth_MatchesSdxlBakedDepthPlusUnionType(){
		var req = new ControlNetForgeWire.WireRequest {
			checkpointName = "flux1-schnell-fp8.safetensors",
			controlNetModelName = "FLUX.1-dev-ControlNet-Union-Pro.safetensors",
			whatToSend = WhatImageToSend_CTRLNET.Depth,
			uiPreprocessorModule = "depth_midas",
		};
		var r = ControlNetForgeWire.Resolve(req);
		Assert.That(r.family, Is.EqualTo(ControlNetForgeWire.WireFamily.UnionMultimode));
		Assert.That(r.module, Is.EqualTo("None"));
		Assert.That(r.unionControlType, Is.EqualTo("Depth"));
	}

	[Test]
	public void ClassicSd15_Depth_UsesUiPreprocessor(){
		var req = new ControlNetForgeWire.WireRequest {
			checkpointName = "realisticvisionv51_v51vae.safetensors",
			controlNetModelName = "control_v11f1p_sd15_depth",
			whatToSend = WhatImageToSend_CTRLNET.Depth,
			uiPreprocessorModule = "depth_midas",
		};
		var r = ControlNetForgeWire.Resolve(req);
		Assert.That(r.family, Is.EqualTo(ControlNetForgeWire.WireFamily.ClassicSd15OrXl));
		Assert.That(r.module, Is.EqualTo("depth_midas"));
		Assert.That(r.unionControlType, Is.Null);
	}

	[Test]
	public void FluxDedicated_Depth_ForcesNoneModule(){
		var req = new ControlNetForgeWire.WireRequest {
			checkpointName = "flux1-dev-fp8.safetensors",
			controlNetModelName = "XLabs-AI/flux-controlnet-depth-v3",
			whatToSend = WhatImageToSend_CTRLNET.Depth,
			uiPreprocessorModule = "depth_anything_v2",
		};
		var r = ControlNetForgeWire.Resolve(req);
		Assert.That(r.family, Is.EqualTo(ControlNetForgeWire.WireFamily.FluxDedicated));
		Assert.That(r.module, Is.EqualTo("None"));
		Assert.That(r.unionControlType, Is.Null);
	}

	[Test]
	public void FluxUnion_ContentCam_InfersDepthUnionAndPreprocessor(){
		var req = new ControlNetForgeWire.WireRequest {
			checkpointName = "flux1-dev-fp8.safetensors",
			controlNetModelName = "FLUX.1-dev-ControlNet-Union-Pro",
			whatToSend = WhatImageToSend_CTRLNET.ContentCam,
			uiPreprocessorModule = "None",
		};
		var r = ControlNetForgeWire.Resolve(req);
		Assert.That(r.unionControlType, Is.EqualTo("Depth"));
		Assert.That(r.module, Is.EqualTo("depth_anything_v2"));
	}

	[Test]
	public void SdxlUnion_ViewportDepth_SetsUnionControlType(){
		Assert.That(ControlNetForgeWire.ControlNetModelLooksSdxlUnion(
			"controlnet_sdxl_union_promax"), Is.True);
		var r = ControlNetForgeWire.Resolve(new ControlNetForgeWire.WireRequest {
			checkpointName = "juggernautXL_ragnarokBy.safetensors",
			controlNetModelName = "controlnet_sdxl_union_promax",
			whatToSend = WhatImageToSend_CTRLNET.Depth,
			uiPreprocessorModule = "depth_midas",
		});
		Assert.That(r.family, Is.EqualTo(ControlNetForgeWire.WireFamily.UnionMultimode));
		Assert.That(r.unionControlType, Is.EqualTo("Depth"));
		Assert.That(r.module, Is.EqualTo("None"));
	}

	[Test]
	public void Union_ContentCam_CannyPreprocessor_PicksCannyModule(){
		var r = ControlNetForgeWire.Resolve(new ControlNetForgeWire.WireRequest {
			checkpointName = "flux1-dev-fp8.safetensors",
			controlNetModelName = "FLUX.1-dev-ControlNet-Union-Pro",
			whatToSend = WhatImageToSend_CTRLNET.ContentCam,
			uiPreprocessorModule = "canny",
		});
		Assert.That(r.unionControlType, Is.EqualTo("Canny"));
		Assert.That(r.module, Is.EqualTo("canny"));
	}

	[Test]
	public void PayloadType_ExposesUnionControlTypeField(){
		string path = Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Serialization", "SD_JSON_Payloads.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("union_control_type"));
		Assert.That(src, Does.Contain("NullValueHandling.Ignore"));
	}

	[Test]
	public void UnitUi_UsesControlNetForgeWire(){
		string path = Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("ControlNetForgeWire.Resolve"));
		Assert.That(src, Does.Not.Contain("forceUnionModuleNone"));
	}
}
