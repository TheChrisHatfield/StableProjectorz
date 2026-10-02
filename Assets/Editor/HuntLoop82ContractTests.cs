using System.IO;
using NUnit.Framework;

/// <summary>
/// Project load called sampler and slider widgets that are absent until the input column finishes waking.
/// </summary>
public sealed class HuntLoop82ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void InputPanelLoad_SkipsMissingWidgets() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_InputPanel_UI.cs");
		Assert.That(src, Does.Contain("if (spz == null || spz.sd_genSettingsInput == null) return"));
		Assert.That(src, Does.Contain("models?.Load"));
		Assert.That(src, Does.Contain("samplers?.Load"));
		Assert.That(src, Does.Contain("sd_upscaler?.Load"));
		Assert.That(src, Does.Contain("if (_sampleSteps_slider != null)"));
		Assert.That(src, Does.Contain("if (_batch_size_input != null)"));
	}
}
