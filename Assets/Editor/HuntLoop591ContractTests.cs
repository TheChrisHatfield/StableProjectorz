using System.IO;
using NUnit.Framework;

/// <summary>Crop-and-resize divided by a zero source height.</summary>
public sealed class HuntLoop591ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CropResize_RejectsEmptySource() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "TextureTools_SPZ.cs");
		Assert.That(src, Does.Contain("if (src.width < 1 || src.height < 1) return null;"));
	}
}
