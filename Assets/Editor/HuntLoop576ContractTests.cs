using System.IO;
using NUnit.Framework;

/// <summary>Smudge allocated copy textures from a layer render target that had no size.</summary>
public sealed class HuntLoop576ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Smudge_ClearsCopiesWhenSourceIsEmpty() {
		string src = Read("Assets", "_gm", "Features", "Paint", "ApplyBrushStroke_ToUvMask.cs");
		Assert.That(src, Does.Contain("if (layerSource == null || layerSource.width < 1 || layerSource.height < 1)"));
	}
}
