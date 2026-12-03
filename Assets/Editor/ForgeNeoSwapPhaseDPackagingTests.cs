using System.IO;
using NUnit.Framework;

/// <summary>forge-neo-swap Phase D (R6 D1): true Forge Neo preferred packaging.</summary>
public sealed class ForgeNeoSwapPhaseDPackagingTests {

	[Test]
	public void BuildForTesting_PrefersTrueNeoClone() {
		string path = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "Editor", "BuildForTesting.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("WebuiPreferredFolderName"));
		Assert.That(src, Does.Contain("sd-webui-forge-neo"));
		Assert.That(src, Does.Contain("Haoming02/sd-webui-forge-classic"));
		Assert.That(src, Does.Contain("--branch"));
		Assert.That(src, Does.Contain("ResolvePreferredWebuiSource"));
		Assert.That(src, Does.Not.Contain("Panchovix/stable-diffusion-webui-reForge.git"));
	}

	[Test]
	public void SetupEditor_HasTrueNeoMenu() {
		string path = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "Editor", "SetupWebuiForge_Editor.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("Setup WebUI Forge Neo"));
		Assert.That(src, Does.Contain("Haoming02/sd-webui-forge-classic"));
		Assert.That(src, Does.Contain("FORGE_NEO_TRUE_REPO"));
	}

	[Test]
	public void RestartDefault_UsesNeoFolderAndWebuiUserBat() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Webui", "RestartTheWebui.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("WebuiFolderNameNeo"));
		Assert.That(src, Does.Contain("webui-user.bat"));
	}

	[Test]
	public void Vae_PrefersSdVaeWithFallback() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_VAE.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("isForgeFamilyWebui_detected"));
		Assert.That(src, Does.Contain("/sd-vae"));
		Assert.That(src, Does.Contain("urlFallback"));
	}
}
