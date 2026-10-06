using System.IO;
using NUnit.Framework;

/// <summary>File-list texture load rejected .jpeg even though the directory loader accepts it.</summary>
public sealed class HuntLoop621ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void LoadTexturesFromFiles_AcceptsJpeg() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "TextureTools_SPZ.cs");
		Assert.That(src, Does.Contain("\".png\", \".jpg\", \".jpeg\", \".tga\""));
	}
}
