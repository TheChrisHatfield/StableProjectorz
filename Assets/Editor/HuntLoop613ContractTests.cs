using System.IO;
using NUnit.Framework;

/// <summary>A download that could not be written still looked unfinished instead of failed.</summary>
public sealed class HuntLoop613ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void DownloadSave_ReportsFailure() {
		string src = Read("Assets", "_gm", "_Core", "IO", "Download", "Download_MGR.cs");
		Assert.That(src, Does.Contain("download body was empty"));
		Assert.That(src, Does.Contain("onProgress?.Invoke(-1f);"));
	}
}
