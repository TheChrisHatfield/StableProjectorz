using System.IO;
using NUnit.Framework;

/// <summary>Skip the ShadowR progress bar when its fill child is missing so the download can continue.</summary>
public sealed class HuntLoop695ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt695_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "Repos", "ShadowR", "ShadowR_RepoInit.cs");
		Assert.That(src, Does.Contain(@"if (_progressTransform == null || _progressTransform.childCount == 0) return;"));
	}
}
