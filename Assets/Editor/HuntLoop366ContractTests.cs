using System.IO;
using NUnit.Framework;

public sealed class HuntLoop366ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop366_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs");
		Assert.That(src, Does.Contain("SkyboxBackground_MGR.instance?.MomentaryOverride_Texture(bgNormals_tex);"));
	}
}
