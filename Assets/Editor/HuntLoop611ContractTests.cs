using System.IO;
using NUnit.Framework;

/// <summary>Texture readback and disk writes could strand the active target or throw out of export.</summary>
public sealed class HuntLoop611ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void TextureTools_ReadbackAndWritesFailClosed() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "TextureTools_SPZ.cs");
		Assert.That(src, Does.Contain("if (texArr == null || slicesToClear == null || slicesToClear.Count == 0) return;"));
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(directoryPath)) return new Texture2D[0];"));
		Assert.That(src, Does.Contain("[TextureTools_SPZ] Could not write "));
		Assert.That(src, Does.Contain("RenderTexture.ReleaseTemporary(rt);"));
	}
}
