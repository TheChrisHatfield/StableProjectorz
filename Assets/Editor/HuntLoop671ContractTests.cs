using System.IO;
using NUnit.Framework;

/// <summary>Noun highlight threw when Settings was missing or the POS tagger had not loaded.</summary>
public sealed class HuntLoop671ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void NounHighlight_SkipsMissingSettingsAndTagger() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Prompt_NounHighlighter.cs");
		Assert.That(src, Does.Contain("Settings_MGR.instance == null || Settings_MGR.instance.get_prompt_textHighlight()"));
		Assert.That(src, Does.Contain("if (posTagger == null) return prompt;"));
	}
}
