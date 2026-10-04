using System.IO;
using NUnit.Framework;

public sealed class HuntLoop430ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop430_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_AlphaPicker.cs");
		Assert.That(src, Does.Contain("BrushRibbon_UI.instance?.SetBrushSpacing(suggestedSpacing01);"));
	}
}
