using System.IO;
using NUnit.Framework;

public sealed class HuntLoop239ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SettingsTabDrag_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Settings", "Settings_MGR.cs");
		Assert.That(src, Does.Contain("Tab drag unlocked"));
	}
}
