using System.IO;
using NUnit.Framework;

/// <summary>
/// A blank Forge launch path used to call Directory.GetParent and then start a process with an empty command.
/// </summary>
public sealed class HuntLoop545ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void BlankLaunchPath_ReturnsBeforeParentLookup() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Webui", "Launch_WebUI_bat_File.cs");
		Assert.That(src, Does.Contain("if (string.IsNullOrWhiteSpace(webuiFilePath))"));
		string restart = Read("Assets", "_gm", "Features", "StableDiffusion", "Webui", "RestartTheWebui.cs");
		Assert.That(restart, Does.Contain("if (string.IsNullOrWhiteSpace(launchPath))"));
	}
}
