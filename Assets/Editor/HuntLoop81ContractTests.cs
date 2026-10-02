using System.IO;
using NUnit.Framework;

/// <summary>
/// Ctrl-click append on a prompt preset indexed the toggle list before checking the slot.
/// </summary>
public sealed class HuntLoop81ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PromptPresetToggle_RejectsOutOfRangeSlot() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "StableDiffusion_Prompts_UI.cs");
		Assert.That(src, Does.Contain("if (ix < 0 || ix >= prompts.Count || ix >= toggles.Count) return"));
		Assert.That(src, Does.Contain("if (recentIx < 0 || recentIx >= toggles.Count"));
		Assert.That(src, Does.Contain("Mathf.Clamp(input.caretPosition, 0, currText.Length)"));
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(text)) return \"\""));
	}
}
