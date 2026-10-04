using System.IO;
using NUnit.Framework;

public sealed class HuntLoop489ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop489_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Settings", "Settings_MGR.cs");
		Assert.That(src, Does.Contain("PaintUndo_MGR.instance?.ApplyMaxDepthFromSettings();"));
	}
}
