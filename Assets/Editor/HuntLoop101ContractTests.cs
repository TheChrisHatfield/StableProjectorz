using System.IO;
using NUnit.Framework;

/// <summary>
/// Shadow_R download progress divided by an empty file list and cancelled through a missing download manager.
/// </summary>
public sealed class HuntLoop101ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ShadowRDownload_SkipsEmptyListAndMissingManager() {
		string src = Read("Assets", "_gm", "Features", "Repos", "ShadowR", "ShadowR_RepoInit.cs");
		Assert.That(src, Does.Contain("if (_downloads == null || _downloads.Length == 0)"));
		Assert.That(src, Does.Contain("if (_downloads != null && Download_MGR.instance != null)"));
		Assert.That(src, Does.Contain("if (download.Mirrors == null) continue;"));
	}
}
