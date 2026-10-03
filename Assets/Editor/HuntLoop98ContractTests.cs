using System.IO;
using NUnit.Framework;

/// <summary>
/// The eyedropper loupe divided by the screen size and copied a strip past the window.
/// </summary>
public sealed class HuntLoop98ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void EyeDropper_SkipsZeroScreenAndMissingBlit() {
		string src = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_EyeDropperTool.cs");
		Assert.That(src, Does.Contain("if (_magnificationBlit_mat == null || tempScreenRT == null) return;"));
		Assert.That(src, Does.Contain("if (Screen.width < 1 || Screen.height < 1) return;"));
		Assert.That(src, Does.Contain("Mathf.Max(0, Screen.width - _effectiveMagnifyPixels)"));
	}
}
