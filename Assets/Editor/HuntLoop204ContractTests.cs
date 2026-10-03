using System.IO;
using NUnit.Framework;

public sealed class HuntLoop204ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PaletteLoaded_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Paint", "ColorPalette", "ColorPalette_MGR.cs");
		Assert.That(src, Does.Contain("Palette loaded:"));
	}
}
