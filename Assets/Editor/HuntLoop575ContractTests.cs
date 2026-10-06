using System.IO;
using NUnit.Framework;

/// <summary>Content and depth camera copies were built from a missing view texture.</summary>
public sealed class HuntLoop575ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CamTextures_SkipEmptySources() {
		string src = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR_CamTextures.cs");
		Assert.That(src, Does.Contain("if (_contentCam_RT_ref == null || _contentCam_RT_ref.width < 1 || _contentCam_RT_ref.height < 1)"));
		Assert.That(src, Does.Contain("if (rt == null || rt.width < 1 || rt.height < 1) return;"));
	}
}
