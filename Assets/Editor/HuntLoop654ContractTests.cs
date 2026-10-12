using System.IO;
using NUnit.Framework;

/// <summary>A VAE with a null or empty model_name still became a blank dropdown option.</summary>
public sealed class HuntLoop654ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void VaeList_SkipsEmptyName() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_VAE.cs");
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(model.model_name)) continue;"));
		Assert.That(src, Does.Not.Contain("new TMP_Dropdown.OptionData(model.model_name ?? \"\")"));
	}
}
