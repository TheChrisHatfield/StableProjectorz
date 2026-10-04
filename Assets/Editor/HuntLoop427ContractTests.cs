using System.IO;
using NUnit.Framework;

public sealed class HuntLoop427ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop427_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_AlphaPicker.cs");
		Assert.That(src, Does.Contain("SD_WorkflowOptionsRibbon_UI.instance?.SetBrushSpacing(suggestedSpacing01);"));
	}
}
