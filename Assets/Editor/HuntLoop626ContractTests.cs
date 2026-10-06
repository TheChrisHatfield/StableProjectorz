using System.IO;
using NUnit.Framework;

/// <summary>Result size used the first dictionary entry even when that texture was still null.</summary>
public sealed class HuntLoop626ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void WidthHeight_SkipsNullTextures() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData_ResultTextures.cs");
		Assert.That(src, Does.Contain("if (tex == null) continue;"));
		Assert.That(src, Does.Not.Contain("_textures2D.FirstOrDefault().Value"));
	}
}
