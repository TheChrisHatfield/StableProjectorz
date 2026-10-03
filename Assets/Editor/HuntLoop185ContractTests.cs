using System.IO;
using NUnit.Framework;

public sealed class HuntLoop185ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PaletteReload_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Paint", "PaintTab", "PaintTab_CollectPaintUI.cs");
		Assert.That(src, Does.Contain("Palette reloaded:"));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText"));
	}
}
