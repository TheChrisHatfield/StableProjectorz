using System.IO;
using NUnit.Framework;

public sealed class HuntLoop399ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop399_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI.cs");
		Assert.That(src, Does.Contain("CommandRibbon_UI.instance?.clickPaint_toggle_manual();"));
	}
}
