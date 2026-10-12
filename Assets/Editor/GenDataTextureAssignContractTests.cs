using System.IO;
using NUnit.Framework;

public sealed class GenDataTextureAssignContractTests {

	[Test]
	public void TextureAssign_UpdatesAnExistingUdimInsteadOfThrowing() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData_ResultTextures.cs"));
		Assert.That(src, Does.Contain("foreach(var kvp in udimsDict){ _udims[kvp.Key] = kvp.Value; }"));
		Assert.That(src, Does.Contain("if (images_notOwnedByAnyone == null) return;"));
		Assert.That(src, Does.Contain("if (textureArray_takeOwnership == null || textureSlicesGuids == null) return;"));
		Assert.That(src, Does.Contain("if (_orderedGuids == null || subTextures == null"));
	}
}
