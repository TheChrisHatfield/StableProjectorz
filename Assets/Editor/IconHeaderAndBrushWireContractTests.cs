using System.IO;
using NUnit.Framework;

public sealed class IconHeaderAndBrushWireContractTests {

	[Test]
	public void HeaderAndBrush_WireEachControlOnItsOwn() {
		string header = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Icons", "IconUI_List_Header", "Art_IconList_Header.cs"));
		Assert.That(header, Does.Contain("static void WireClick(Button button"));
		Assert.That(header, Does.Contain("if (here == null) return;"));
		Assert.That(header, Does.Contain("if (_customTex_slideOut != null)"));

		string colors = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_Colors.cs"));
		Assert.That(colors, Does.Contain("if (_brushColorButton != null)"));

		string pressure = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_PressureMode.cs"));
		Assert.That(pressure, Does.Contain("WirePressureToggle(_none_toggle)"));
		Assert.That(pressure, Does.Contain("if (toggle == null) return;"));
	}
}
