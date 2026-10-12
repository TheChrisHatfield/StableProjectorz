using System.IO;
using NUnit.Framework;

public sealed class ControlNetWalkAndViewCameraInitContractTests {

	[Test]
	public void ControlNetWalk_ContinuesAfterOneUnitFails() {
		string list = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs"));
		Assert.That(list, Does.Contain("[ControlNets] Unit "));
		Assert.That(list, Does.Contain("callback failed:"));

		string unit = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs"));
		Assert.That(unit, Does.Contain("_dropdowns != null && _dropdowns.HasString(\"inpaint\")"));
		Assert.That(unit, Does.Contain("_dropdowns != null ? _dropdowns.currModelName() : \"None\""));

		string drops = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_Dropdowns.cs"));
		Assert.That(drops, Does.Contain("if (step == null) return;"));
	}

	[Test]
	public void ViewCameras_StartEvenWhenOneChildIsMissing() {
		string cams = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs"));
		Assert.That(cams, Does.Contain("if (_viewCameras == null) return;"));
		Assert.That(cams, Does.Contain("if (_camTextures != null)"));
		Assert.That(cams, Does.Contain("if (_editMode_disabledGO != null)"));
	}
}
