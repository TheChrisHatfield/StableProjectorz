using System.IO;
using NUnit.Framework;

/// <summary>The skybox clone was built from a texture that had no size.</summary>
public sealed class HuntLoop570ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SkyboxClone_SkipsEmptyTexture() {
		string src = Read("Assets", "_gm", "Features", "Icons", "SkyboxBackground_MGR.cs");
		Assert.That(src, Does.Contain("if (tex == null || tex.width < 1 || tex.height < 1) return;"));
	}
}
