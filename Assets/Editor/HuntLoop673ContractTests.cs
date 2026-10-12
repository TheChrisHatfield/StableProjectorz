using System.IO;
using NUnit.Framework;

/// <summary>Checkpoint dropdown Start threw when the models dropdown was unbound.</summary>
public sealed class HuntLoop673ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CheckpointStart_SkipsMissingDropdown() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Neural_Models.cs");
		Assert.That(src, Does.Contain("if (_modelsDropdown != null)"));
		Assert.That(src, Does.Contain("_modelsDropdown.onValueChanged.AddListener( OnDropdown_EntryPicked )"));
	}
}
