using System.IO;
using NUnit.Framework;

public sealed class HuntLoop457ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop457_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_ScreenMasker_Original.cs");
		Assert.That(src, Does.Contain("BlurTextures_MGR.instance?.Blur_texture(blurArg);"));
	}
}
