using System.IO;
using NUnit.Framework;

/// <summary>
/// Blur divided by helper width. An empty source target made that step infinite.
/// </summary>
public sealed class HuntLoop112ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Blur_SkipsEmptySource() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "Blur", "BlurTextures_MGR.cs");
		Assert.That(src, Does.Contain("if (a == null || a.blurThis_then_outputHere == null) return;"));
		Assert.That(src, Does.Contain("if (a.blurThis_then_outputHere.width < 1 || a.blurThis_then_outputHere.height < 1) return;"));
	}
}
