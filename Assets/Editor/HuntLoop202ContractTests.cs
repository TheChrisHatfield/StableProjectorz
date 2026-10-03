using System.IO;
using NUnit.Framework;

public sealed class HuntLoop202ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ExitPrompt_GuardsConfirmPopup() {
		string src = Read("Assets", "_gm", "_Core", "System", "ExitTheProgram_MGR.cs");
		Assert.That(src, Does.Contain("if (ConfirmPopup_UI.instance == null)"));
	}
}
