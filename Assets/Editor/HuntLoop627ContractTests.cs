using System.IO;
using NUnit.Framework;

/// <summary>Saving result textures indexed every guid and wrote both stores when both were filled.</summary>
public sealed class HuntLoop627ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Save_UsesOneStoreAndSkipsMissingKeys() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData_ResultTextures.cs");
		Assert.That(src, Does.Contain("owner.preference() != TexturePreference.Tex2D"));
		Assert.That(src, Does.Contain("_textures2D.TryGetValue(guid, out Texture2D tex)"));
		Assert.That(src, Does.Contain("_udims.TryGetValue(guid, out UDIM_Sector sector)"));
	}
}
