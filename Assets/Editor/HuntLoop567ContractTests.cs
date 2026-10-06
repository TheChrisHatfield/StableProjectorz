using System.IO;
using NUnit.Framework;

/// <summary>Screenshot framing and capture ran with a missing viewport or a zero pixel size.</summary>
public sealed class HuntLoop567ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Screenshot_BailsOnMissingViewportOrEmptySize() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "Screenshot", "Screenshot_MGR.cs");
		Assert.That(src, Does.Contain("if (_frameImage_moveMe == null) return;"));
		Assert.That(src, Does.Contain("MainViewport_UI.instance == null || MainViewport_UI.instance.innerViewportRect == null"));
		Assert.That(src, Does.Contain("size_px.x < 1 || size_px.y < 1"));
	}
}
