using System.IO;
using NUnit.Framework;

public sealed class HuntLoop481ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop481_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Repos", "RepositoryCloner.cs");
		Assert.That(src, Does.Contain("Download_MGR.instance?.DownloadFile(url, filePath, onProgress, false);"));
	}
}
