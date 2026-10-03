using System.IO;
using NUnit.Framework;

public sealed class HuntLoop182ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void RestoreDefaults_GuardsConfirmPopup() {
		string src = Read("Assets", "_gm", "Features", "Settings", "Settings_MGR.cs");
		Assert.That(src, Does.Contain("OnButton_RestoreDefaults"));
		Assert.That(src, Does.Contain("if (ConfirmPopup_UI.instance == null) return"));
	}
}
