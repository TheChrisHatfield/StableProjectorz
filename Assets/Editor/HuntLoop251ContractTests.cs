using System.IO;
using NUnit.Framework;

public sealed class HuntLoop251ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt251_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "SpzUiChromeOps.cs");
		Assert.That(src, Does.Contain(@"			Viewport_StatusText.instance?.ShowStatusText(message, textIsEta, durationSec, progressVisibility);"));
	}
}
