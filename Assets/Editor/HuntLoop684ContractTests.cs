using System.IO;
using NUnit.Framework;

/// <summary>Avoid NSFW is a negative-prompt flag. Toggling it must not relaunch WebUI or hold catalogs.</summary>
public sealed class HuntLoop684ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void AvoidNsfw_DoesNotRestartWebUi() {
		string settings = Read("Assets", "_gm", "Features", "Settings", "Settings_MGR.cs");
		int start = settings.IndexOf("void set_avoid_NSFW_generations");
		int end = settings.IndexOf("void tryLoad_avoid_NSFW_generations");
		Assert.That(start, Is.GreaterThanOrEqualTo(0));
		Assert.That(end, Is.GreaterThan(start));
		string setter = settings.Substring(start, end - start);
		Assert.That(setter, Does.Contain("_settingsInSessionApplyEnabled"));
		Assert.That(setter, Does.Contain("ShowStatusText"));
		Assert.That(setter, Does.Contain("false, 3f, false"));
		Assert.That(setter, Does.Not.Contain("LaunchWebUI"));
		Assert.That(setter, Does.Not.Contain("HoldSdCatalogs"));
		Assert.That(setter, Does.Not.Contain("NotifyWebUiLaunchStarted"));
		Assert.That(setter, Does.Not.Contain("ShowStickyMsg"));

		string payload = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs");
		Assert.That(payload, Does.Contain("get_avoid_NSFW_generations()"));
		Assert.That(payload, Does.Contain(", NSFW, sex, porn, penis, vagina"));
	}
}
