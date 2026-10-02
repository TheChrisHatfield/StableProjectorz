using System.IO;
using NUnit.Framework;

/// <summary>
/// The 3D prompt field copied and recolored through a missing input or event system.
/// </summary>
public sealed class HuntLoop86ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Generation3DPrompt_SkipsMissingInputAndEventSystem() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Generation3D_Prompt_UI.cs");
		Assert.That(src, Does.Contain("if (_txt_input == null) return"));
		Assert.That(src, Does.Contain("if (EventSystem.current == null || _txt_input == null) return"));
	}
}
