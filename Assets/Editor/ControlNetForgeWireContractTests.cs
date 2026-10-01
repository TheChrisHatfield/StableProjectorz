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
		Assert.That(r.typeFilter, Is.EqualTo("Depth"),
			"Forge Neo convert_control_type reads type_filter, not union_control_type. InstantX depth index remap is Forge-side.");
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
		Assert.That(r.typeFilter, Is.Null);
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
	public void FluxReduxAndIpAdapter_AreNotDedicatedControlNet(){
		Assert.That(ControlNetForgeWire.ControlNetModelLooksFluxDedicated(
			"FLUX.1-Redux-dev.safetensors"), Is.False);
		Assert.That(ControlNetForgeWire.ControlNetModelLooksFluxDedicated(
			"ip-adapter-flux.safetensors"), Is.False);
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
		Assert.That(r.typeFilter, Is.EqualTo("Depth"));
		Assert.That(r.module, Is.EqualTo("depth_anything_v2"));
	}

	[Test]
	public void UnionTypeFilter_MatchesNeoConvertControlTypeSubstrings(){
		Assert.That(ControlNetForgeWire.ToForgeNeoTypeFilter("Canny"), Is.EqualTo("Canny"));
		Assert.That(ControlNetForgeWire.ToForgeNeoTypeFilter("OpenPose"), Is.EqualTo("OpenPose"));
		Assert.That(ControlNetForgeWire.ToForgeNeoTypeFilter("Scribble"), Is.EqualTo("SoftEdge"));
	}

	[Test]
	public void AnimaLlLite_Depth_ForcesNoneModule(){
		try {
			ControlNetArchitectureRouter.SetTestKeys("anima-lllite.safetensors", new[] {
				"lllite_dit.blocks.0.weight",
			});
			var r = ControlNetForgeWire.Resolve(new ControlNetForgeWire.WireRequest {
				checkpointName = "Anima-2B.safetensors",
				controlNetModelName = "anima-lllite.safetensors",
				whatToSend = WhatImageToSend_CTRLNET.Depth,
				uiPreprocessorModule = "depth_midas",
			});
			Assert.That(r.family, Is.EqualTo(ControlNetForgeWire.WireFamily.ClassicSd15OrXl));
			Assert.That(r.module, Is.EqualTo("None"));
			Assert.That(r.note, Is.EqualTo("anima_baked_depth"));
		} finally {
			ControlNetArchitectureRouter.ClearTestKeys();
		}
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
		Assert.That(r.typeFilter, Is.EqualTo("Depth"));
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
		Assert.That(src, Does.Contain("type_filter"));
		Assert.That(src, Does.Contain("NullValueHandling.Ignore"));
	}

	[Test]
	public void ApplyWireToArgs_FluxUnionDepth_SetsTypeFilter(){
		var args = new ControlNetUnit_NetworkArgs { module = "depth_midas" };
		ControlNetForgeWire.ApplyWireToArgs(args, new ControlNetForgeWire.WireRequest {
			checkpointName = "flux1-dev-fp8.safetensors",
			controlNetModelName = "FLUX.1-dev-ControlNet-Union-Pro",
			whatToSend = WhatImageToSend_CTRLNET.Depth,
			uiPreprocessorModule = "depth_midas",
		});
		Assert.That(args.module, Is.EqualTo("None"));
		Assert.That(args.type_filter, Is.EqualTo("Depth"));
		Assert.That(args.union_control_type, Is.EqualTo("Depth"));
	}

	[Test]
	public void Union_NullMode_DefaultsTypeFilterToDepth(){
		Assert.That(ControlNetForgeWire.ToForgeNeoTypeFilter(null), Is.EqualTo("Depth"));
		Assert.That(ControlNetForgeWire.ToForgeNeoTypeFilter(""), Is.EqualTo("Depth"));
	}

	[Test]
	public void NetworkArgs_JsonIncludesTypeFilter_OmitsWhenNull(){
		var with = new ControlNetUnit_NetworkArgs {
			model = "FLUX.1-dev-ControlNet-Union-Pro",
			module = "None",
			type_filter = "Depth",
			image = "abc",
		};
		string json = Newtonsoft.Json.JsonConvert.SerializeObject(with);
		Assert.That(json, Does.Contain("\"type_filter\":\"Depth\""));
		var classic = new ControlNetUnit_NetworkArgs {
			model = "control_v11f1p_sd15_depth",
			module = "depth_midas",
			type_filter = null,
			image = "abc",
		};
		string json2 = Newtonsoft.Json.JsonConvert.SerializeObject(classic);
		Assert.That(json2, Does.Not.Contain("type_filter"));
	}

	[Test]
	public void UnitUi_UsesControlNetForgeWire(){
		string path = Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("ControlNetForgeWire.Resolve"));
		Assert.That(src, Does.Contain("type_filter = wire.typeFilter"));
		Assert.That(src, Does.Not.Contain("forceUnionModuleNone"));
		string list = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs"));
		Assert.That(list, Does.Contain("CollectLiveUnitWirePreview"));
		string agent = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AgentBridge", "SPZ_Agent_Tools.cs"));
		Assert.That(agent, Does.Contain("controlnet_units"));
	}
}
