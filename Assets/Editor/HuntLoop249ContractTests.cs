using System.IO;
using NUnit.Framework;

public sealed class HuntLoop249ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt249_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "AddonUI_MGR.cs");
		Assert.That(src, Does.Contain(@"				Viewport_StatusText.instance?.ShowStatusText(text, false, ok ? 4f : 5f, false);"));
	}
}
