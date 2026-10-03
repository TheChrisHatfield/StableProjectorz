using System.IO;
using NUnit.Framework;

public sealed class HuntLoop206ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void BrushLoadOk_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_AlphaPicker.cs");
		Assert.That(src, Does.Contain("Brush file loaded. Select from the grid."));
	}
}
