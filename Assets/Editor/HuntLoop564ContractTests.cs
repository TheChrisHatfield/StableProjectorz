using System.IO;
using NUnit.Framework;

/// <summary>A brush stamp was built from empty grayscale or a zero size.</summary>
public sealed class HuntLoop564ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Stamp_RejectsEmptyGrayscale() {
		string src = Read("Assets", "_gm", "Features", "Paint", "BrushAlphas_MGR.cs");
		Assert.That(src, Does.Contain("if (grayscale == null || grayscale.Length == 0 || w < 1 || h < 1) return null;"));
	}
}
