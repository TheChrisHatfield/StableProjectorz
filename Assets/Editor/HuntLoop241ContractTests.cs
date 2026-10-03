using System.IO;
using NUnit.Framework;

public sealed class HuntLoop241ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt241_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "Settings", "Settings_MGR.cs");
		Assert.That(src, Does.Contain(@"	            Viewport_StatusText.instance?.ShowStatusText(""Tab order reset to default."", false, 3f, false);"));
	}
}
