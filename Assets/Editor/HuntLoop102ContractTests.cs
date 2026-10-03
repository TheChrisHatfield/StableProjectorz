using System.IO;
using NUnit.Framework;

/// <summary>
/// Screenshot background UVs divided by a zero screen size.
/// </summary>
public sealed class HuntLoop102ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ScreenshotRect_SkipsZeroScreen() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "Screenshot", "Screenshot_MGR.cs");
		Assert.That(src, Does.Contain("if (Screen.width < 1 || Screen.height < 1)"));
	}
}
