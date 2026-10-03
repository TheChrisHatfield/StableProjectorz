using System.IO;
using NUnit.Framework;

/// <summary>
/// Middle-click orbit sampled the depth target before it existed, and a UV of 1 read past the last pixel.
/// </summary>
public sealed class HuntLoop106ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ClickPivot_SkipsMissingDepthTarget() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CameraOrbit_ClickPivot.cs");
		Assert.That(src, Does.Contain("if (cams == null || cams.camTextures == null) return 1f;"));
		Assert.That(src, Does.Contain("if (depthTex == null || depthTex.width < 1 || depthTex.height < 1) return 1f;"));
		Assert.That(src, Does.Contain("Mathf.Clamp(uv.x * depthTex.width, 0f, depthTex.width - 1f)"));
	}
}
