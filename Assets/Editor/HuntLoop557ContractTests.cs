using System.IO;
using NUnit.Framework;

/// <summary>Texture update indexed the first sub-image when the split returned nothing.</summary>
public sealed class HuntLoop557ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void UpdateTextures_SkipsEmptySplit() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData_ResultTextures.cs");
		Assert.That(src, Does.Contain("if (subTextures == null || subTextures.Length == 0 || subTextures[0] == null) return;"));
	}
}
