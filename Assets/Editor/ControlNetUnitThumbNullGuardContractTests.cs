using System.IO;
using NUnit.Framework;

public sealed class ControlNetUnitThumbNullGuardContractTests {

	[Test]
	public void ThumbUpdate_BailsWhenUnitOrPreviewRefsMissing() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_Thumb_UI.cs"));
		Assert.That(src, Does.Contain("if (_myUnit == null || _myOwnerList == null) return"));
		Assert.That(src, Does.Contain("if (_ui_material != null)"));
		Assert.That(src, Does.Contain("if (_clickSensor != null)"));
		Assert.That(src, Does.Contain("if (_closeButton != null)"));
		Assert.That(src, Does.Contain("if (_ui_material_cpy != null)"));
	}
}
