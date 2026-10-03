using System.IO;
using NUnit.Framework;

/// <summary>
/// Building a generate payload read dropdown.value even when it was past the option list.
/// </summary>
public sealed class HuntLoop126ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SelectedCatalog_RejectsValuePastOptions() {
		foreach (string file in new[] { "SD_Neural_Models.cs", "SD_VAE.cs", "SD_Samplers.cs", "SD_Scheduler.cs" }) {
			string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", file);
			Assert.That(src, Does.Contain(">= _"), file);
			Assert.That(src, Does.Contain("== null ||"), file);
		}
		string models = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Neural_Models.cs");
		Assert.That(models, Does.Contain("ix >= _modelsDropdown.options.Count"));
	}
}
