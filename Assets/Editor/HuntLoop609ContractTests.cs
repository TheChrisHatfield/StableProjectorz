using System.IO;
using NUnit.Framework;

/// <summary>Depth contrast ran its reduction on a missing render target.</summary>
public sealed class HuntLoop609ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void DepthContrast_SkipsMissingTarget() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Projections", "Depth_Contrast_Helper.cs");
		Assert.That(src, Does.Contain("if (a.improveThisRT == null || a.improveThisRT.width < 1 || a.improveThisRT.height < 1) return;"));
		Assert.That(src, Does.Contain("if (_minMaxDepth_shader == null || _minMaxDepth_buff == null) return;"));
	}
}
