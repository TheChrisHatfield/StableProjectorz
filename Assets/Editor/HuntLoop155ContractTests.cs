using System.IO;
using NUnit.Framework;

public sealed class HuntLoop155ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ColorInpaintHint_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "WorkflowToolsRibbon SD", "WorkflowRibbon_Colors_UI.cs");
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, false, 6, false)"));
	}
}
