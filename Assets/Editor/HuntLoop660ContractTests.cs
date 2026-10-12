using System.IO;
using NUnit.Framework;

/// <summary>Listing checkpoints threw or returned a blank label when an option was null.</summary>
public sealed class HuntLoop660ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CheckpointListNames_SkipsNullOption() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Neural_Models.cs");
		Assert.That(src, Does.Contain("if (opt == null || string.IsNullOrEmpty(opt.text)) continue;"));
	}
}
