using System.IO;
using NUnit.Framework;

/// <summary>
/// Dilation divided by source width inside preliminaries. An empty target never gets that far.
/// </summary>
public sealed class HuntLoop113ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Dilate_SkipsEmptySource() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "Dilation", "TextureDilation_MGR.cs");
		Assert.That(src, Does.Contain("if (a == null || a.this_and_intoHere == null) yield break;"));
		Assert.That(src, Does.Contain("if (a.this_and_intoHere.width < 1 || a.this_and_intoHere.height < 1) yield break;"));
	}
}
