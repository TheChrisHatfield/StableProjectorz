using System.IO;
using NUnit.Framework;

public sealed class HuntLoop153ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void OnWillImport3d_GuardsArchive() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "AO", "AmbientOcclusion_Baker.cs");
		Assert.That(src, Does.Contain("if (genDict == null) return"));
	}
}
