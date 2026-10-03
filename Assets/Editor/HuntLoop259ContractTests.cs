using System.IO;
using NUnit.Framework;

public sealed class HuntLoop259ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt259_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "Settings", "Settings_UI.cs");
		Assert.That(src, Does.Contain(@"	                Viewport_StatusText.instance?.ShowStatusText("));
	}
}
