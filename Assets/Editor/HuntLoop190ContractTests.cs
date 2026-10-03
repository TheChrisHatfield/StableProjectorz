using System.IO;
using NUnit.Framework;

public sealed class HuntLoop190ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SmudgeReadback_UsesFlatUvPathWhenWarped() {
		string inpaint = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_MaskPainter.cs");
		string util = Read("Assets", "_gm", "Features", "Camera", "Navigation", "UvInspectViewportUtil.cs");
		Assert.That(util, Does.Contain("TryViewport01ToAccumTexel"));
		Assert.That(inpaint, Does.Contain("UvInspectViewportUtil.ShouldUseFlatUvSampling"));
		Assert.That(inpaint, Does.Contain("UvInspectViewportUtil.TryViewport01ToAccumTexel"));
	}
}
