using System.IO;
using NUnit.Framework;

/// <summary>
/// 3D prompt coloring indexed the preset list when no toggle was on.
/// </summary>
public sealed class HuntLoop80ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Generation3DPrompt_SkipsMissingPresetSlot() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Generation3D_Prompt_UI.cs");
		Assert.That(src, Does.Contain("if (ixOfActive < 0 || ixOfActive >= _prompts.Count) return"));
		Assert.That(src, Does.Contain("if (ix < 0 || ix >= _prompts.Count || ix >= _presetToggles.Count) return"));
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(text)) return \"\""));
	}
}
