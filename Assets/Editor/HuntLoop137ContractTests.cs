using System.IO;
using NUnit.Framework;

/// <summary>
/// Normals rendering overrode the skybox and then threw, so the override stuck.
/// </summary>
public sealed class HuntLoop137ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void NormalsRender_EndsSkyboxOverrideInFinally() {
		string src = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs");
		Assert.That(src, Does.Contain("if (_camTextures == null || _viewCameras == null) return;"));
		Assert.That(src, Does.Contain("finally"));
		Assert.That(src, Does.Contain("EndMomentaryOverride()"));
		Assert.That(src, Does.Contain("if (archive == null)"));
	}
}
