using System.IO;
using NUnit.Framework;

public sealed class HuntLoop395ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop395_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Icons", "SkyboxBackground_MGR.cs");
		Assert.That(src, Does.Contain("BlurTextures_MGR.instance?.Blur_texture(arg);"));
	}
}
