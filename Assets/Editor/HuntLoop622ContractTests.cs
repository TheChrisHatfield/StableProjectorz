using System.IO;
using NUnit.Framework;

/// <summary>Batches larger than 8 were split as a 1x1 sheet, so only one tiled image was kept.</summary>
public sealed class HuntLoop622ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SubImageGrid_UsesSqrtRows() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "TextureTools_SPZ.cs");
		Assert.That(src, Does.Contain("Mathf.RoundToInt(Mathf.Sqrt(batchSize))"));
		Assert.That(src, Does.Not.Contain("default: numRows = numCols = 1"));
	}
}
