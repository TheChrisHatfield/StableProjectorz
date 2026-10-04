using System.IO;
using NUnit.Framework;

public sealed class HuntLoop392ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop392_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Projections", "ProjCam_HelpTextures_Init.cs");
		Assert.That(src, Does.Contain("TextureDilation_MGR.instance?.Dillate(dArg);"));
	}
}
