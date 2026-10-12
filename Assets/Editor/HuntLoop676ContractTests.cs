using System.IO;
using NUnit.Framework;

/// <summary>Restart WebUI threw on Start when the launch or file button was unbound.</summary>
public sealed class HuntLoop676ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void RestartWebui_SkipsMissingButtons() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Webui", "RestartTheWebui.cs");
		Assert.That(src, Does.Contain("if (_launchButton != null)"));
		Assert.That(src, Does.Contain("if (_fileButton != null)"));
	}
}
