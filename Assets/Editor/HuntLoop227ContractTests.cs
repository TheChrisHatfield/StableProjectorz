using System.IO;
using NUnit.Framework;

public sealed class HuntLoop227ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void AddonShellEmpty_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Layouts", "RightPanel", "CommandRibbon_UI.cs");
		Assert.That(src, Does.Contain("Add-on UI still loading"));
	}
}
