using System.IO;
using NUnit.Framework;

/// <summary>A batch larger than the grid sampled a negative row, and a zero texture was cloned.</summary>
public sealed class HuntLoop556ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SubImages_StopAtGridAndRejectEmptySource() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "TextureTools_SPZ.cs");
		Assert.That(src, Does.Contain("if (combinedTexture == null || batchSize < 1) return System.Array.Empty<Texture2D>();"));
		Assert.That(src, Does.Contain("int count = Mathf.Min(batchSize, numRows * numCols);"));
		Assert.That(src, Does.Contain("if(from==null || from.width < 1 || from.height < 1){ return; }"));
		Assert.That(src, Does.Contain("if(from==null || from.width < 1 || from.height < 1){ return null; }"));
	}
}
