using System.IO;
using NUnit.Framework;

/// <summary>
/// The eyedropper copied a screen patch into a magnifier texture that had not been allocated yet.
/// </summary>
public sealed class HuntLoop546ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void MagnifierCopy_RequiresAllocatedTexture() {
		string src = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_EyeDropperTool.cs");
		Assert.That(src, Does.Contain("_effectiveMagnifyPixels < 1 || _magnifyingTexture == null"));
	}
}
