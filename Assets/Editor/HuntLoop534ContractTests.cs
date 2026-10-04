using System.IO;
using NUnit.Framework;

public sealed class HuntLoop534ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop534_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "AO", "AmbientOcclusion_Baker.cs");
		Assert.That(src, Does.Contain("TextureDilation_MGR.instance?.Dillate(dilationArg);"));
	}
}
