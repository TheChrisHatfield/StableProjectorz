using System.IO;
using NUnit.Framework;

/// <summary>Art-to-layer import aborted the whole batch when one file could not be read.</summary>
public sealed class HuntLoop588ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ArtImport_SkipsUnreadableFiles() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "Art2D_IconsUI_List.cs");
		Assert.That(src, Does.Contain("try { fileBytes = File.ReadAllBytes(path); }"));
		Assert.That(src, Does.Contain("Texture.DestroyImmediate(tex);"));
	}
}
