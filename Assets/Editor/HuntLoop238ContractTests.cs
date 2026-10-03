using System.IO;
using NUnit.Framework;

public sealed class HuntLoop238ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void GuideLines_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Viewport", "Main Viewport", "MainViewport_GuideLines_UI.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, false, 5, false)"));
	}
}
