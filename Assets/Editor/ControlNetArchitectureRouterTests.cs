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
	public void ClassicCldmKeys_AreNotInstantX(){
		var arch = ControlNetArchitecture.ClassifyFromKeys(new[] {
			"zero_convs.0.0.weight",
			"input_hint_block.0.weight",
		});
		Assert.That(arch.kind, Is.EqualTo(ControlNetArchitecture.Kind.ClassicCldm));
		Assert.That(arch.IsInstantXFlux, Is.False);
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
		string wire = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetForgeWire.cs"));
		Assert.That(wire, Does.Contain("ControlNetArchitectureRouter.WireFamilyFor"));
		string unit = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs"));
		Assert.That(unit, Does.Contain("keepFlux1DepthControl"));
		Assert.That(unit, Does.Contain("ControlNetArchitectureRouter.IsFlux1AlwaysOnCandidate(cnModel)"));
		Assert.That(unit, Does.Contain("InstantX Flux ControlNet needs a FLUX.1 checkpoint"));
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
