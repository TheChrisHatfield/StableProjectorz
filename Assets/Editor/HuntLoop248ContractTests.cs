using System.IO;
using NUnit.Framework;

public sealed class HuntLoop248ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt248_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "AddonUI_MGR.cs");
		Assert.That(src, Does.Contain(@"				Viewport_StatusText.instance?.ShowStatusText(message, false, ok ? 3.5f : 5f, false);"));
	}
}
