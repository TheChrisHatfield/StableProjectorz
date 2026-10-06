using System.IO;
using NUnit.Framework;

/// <summary>HDR merge sorted a missing exposure list and sampled a null bracket.</summary>
public sealed class HuntLoop566ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void HdrMerge_RejectsEmptyOrNullBrackets() {
		string src = Read("Assets", "_gm", "Features", "Skybox + Background", "MergeTextures_intoHDR.cs");
		Assert.That(src, Does.Contain("if (exposures == null || exposures.Length == 0) return null;"));
		Assert.That(src, Does.Contain("if (exposures[i].texture == null) continue;"));
	}
}
