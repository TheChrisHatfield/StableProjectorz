using System.IO;
using NUnit.Framework;

public sealed class HuntLoop463ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop463_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "PaintTab", "PaintTab_CollectPaintUI.cs");
		Assert.That(src, Does.Contain("ColorPalette_MGR.instance?.EnsureDefaultPaletteIfEmpty();"));
	}
}
