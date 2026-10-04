using System.IO;
using NUnit.Framework;

public sealed class HuntLoop532ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop532_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "AO", "AmbientOcclusion_Baker.cs");
		Assert.That(src, Does.Contain("BlurTextures_MGR.instance?.Blur_texture(blurArg);"));
	}
}
