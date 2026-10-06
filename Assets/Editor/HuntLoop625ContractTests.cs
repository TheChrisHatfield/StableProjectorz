using System.IO;
using NUnit.Framework;

/// <summary>Saving a texture as .jpeg was rejected even though .jpg encodes the same way.</summary>
public sealed class HuntLoop625ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void TextureSave_AcceptsJpegExtension() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "TextureTools_SPZ.cs");
		Assert.That(src, Does.Contain("exten == \".jpg\" || exten == \".jpeg\""));
		Assert.That(src, Does.Contain("exten != \".png\" && exten != \".jpg\" && exten != \".jpeg\" && exten != \".tga\""));
		Assert.That(src, Does.Contain("job.extension == \".jpg\" || job.extension == \".jpeg\""));
	}
}
