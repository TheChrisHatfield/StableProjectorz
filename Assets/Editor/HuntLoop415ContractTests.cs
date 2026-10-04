using System.IO;
using NUnit.Framework;

public sealed class HuntLoop415ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop415_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_BG", "ArtBG_IconsUI_List.cs");
		Assert.That(src, Does.Contain("Screenshot_MGR.instance?.ScreenshotViewport_viaScript(Vector2.zero, Vector2.one, OnHaveScreenshot);"));
	}
}
