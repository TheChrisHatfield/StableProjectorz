using System.IO;
using NUnit.Framework;

public sealed class BrushRibbonAndSkyboxSaveContractTests {

	[Test]
	public void BrushAndSkybox_KeepTheOtherControlsWhenOneIsMissing() {
		string brush = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI.cs"));
		Assert.That(brush, Does.Contain("_hardness?.Save(trSL)"));
		Assert.That(brush, Does.Contain("_opacity?.Load(trSL)"));

		string size = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_Size.cs"));
		Assert.That(size, Does.Contain("if (_maskBrushSize_slider != null)"));

		string sky = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Skybox + Background", "UI", "SkyboxColorButtons_UI_MGR.cs"));
		Assert.That(sky, Does.Contain("SavedSkyColor(_bot_image, _preset_clear_image)"));
		Assert.That(sky, Does.Contain("SavedSkyColor(_top_image, _preset_clear_image)"));

		string res = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Settings", "SceneResolution_MGR.cs"));
		Assert.That(res, Does.Contain("scene_texFilterMode ?? \"\""));

		string perf = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Settings", "Performance_MGR.cs"));
		Assert.That(perf, Does.Contain("getSceneRes_ui()?.Save(spz)"));
	}
}
