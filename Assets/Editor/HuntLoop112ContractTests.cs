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

	[Test]
	public void Blur_ClearsThePreviousChannelAndRadiusKeywords() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "Blur", "BlurTextures_MGR.cs");
		Assert.That(src, Does.Contain("for(int i=0; i<=11; ++i)"));
		Assert.That(src, Does.Not.Contain("for(int i=0; i<11; ++i)"));
		Assert.That(src, Does.Contain("if (blurBoxHalfSize_1_to_12 <= 11)"));
		Assert.That(src, Does.Contain("blurByChannel == BlurByChannel.G"));
		Assert.That(src, Does.Contain("blurByChannel == BlurByChannel.R"));
		int blit = src.IndexOf("TextureTools_SPZ.Blit(a.helperTex, dest:a.blurThis_then_outputHere, mat);", System.StringComparison.Ordinal);
		int fin = src.IndexOf("finally", System.StringComparison.Ordinal);
		Assert.That(blit, Is.GreaterThan(0));
		Assert.That(fin, Is.GreaterThan(blit));
		Assert.That(src.Substring(fin), Does.Contain("if (madeMyOwnHelper && a.helperTex != null)"));
	}
}
