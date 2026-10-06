using System.IO;
using NUnit.Framework;

/// <summary>
/// The eyedropper magnifier divided by screen height and built a 0×0 texture before the window had a size.
/// </summary>
public sealed class HuntLoop544ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Magnifier_BailsOnEmptyScreenOrZeroPixels() {
		string src = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_EyeDropperTool.cs");
		Assert.That(src, Does.Contain("if (Screen.width < 1 || Screen.height < 1) return;"));
		Assert.That(src, Does.Contain("if (effectiveMagnifyPixels < 1) return;"));
	}
}
