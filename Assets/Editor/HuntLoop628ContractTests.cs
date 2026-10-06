using System.IO;
using NUnit.Framework;

/// <summary>Copying result textures indexed a missing guid and used a null texture as a dictionary key.</summary>
public sealed class HuntLoop628ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Copy_SkipsMissingTextures() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData_ResultTextures.cs");
		Assert.That(src, Does.Contain("if (!_textures2D.TryGetValue(texGuid, out Texture2D tex) || tex == null) continue;"));
		Assert.That(src, Does.Contain("if (texList == null || i >= texList.Count || texList[i] == null) continue;"));
		Assert.That(src, Does.Contain("if (!_udims.TryGetValue(myGuid, out UDIM_Sector sector)) continue;"));
	}
}
