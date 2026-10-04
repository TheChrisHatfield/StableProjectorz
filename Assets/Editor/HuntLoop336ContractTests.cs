using System.IO;
using NUnit.Framework;

public sealed class HuntLoop336ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop336_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_MGR.cs");
		Assert.That(src, Does.Contain("AddonUI_MGR.instance?.RequestMigrateParkedPanelsNow();"));
	}
}
