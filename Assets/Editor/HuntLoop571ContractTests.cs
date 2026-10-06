using System.IO;
using NUnit.Framework;

/// <summary>HDR sphere combine allocated a depth target from a missing or empty depth image.</summary>
public sealed class HuntLoop571ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void HdrCombine_StopsWhenDepthHasNoSize() {
		string src = Read("Assets", "_gm", "Features", "Skybox + Background", "HDR_PanoSkybox_MGR.cs");
		Assert.That(src, Does.Contain("if (depth == null || guessedDepth == null || depth.width < 1 || depth.height < 1) return null;"));
		Assert.That(src, Does.Contain("if (combinedDepth == null)"));
	}
}
