using System.IO;
using NUnit.Framework;

public sealed class HuntLoop159ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ImportCustomImages_GuardsHelper() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("public void ImportCustomImages"));
		Assert.That(src, Does.Contain("if (Images_ImportHelper.instance == null) return"));
	}
}
