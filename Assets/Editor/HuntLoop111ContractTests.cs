using System.IO;
using NUnit.Framework;

/// <summary>
/// RenderTextureToTexture2D built a 0x0 Texture2D when the source target had no pixels.
/// </summary>
public sealed class HuntLoop111ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void RenderTextureCopy_SkipsEmptyTarget() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "TextureTools_SPZ.cs");
		Assert.That(src, Does.Contain("if (renderTexture == null || renderTexture.width < 1 || renderTexture.height < 1){ return null; }"));
	}
}
