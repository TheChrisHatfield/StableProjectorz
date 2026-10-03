using System.IO;
using NUnit.Framework;

/// <summary>
/// An empty checkpoint name threw while stripping the extension, so the model list never applied.
/// </summary>
public sealed class HuntLoop134ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CheckpointRefresh_SurvivesEmptyNameAndMissingSender() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Neural_Models.cs");
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(modelName)) return \"\";"));
		Assert.That(src, Does.Contain("if (options == null || _modelsDropdown == null) return;"));
		Assert.That(src, Does.Contain("if (_isLoading_anim == null) return;"));
		Assert.That(src, Does.Not.Contain("SD_Options_Fetcher.instance.SubmitOptions_Asap()"));
	}
}
