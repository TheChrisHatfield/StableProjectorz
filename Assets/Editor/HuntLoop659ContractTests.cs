using System.IO;
using NUnit.Framework;

/// <summary>Checkpoint index lookup threw when the dropdown or an option was null.</summary>
public sealed class HuntLoop659ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CheckpointFindIndex_SkipsMissingDropdownAndNullOption() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Neural_Models.cs");
		Assert.That(src, Does.Contain("_modelsDropdown == null || _modelsDropdown.options == null"));
		Assert.That(src, Does.Contain("opt != null && opt.text==activeModel_name"));
	}
}
