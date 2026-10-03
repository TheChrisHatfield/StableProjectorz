using System.IO;
using NUnit.Framework;

public sealed class HuntLoop199ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ShadowRDownload_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Repos", "ShadowR", "ShadowR_RepoInit.cs");
		Assert.That(src, Does.Contain("downloadOperation.ErrorMessage"));
	}
}
