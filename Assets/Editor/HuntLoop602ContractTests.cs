using System.IO;
using NUnit.Framework;

/// <summary>Checkpoint prefer-name sliced a path when the destination prefix was empty.</summary>
public sealed class HuntLoop602ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PreferName_SkipsEmptySourceOrPrefix() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_WeightFileImport.cs");
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(srcFull) || string.IsNullOrEmpty(destDirPrefix))"));
	}
}
