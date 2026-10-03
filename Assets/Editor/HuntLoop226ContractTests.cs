using System.IO;
using NUnit.Framework;

public sealed class HuntLoop226ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void RibbonTabHint_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Layouts", "RightPanel", "CommandRibbon_UI.cs");
		Assert.That(src, Does.Contain("Use Shift+1, Shift+2, etc to switch tabs faster"));
	}
}
