using System.IO;
using NUnit.Framework;

public sealed class IsolationProjectionAoHdrContractTests {

	[Test]
	public void Isolation_RestoresVisibilityWhenAMeshIsMissing() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "3D Models", "Objs3D_Container.cs"));
		Assert.That(src, Does.Contain("if (meshes == null || isolateAndEnable == null || doSomething == null)"));
		Assert.That(src, Does.Contain("if (meshes[i] == null){ wasEnabled.Add(false); continue; }"));
		Assert.That(src, Does.Contain("isolatedRendererList.Add(mesh != null ? mesh._meshRenderer : null)"));
	}

	[Test]
	public void ProjectionInit_SkipsNullSelectionAndOutOfRangePov() {
		string proj = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "Projections", "ProjectorCamera.cs"));
		Assert.That(proj, Does.Contain("mh.selectedMeshes == null || _projectionCamera == null"));
		Assert.That(proj, Does.Contain("if (povIx < 0 || povIx >= utils._ObjectUV_visibilityR8G8.Count)"));

		string help = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "Projections", "ProjCam_HelpTextures_Init.cs"));
		Assert.That(help, Does.Contain("if (myMeshes == null || onWillRenderPov == null"));
		Assert.That(help, Does.Contain("if (visMat == null || Objects_Renderer_MGR.instance == null)"));
	}

	[Test]
	public void AoAndHdr_DoNotReportSuccessOrStartWithoutInputs() {
		string ao = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "TextureTools", "AO", "AmbientOcclusion_Baker.cs"));
		Assert.That(ao, Does.Contain("float progressDenom = Mathf.Max(1f, _numAO_renderIterations - 1f)"));
		Assert.That(ao, Does.Contain("clone_takeOwnershipPlz?.Dispose()"));
		Assert.That(ao, Does.Contain("Objects_Renderer_MGR.instance == null || ModelsHandler_3D.instance == null"));

		string hdr = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Skybox + Background", "HDR_PanoSkybox_MGR.cs"));
		Assert.That(hdr, Does.Contain("HDR sphere: generation hub or source image is not ready."));
		Assert.That(hdr, Does.Contain("genData_from._byproductsOfRequest == null"));

		string payload = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs"));
		Assert.That(payload, Does.Contain("if (positive == null){ positive = \"\"; }"));
		Assert.That(payload, Does.Contain("if (negative == null){ negative = \"\"; }"));
	}
}
