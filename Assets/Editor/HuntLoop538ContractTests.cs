using System.IO;
using NUnit.Framework;

public sealed class HuntLoop538ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop538_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "LeftRibbon_UI.cs");
		Assert.That(src, Does.Contain("MainViewport_UI.instance?.ToggleShowDepth(false);"));
	}
}
