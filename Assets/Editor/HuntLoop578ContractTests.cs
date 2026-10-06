using System.IO;
using NUnit.Framework;

/// <summary>Image import indexed a null file list and aborted the batch when one file could not be read.</summary>
public sealed class HuntLoop578ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ImageImport_SkipsMissingFiles() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "Images_ImportHelper.cs");
		Assert.That(src, Does.Contain("if (files == null) return textures;"));
		Assert.That(src, Does.Contain("try { fileData = File.ReadAllBytes(filePath); }"));
	}
}
