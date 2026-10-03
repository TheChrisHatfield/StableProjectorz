using System.IO;
using NUnit.Framework;

public sealed class HuntLoop203ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PaletteReloadFail_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Paint", "PaintTab", "PaintTab_CollectPaintUI.cs");
		Assert.That(src, Does.Contain("Reload failed (file missing or invalid?)"));
	}
}
