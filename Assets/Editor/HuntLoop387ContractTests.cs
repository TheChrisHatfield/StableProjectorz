using System.IO;
using NUnit.Framework;

public sealed class HuntLoop387ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop387_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Projections", "Depth_Contrast_Helper.cs");
		Assert.That(src, Does.Contain("BlurTextures_MGR.instance?.Blur_texture( bArg );"));
	}
}
