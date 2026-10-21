using System.IO;
using NUnit.Framework;

public sealed class Gen3DRibbonAndPromptSaveContractTests {

	[Test]
	public void Gen3DAndPrompts_KeepGoingWhenOneControlIsMissing() {
		string gen = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "3D Generate", "Gen3D_WorkflowOptionsRibbon_UI.cs"));
		Assert.That(gen, Does.Contain("WriteThreshLabel(_rembg_backgroundThresh, _rembg_backgroundTxt)"));
		Assert.That(gen, Does.Contain("_rembg_foregroundThresh?.SetSliderValue"));
		Assert.That(gen, Does.Contain("if (_rgba_to_a_shader != null)"));

		string prompts = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "StableDiffusion_Prompts_UI.cs"));
		Assert.That(prompts, Does.Contain("IndexOfOnToggle(_positive_presetToggles)"));
		Assert.That(prompts, Does.Contain("finally"));
		Assert.That(prompts, Does.Contain("// A throw mid-load used to leave this set"));
		Assert.That(prompts, Does.Contain("if (toggles[i] != null && toggles[i].isOn) return i;"));

		string layers = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "Layers", "PaintLayerStack_MGR.cs"));
		Assert.That(layers, Does.Contain("if (l == null || !l.Visible || l.Content == null) continue;"));
	}
}
