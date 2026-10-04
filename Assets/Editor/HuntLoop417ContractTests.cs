using System.IO;
using NUnit.Framework;

public sealed class HuntLoop417ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop417_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "BrushAlphas_MGR.cs");
		Assert.That(src, Does.Contain("SD_WorkflowOptionsRibbon_UI.instance?.SetBrushSpacing(0f);"));
	}
}
