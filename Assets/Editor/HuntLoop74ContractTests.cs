using System.IO;
using NUnit.Framework;

/// <summary>
/// Loading prompt presets applied the positive slot index to the negative row and skipped the last toggle.
/// </summary>
public sealed class HuntLoop74ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PromptPresetLoad_UsesNegativeIndexAndEveryToggle() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "StableDiffusion_Prompts_UI.cs");
		Assert.That(src, Does.Contain("_negative_presetToggles[i].isOn = i==neg_ix"));
		Assert.That(src, Does.Not.Contain("_negative_presetToggles[i].isOn = i==pos_ix"));
		Assert.That(src, Does.Contain("_positive_presetToggles[i].isOn = i==pos_ix"));
		Assert.That(src, Does.Contain("for (int i=0; i<_negative_presetToggles.Count; ++i)"));
		Assert.That(src, Does.Contain("for (int i=0; i<_positive_presetToggles.Count; ++i)"));
		Assert.That(src, Does.Not.Contain("Count-1"));
		Assert.That(src, Does.Contain("if (fromThis == null) return"));
		Assert.That(src, Does.Contain("positivePromptPresets == null"));
		Assert.That(src, Does.Contain("if (ixOfActive < 0 || ixOfActive >= prompts.Count) return"));
	}
}
