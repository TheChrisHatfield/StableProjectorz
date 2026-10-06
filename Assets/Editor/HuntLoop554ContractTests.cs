using System.IO;
using NUnit.Framework;

/// <summary>The color picker allocated textures from a zero-size layout and divided by that height.</summary>
public sealed class HuntLoop554ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Picker_WaitsUntilAreasHaveSize() {
		string src = Read("Assets", "_gm", "_Core", "UI (reusable)", "Widgets and Gadgets", "ColorPalette", "ColorPalette_Panel_UI.cs");
		Assert.That(src, Does.Contain("if (gradW < 1 || gradH < 1 || hueW < 1 || hueH < 1) return false;"));
		Assert.That(src, Does.Contain("TryBuildAreaTextures()"));
	}
}
