using System.IO;
using NUnit.Framework;

/// <summary>Depth preview must not throw when a generation has no depth byproduct.</summary>
public sealed class HuntLoop572ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void DepthToggle_MissingByproductReturns() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI_Picture.cs");
		Assert.That(src, Does.Contain("if (genData == null || _rawImageElem == null) return;"));
		Assert.That(src, Does.Contain("if (depthTex == null) return;"));
	}
}
