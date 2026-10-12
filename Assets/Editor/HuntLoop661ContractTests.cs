using System.IO;
using NUnit.Framework;

/// <summary>Listing VAEs threw or returned a blank label when an option was null.</summary>
public sealed class HuntLoop661ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void VaeListNames_SkipsNullOption() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_VAE.cs");
		Assert.That(src, Does.Contain("if (opt == null || string.IsNullOrEmpty(opt.text)) continue;"));
	}
}
