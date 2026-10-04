using System.IO;
using NUnit.Framework;

public sealed class HuntLoop501ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop501_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Skybox + Background", "UI", "SkyboxColorButtons_UI_MGR.cs");
		Assert.That(src, Does.Contain("SkyboxBackground_MGR.instance?.SetTopOrBottomColor(isTop:false, _bot_image.color);"));
	}
}
