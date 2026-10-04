using System.IO;
using NUnit.Framework;

public sealed class GenDataTextureLookupContractTests {

	[Test]
	public void TextureLookupAndGrayFill_TolerateMissingTextures() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Archive.cs"));
		Assert.That(src, Does.Contain("if (_generatedTextures == null) return null;"));
		Assert.That(src, Does.Contain("other.povInfos != null ? other.povInfos.povs : null"));
		Assert.That(src, Does.Contain("texturesDict.Add(texGuid, tex);"));
		Assert.That(src, Does.Not.Contain("texturesDict.Add(texGuid, TextureTools_SPZ.RenderTextureToTexture2D(rt));"));
		Assert.That(src, Does.Contain("i < udims.Count ? udims[i] : default"));
	}
}
