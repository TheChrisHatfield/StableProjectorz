using System.IO;
using NUnit.Framework;

public sealed class HuntLoop181ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void BrushPrecision_GuardsConfirmPopup() {
		string src = Read("Assets", "_gm", "Features", "Settings", "Settings_MGR.cs");
		Assert.That(src, Does.Contain("set_brushPrecision_res"));
		Assert.That(src, Does.Contain("if (ConfirmPopup_UI.instance == null) return"));
	}
}
