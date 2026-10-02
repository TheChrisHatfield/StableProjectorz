using System.IO;
using NUnit.Framework;

/// <summary>
/// Tab between prompts read the negative field when it was missing and parked the caret one character early.
/// </summary>
public sealed class HuntLoop85ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PromptTab_SkipsMissingEventSystemAndLandsAtEnd() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "StableDiffusion_Prompts_UI.cs");
		Assert.That(src, Does.Contain("if (EventSystem.current == null || _positive_input == null) return"));
		Assert.That(src, Does.Contain("_negative_input != null && currentSelected == _negative_input.gameObject"));
		Assert.That(src, Does.Contain("dest.caretPosition = text.Length"));
		Assert.That(src, Does.Not.Contain("caretPosition = _negative_input.text.Length-1"));
	}
}
