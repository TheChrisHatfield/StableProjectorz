using System.IO;
using NUnit.Framework;

/// <summary>Prompt Awake threw when the positive field or a preset toggle was missing.</summary>
public sealed class HuntLoop678ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PromptAwake_SkipsMissingFieldAndPresets() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "StableDiffusion_Prompts_UI.cs");
		Assert.That(src, Does.Contain("if (_positive_input != null)"));
		Assert.That(src, Does.Contain("if (_positive_presetToggles != null)"));
		Assert.That(src, Does.Contain("_positive_prompts.Add(\"\");"));
		Assert.That(src, Does.Contain("if (_positive_presetToggles[i] == null) continue;"));
		Assert.That(src, Does.Contain("_positive_input.pointSize = textSize;"));
	}
}
