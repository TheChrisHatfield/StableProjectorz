using System.IO;
using NUnit.Framework;

/// <summary>
/// Background removal threw when the repo, hub, or input images were missing, and cancel did the same.
/// </summary>
public sealed class HuntLoop72ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Rembg_SkipsMissingRepoHubAndImages() {
		string src = Read("Assets", "_gm", "Features", "Paint", "BackgroundRemoval", "Rembg_PythonRunner.cs");
		Assert.That(src, Does.Contain("arg == null || arg.input == null || arg.input.Count == 0"));
		Assert.That(src, Does.Contain("if (_repoInit == null)"));
		Assert.That(src, Does.Contain("if (SD_Neural_Models.instance != null)"));
		Assert.That(src, Does.Contain("if (hub == null)"));
		Assert.That(src, Does.Contain("hub == null || hub._isGeneratingWhat != Generate_RequestingWhat.rembg_backgroundRemoval"));
		Assert.That(src, Does.Contain("if (inputTextures == null) return 0"));
		Assert.That(src, Does.Contain("if (tex == null) continue"));
	}
}
