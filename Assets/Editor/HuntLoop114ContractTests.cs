using System.IO;
using NUnit.Framework;

/// <summary>
/// Point-filter export upscaled any width under 2048, including a 0-wide array, into a 2048 bitmap.
/// R8-to-RGBA also dereferenced a missing shader manager.
/// </summary>
public sealed class HuntLoop114ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void TextureArrayReadback_SkipsEmptyAndMissingMat() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "TextureTools_SPZ.cs");
		Assert.That(src, Does.Contain("if (textureArray.width < 1 || textureArray.height < 1 || textureArray.volumeDepth < 1)"));
		Assert.That(src, Does.Contain("if (texR8 == null || texR8.width < 1 || texR8.height < 1) return null;"));
		Assert.That(src, Does.Contain("if (mat == null) return null;"));
	}
}
