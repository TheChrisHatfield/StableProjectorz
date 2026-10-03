using System.IO;
using NUnit.Framework;

/// <summary>
/// View-camera color render called vertexColorsCam without the null check the param update already uses.
/// </summary>
public sealed class HuntLoop110ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ViewRender_SkipsMissingVertexColorCam() {
		string src = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs");
		Assert.That(src, Does.Contain("if (_camTextures == null || _viewCameras == null) return;"));
		Assert.That(src, Does.Contain("if (vcam.vertexColorsCam != null)"));
		Assert.That(src, Does.Contain("vcam.vertexColorsCam.RenderVertexColors(ct._vertexColorsCam_RT_ref, flags);"));
	}
}
