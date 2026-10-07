using System.IO;
using NUnit.Framework;
using spz;

public sealed class HuntLoop271ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt271_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Webui", "Launch_WebUI_bat_File.cs");
		Assert.That(src, Does.Contain(@"	        Viewport_StatusText.instance?.ShowStatusText(msg, false, 120f, true);"));
		Assert.That(src, Does.Contain("ReportProgress(progress01)"));
		Assert.That(LaunchWebUIBatFile.ModelLoadApproach01(0f), Is.EqualTo(0.02f).Within(0.001f));
		Assert.That(LaunchWebUIBatFile.ModelLoadApproach01(40f), Is.GreaterThan(0.5f));
		Assert.That(LaunchWebUIBatFile.ModelLoadApproach01(40f), Is.LessThan(LaunchWebUIBatFile.ModelLoadApproach01(120f)));
		Assert.That(LaunchWebUIBatFile.ModelLoadApproach01(600f), Is.EqualTo(0.95f).Within(0.001f));
		Assert.That(src, Does.Contain("NotifyCheckpointLoadStarted"));
		Assert.That(src, Does.Contain("NotifyCheckpointLoadFinished"));

		string options = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Options_Fetcher.cs");
		Assert.That(options, Does.Contain("IsPostingOptions = true"));
		Assert.That(options, Does.Contain("LaunchWebUIBatFile.NotifyCheckpointLoadStarted()"));
		Assert.That(options, Does.Contain("LaunchWebUIBatFile.NotifyCheckpointLoadFinished(!isBad)"));

		string ping = Read("Assets", "_gm", "Features", "Connection", "ConnectionPanel_UI.cs");
		Assert.That(ping, Does.Contain("SD_Options_Fetcher.instance.IsPostingOptions"));
	}
}
