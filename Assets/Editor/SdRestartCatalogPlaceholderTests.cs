using System.IO;
using NUnit.Framework;

/// <summary>
/// Restarting Forge left the last model, VAE, sampler, and scheduler names on screen.
/// Those captions must return to the startup "not yet connected" placeholder until Forge is back.
/// </summary>
public sealed class SdRestartCatalogPlaceholderTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Restart_HoldsCatalogsUntilReady() {
		string launch = Read("Assets", "_gm", "Features", "StableDiffusion", "Webui", "Launch_WebUI_bat_File.cs");
		Assert.That(launch, Does.Contain("HoldSdCatalogsForRestart()"));
		Assert.That(launch, Does.Contain("ReleaseSdCatalogs()"));

		string restart = Read("Assets", "_gm", "Features", "StableDiffusion", "Webui", "RestartTheWebui.cs");
		Assert.That(restart, Does.Contain("if (ClearsSdCatalogOnLaunch)"));
		Assert.That(restart, Does.Contain("LaunchWebUIBatFile.HoldSdCatalogsForRestart()"));

		string trellis = Read("Assets", "_gm", "Features", "StableDiffusion", "Webui", "RestartTheWebui_Trellis.cs");
		Assert.That(trellis, Does.Contain("protected override bool ClearsSdCatalogOnLaunch => false;"));

		string place = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SdDisconnectPlaceholder.cs");
		Assert.That(place, Does.Contain("SD_Neural_Models.instance?.ShowNotYetConnected()"));
		Assert.That(place, Does.Contain("SD_VAE.instance?.ShowNotYetConnected()"));
		Assert.That(place, Does.Contain("SD_Samplers.instance?.ShowNotYetConnected()"));
		Assert.That(place, Does.Contain("SD_Scheduler.instance?.ShowNotYetConnected()"));
		Assert.That(place, Does.Contain("dropdown.AddOptions(new List<string> { DisplayText })"));

		foreach (string file in new[] { "SD_Neural_Models.cs", "SD_VAE.cs", "SD_Samplers.cs", "SD_Scheduler.cs" }) {
			string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", file);
			Assert.That(src, Does.Contain("if (SdDisconnectPlaceholder.ShouldHoldCatalogs())"), file);
		}
	}
}
