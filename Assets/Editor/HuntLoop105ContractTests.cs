using System.IO;
using NUnit.Framework;

/// <summary>
/// UV-warp preview divided by camera aspect. A collapsed viewport reports 0 and sent Infinity to the shader.
/// </summary>
public sealed class HuntLoop105ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ViewCameraRender_ClampsZeroAspect() {
		string src = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs");
		Assert.That(src, Does.Contain("float aspect = Mathf.Max(0.0001f, _curr_viewCamera.myCamera.aspect);"));
		Assert.That(src, Does.Contain("Shader.SetGlobalFloat(\"_GLOBAL_inv_cameraAspect01\", 1.0f / aspect);"));
		Assert.That(src, Does.Not.Contain("1.0f/_curr_viewCamera.myCamera.aspect"));
		Assert.That(src, Does.Contain("if (_viewCameras == null || _camTextures == null) return;"));
		Assert.That(src, Does.Contain("if (vcam == null || vcam.myCamera == null || vcam.gameObject.activeInHierarchy==false){ continue; }"));
		Assert.That(src, Does.Contain("if (depthTex == null || depthTex.width < 1 || depthTex.height < 1) { return false; }"));
		Assert.That(src, Does.Contain("Mathf.Clamp(uv.x * depthTex.width, 0f, depthTex.width - 1f)"));
	}
}
