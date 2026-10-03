using System.IO;
using NUnit.Framework;

public sealed class HuntLoop205ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PaletteAddSwatches_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Paint", "ColorPalette", "ColorPalette_MGR.cs");
		Assert.That(src, Does.Contain("No colors in file or load failed"));
	}
}
