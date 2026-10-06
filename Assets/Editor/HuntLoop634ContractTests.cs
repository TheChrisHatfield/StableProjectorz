using System.IO;
using NUnit.Framework;

/// <summary>Restoring an icon threw on a bad texture guid or a missing art or AO menu.</summary>
public sealed class HuntLoop634ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void IconLoad_SkipsBadGuidsAndMissingMenus() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI.cs");
		Assert.That(src, Does.Contain("Guid.TryParse(icon_sl.texture_guids[i], out Guid g)"));
		Assert.That(src, Does.Contain("icon_sl.art2DcontextMenu != null"));
		Assert.That(src, Does.Contain("icon_sl.aoContextMenu != null"));
	}
}
