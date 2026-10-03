using System.IO;
using NUnit.Framework;

/// <summary>
/// A null VAE name during catalog refresh threw before None/Automatic were inserted.
/// Picking a VAE also threw when the options sender or loading animation was missing.
/// </summary>
public sealed class HuntLoop133ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void VaeRefresh_SurvivesNullNamesAndMissingSender() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_VAE.cs");
		Assert.That(src, Does.Contain("opt.text != null && opt.text.ToLower() == \"none\""));
		Assert.That(src, Does.Contain("if (options == null || _vaeDropdown == null) return;"));
		Assert.That(src, Does.Contain("SD_Options_Fetcher.instance?.SubmitOptions_Asap()"));
		Assert.That(src, Does.Contain("if (_isLoading_anim == null) return;"));
		Assert.That(src, Does.Not.Contain("SD_Options_Fetcher.instance.SubmitOptions_Asap()"));
	}
}
