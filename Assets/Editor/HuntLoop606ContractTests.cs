using System.IO;
using NUnit.Framework;

/// <summary>Shadow and background helpers treated a missing folder path as a failed file scan.</summary>
public sealed class HuntLoop606ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void FileUtils_SkipEmptyPathAndEmptyExtensionList() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Serialization", "SD_FileUtils.cs");
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(directoryPath)) return;"));
		Assert.That(src, Does.Contain("extensions == null || extensions.Length == 0) return 0"));
		Assert.That(src, Does.Contain("extensions == null || extensions.Length == 0)"));
	}
}
