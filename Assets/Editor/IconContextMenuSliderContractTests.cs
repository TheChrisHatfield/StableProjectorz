using System.IO;
using NUnit.Framework;

public sealed class IconContextMenuSliderContractTests {

	[Test]
	public void ContextMenu_SkipsAMissingSlider() {
		string art = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Icons", "IconUI", "IconUI_Art2D_ContextMenu.cs"));
		Assert.That(art, Does.Contain("if (slider != null)"));
		Assert.That(art, Does.Contain("if (slider == null || subscribeThis == null) return;"));

		string ao = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Icons", "IconUI", "IconUI_AO_ContextMenu.cs"));
		Assert.That(ao, Does.Contain("static void SetSlider(SliderUI_Snapping slider, float value, bool doCallback)"));
	}
}
