using System.IO;
using NUnit.Framework;

public sealed class DepthCameraRenderNullGuardContractTests {

	[Test]
	public void DepthRender_ReturnsWhenCameraShaderOrManagerMissing() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "Depth", "Depth_UserCamera.cs"));
		Assert.That(src, Does.Contain("_camera == null || rt == null || _depthShader == null"));
		Assert.That(src, Does.Contain("UserCameras_MGR.instance == null"));
	}
}
