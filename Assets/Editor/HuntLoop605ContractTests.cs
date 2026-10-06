using System.IO;
using NUnit.Framework;

/// <summary>VAE lookup used the dropdown before checking that it exists.</summary>
public sealed class HuntLoop605ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void VaeLookup_SkipsMissingDropdown() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_VAE.cs");
		Assert.That(src, Does.Contain("if (_vaeDropdown == null || _vaeDropdown.options == null || _vaeDropdown.options.Count == 0)"));
	}
}
