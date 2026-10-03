using System.IO;
using NUnit.Framework;

public sealed class HuntLoop260ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt260_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "Settings", "Settings_UI.cs");
		Assert.That(src, Does.Contain(@"	            Viewport_StatusText.instance?.ShowStatusText(""GPU preference saved. Launch WebUI from the menu to apply."", false, 3f, false);"));
	}
}
