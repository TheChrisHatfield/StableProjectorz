using System.IO;
using NUnit.Framework;

public sealed class HuntLoop500ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop500_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Skybox + Background", "UI", "SkyboxColorButtons_UI_MGR.cs");
		Assert.That(src, Does.Contain("SkyboxBackground_MGR.instance?.SetTopOrBottomColor(isTop:true, _top_image.color);"));
	}
}
