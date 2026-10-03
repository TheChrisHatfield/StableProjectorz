using System.IO;
using NUnit.Framework;

public sealed class HuntLoop140ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ColorInpaintHint_NullSafeDimensionMode() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "WorkflowToolsRibbon SD", "WorkflowRibbon_Colors_UI.cs");
		Assert.That(src, Does.Contain("var dims = DimensionMode_MGR.instance"));
		Assert.That(src, Does.Contain("dims == null || !dims.allows_sd_viewport_paint"));
	}
}
