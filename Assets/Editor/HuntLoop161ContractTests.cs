using System.IO;
using NUnit.Framework;

public sealed class HuntLoop161ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void LoadIntoIcon_GuardsHelperAndRenderer() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI_Picture.cs");
		Assert.That(src, Does.Contain("if (Images_ImportHelper.instance == null) return"));
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.ReRenderAll_soon()"));
	}
}
