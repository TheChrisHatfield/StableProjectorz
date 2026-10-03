using System.IO;
using NUnit.Framework;

public sealed class HuntLoop176ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void AmbientOcclusion_GuardsArchive() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Maker.cs");
		Assert.That(src, Does.Contain("make_AmbientOcclusion"));
		Assert.That(src, Does.Contain("if (GenData2D_Archive.instance != null)"));
	}
}
