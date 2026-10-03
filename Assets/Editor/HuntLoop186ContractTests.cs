using System.IO;
using NUnit.Framework;

public sealed class HuntLoop186ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ImportedCustom_GuardsArchive() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Maker.cs");
		Assert.That(src, Does.Contain("make_ImportedCustomImages"));
		Assert.That(src, Does.Contain("if (GenData2D_Archive.instance != null)"));
	}
}
