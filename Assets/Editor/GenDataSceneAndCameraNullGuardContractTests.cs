using System.IO;
using NUnit.Framework;

public sealed class GenDataSceneAndCameraNullGuardContractTests {

	[Test]
	public void GenData_RefusesMissingSceneAndEmptyImports() {
		string maker = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Maker.cs"));
		Assert.That(maker, Does.Contain("static bool SceneReadyForGenData"));
		Assert.That(maker, Does.Contain("textures_withoutOwner == null || textures_withoutOwner.Count == 0"));
		Assert.That(maker, Does.Contain("textureArray_takeOwnership == null"));

		string helper = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs"));
		Assert.That(helper, Does.Contain("txt2img aborted: scene cameras or model are not ready."));
		Assert.That(helper, Does.Contain("img2img aborted: scene cameras or model are not ready."));
		Assert.That(helper, Does.Contain("Upscale aborted: scene cameras or model are not ready."));
	}

	[Test]
	public void CamerasAndViewport_SkipMissingCollidersAndLabels() {
		string tools = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "Logic", "CameraTools.cs"));
		Assert.That(tools, Does.Contain("if (cam == null || aroundThese == null || aroundThese.Count == 0)"));
		Assert.That(tools, Does.Contain("if (smallestDist == float.MaxValue)"));
		Assert.That(tools, Does.Contain("if (renderers[i] == null){ continue; }"));

		string view = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "View", "View_UserCamera.cs"));
		Assert.That(view, Does.Contain("if (renderIntoHere == null || _camera == null || ModelsHandler_3D.instance == null)"));
		Assert.That(view, Does.Contain("cmd.Dispose()"));

		string cams = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs"));
		Assert.That(cams, Does.Contain("if (_viewCameras == null){ return infosList; }"));

		string mesh = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "3D Models", "SD_3D_Mesh.cs"));
		Assert.That(mesh, Does.Contain("if (_meshCollider == null){ return; }"));

		string top = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Viewport", "Main Viewport", "Viewport_TopInfo_UI.cs"));
		Assert.That(top, Does.Contain("if (ModelsHandler_3D.instance == null)"));
	}

	[Test]
	public void UvLayout_DoesNotApplyObjectMirrorIn3dScreenSpace() {
		string brush = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "Shaders (Brushing)", "Object3d_BrushShader.shader"));
		string plain = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "Shaders (Brushing)", "Object3d_BrushShader_NoConservativeRaster.shader"));
		const string gate = "if (_SymmetryMode > 2.5 && _GLOBAL_WarpIntoUVSpace01 < 0.999)";
		Assert.That(brush, Does.Contain(gate));
		Assert.That(plain, Does.Contain(gate));
	}
}
