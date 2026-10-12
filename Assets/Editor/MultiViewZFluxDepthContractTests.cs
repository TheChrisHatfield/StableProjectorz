using System.IO;
using NUnit.Framework;
using spz;

/// <summary>
/// Flux depth stays at the Stable Diffusion width and height.
/// Capture and projector share each camera's perspective-center pin, including
/// Krea / Flux / Anima / Klein. Forcing 0.5 on those checkpoints offset the projection.
/// </summary>
public sealed class MultiViewZFluxDepthContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void DepthCapture_FullFrameWhenOrbitZ_AtSdWidthHeight() {
		string mgr = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs");
		Assert.That(mgr, Does.Contain("vcam._projectionMat_center"));
		Assert.That(mgr, Does.Not.Contain("SdDepthUsesIndependentFullFrame"));
		Assert.That(mgr, Does.Contain("CheckpointLooksInstantXControlNetHost"));
		Assert.That(mgr, Does.Contain("CheckpointLooksAnima"));
		Assert.That(mgr, Does.Contain("CheckpointLooksKrea2"));
		string content = Read("Assets", "_gm", "Features", "Camera", "Content", "Content_UserCamera.cs");
		Assert.That(content, Does.Contain("ShiftViewportCenter_ofProjMat(_camera, _projectionMat_center)"));
		Assert.That(content, Does.Not.Contain("SdDepthUsesIndependentFullFrame"));
		string verts = Read("Assets", "_gm", "Features", "Camera", "VertexColors", "VertexColors_UserCamera.cs");
		Assert.That(verts, Does.Contain("_view_camera_inParent._projectionMat_center"));
		Assert.That(verts, Does.Not.Contain("SdDepthUsesIndependentFullFrame"));
		string depth = Read("Assets", "_gm", "Features", "Camera", "Depth", "Depth_UserCamera.cs");
		Assert.That(depth, Does.Contain("_view_camera_inParent._projectionMat_center"));
		Assert.That(depth, Does.Not.Contain("orbitShowsThisCameraCentered"));
		Assert.That(depth, Does.Not.Contain("SdDepthUsesIndependentFullFrame"));
		Assert.That(mgr, Does.Not.Contain("if (OrbitCaptureHidesExtraViews) return;"));
		Assert.That(mgr, Does.Contain("leaves enabled cameras on the live root"));
		Assert.That(mgr, Does.Contain("OrbitFreeLook && _orbitPresetHold != null"));
		int contentCam = mgr.IndexOf("public void RenderContentCameras", System.StringComparison.Ordinal);
		Assert.That(contentCam, Is.GreaterThan(0));
		string contentBody = mgr.Substring(contentCam, System.Math.Min(1600, mgr.Length - contentCam));
		int strip = contentBody.IndexOf("TemporaryPreventWireframe_onSelected(isPreventWireframe: true)", System.StringComparison.Ordinal);
		int fin = contentBody.IndexOf("finally", System.StringComparison.Ordinal);
		Assert.That(strip, Is.GreaterThan(0));
		Assert.That(fin, Is.GreaterThan(strip));
		Assert.That(contentBody.Substring(fin), Does.Contain("TemporaryPreventWireframe_onSelected(isPreventWireframe: false)"));
		Assert.That(mgr, Does.Contain("SetParent(_editMode_disabledGO, worldPositionStays: true)"));
		Assert.That(depth, Does.Contain("CryptomatteCapture.IsArmed"));
		Assert.That(depth, Does.Contain("tightNearPlane"));
		string tex = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR_CamTextures.cs");
		Assert.That(tex, Does.Contain("GetDisposable_DepthTexture"));
		Assert.That(tex, Does.Contain("_SD_depthCam_RT_R32_contrast"));
		string rt = Read("Assets", "_gm", "Features", "StableDiffusion", "RenderTex_from_SD_WidthHeight.cs");
		Assert.That(rt, Does.Contain("Width"));
		Assert.That(rt, Does.Contain("Height"));
		string unit = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs");
		Assert.That(unit, Does.Contain("GetDisposable_DepthTexture"));
		Assert.That(unit, Does.Contain("WhatImageToSend_CTRLNET.Depth"));
		string drop = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_Dropdowns.cs");
		Assert.That(drop, Does.Contain("ControlNetModelLooksFlux1Union"));
		Assert.That(drop, Does.Contain("FindPreferredFlux1UnionModelIndex"));
		Assert.That(drop, Does.Contain("MaybeArmDepthSendForFluxUnionPick(modelText)"));
		Assert.That(drop, Does.Contain("MaybeArmDepthSendForFluxUnionPick"));
		Assert.That(ControlNetUnit_Dropdowns.ControlNetModelLooksFlux1Union("FLUX.1-dev-ControlNet-Union-Pro"), Is.True);
		Assert.That(ControlNetUnit_Dropdowns.ControlNetModelLooksFlux1Union("FLUX.2-dev-Fun-Controlnet-Union"), Is.False);
		Assert.That(SD_OptionsPacket.CheckpointLooksFlux1("flux1-schnell-fp8.safetensors"), Is.True);
		Assert.That(SD_OptionsPacket.CheckpointLooksFlux1("FLUX.2-dev"), Is.False);
		Assert.That(ControlNetUnit_Dropdowns.IsControlNetCheckpointFamilyMismatch(
			"FLUX.1-dev-ControlNet-Union-Pro", "flux1-schnell-fp8"), Is.False);
		Assert.That(ControlNetUnit_Dropdowns.IsControlNetCheckpointFamilyMismatch(
			"FLUX.1-dev-ControlNet-Union-Pro", "juggernautXL_ragnarokBy"), Is.True);
		string norms = Read("Assets", "_gm", "Features", "Camera", "Normals", "Normals_UserCamera.cs");
		Assert.That(norms, Does.Contain("_view_camera_inParent._projectionMat_center"));
		Assert.That(norms, Does.Not.Contain("SdDepthUsesIndependentFullFrame"));
		string hub = Read("Assets", "_gm", "Features", "StableDiffusion", "StableDiffusion_Hub.cs");
		Assert.That(hub, Does.Contain("Union-Pro ControlNet with Depth"));
	}
}
