using System.IO;
using NUnit.Framework;

public sealed class SdInputPanelNullGuardContractTests {

	[Test]
	public void WidthHeightAndSave_TolerateMissingFields() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_InputPanel_UI.cs"));
		Assert.That(src, Does.Contain("_width_input != null ? _width_input.recentVal : 512"));
		Assert.That(src, Does.Contain("if (_seed_intField == null) return"));
		Assert.That(src, Does.Contain("if (_movableRectTransform == null || _movableRectTransform.parent == null) return"));
		Assert.That(src, Does.Contain("models?.Save(fill_this)"));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText"));
	}
}
