using System.IO;
using NUnit.Framework;

/// <summary>VAE dropdown Start threw when the VAE dropdown was unbound.</summary>
public sealed class HuntLoop674ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void VaeStart_SkipsMissingDropdown() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_VAE.cs");
		Assert.That(src, Does.Contain("if (_vaeDropdown != null)"));
		Assert.That(src, Does.Contain("_vaeDropdown.onValueChanged.AddListener( OnDropdown_EntryPicked )"));
	}
}
