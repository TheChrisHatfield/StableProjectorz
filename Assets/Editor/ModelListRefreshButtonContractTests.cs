using System.IO;
using NUnit.Framework;

/// <summary>
/// Drag-drop checkpoint copy asks WebUI to rescan, and the Model dropdown has a Refresh control.
/// </summary>
public sealed class ModelListRefreshButtonContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ModelDropdown_HasRefreshThatRescansCheckpoints() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Neural_Models.cs");
		Assert.That(src, Does.Contain("ModelListRefresh"));
		Assert.That(src, Does.Contain("Glyph"));
		Assert.That(src, Does.Contain("PlaceModelRefreshButton"));
		Assert.That(src, Does.Contain("ModelRefreshArrowSprite"));
		Assert.That(src, Does.Not.Contain("tmp.text = \"Refresh\""));
		Assert.That(src, Does.Contain("/refresh-checkpoints"));
		Assert.That(src, Does.Contain("OnRefreshModelListClicked"));
		// Icon-only beside the dropdown. Start and finish copy use the viewport status line.
		Assert.That(src, Does.Contain("Refreshing model list…"));
		Assert.That(src, Does.Contain("Model list refresh complete."));
		Assert.That(src, Does.Not.Contain("ShowRefreshStatus"));
		Assert.That(src, Does.Not.Contain("EnsureRefreshStatusLabel"));
		Assert.That(src, Does.Contain("RemoveRefreshStatusLabel"));
		Assert.That(src, Does.Contain("ThemeModelRefreshButton"));
		Assert.That(src, Does.Contain("ShouldRecolorBoundChrome"));
		Assert.That(src, Does.Contain("BindAdaptiveHoverTips"));
		Assert.That(src, Does.Contain("SdAdaptiveStackTooltips"));
		Assert.That(File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			Path.Combine("Assets", "_gm", "Features", "StableDiffusion", "Input Panel",
				"SdAdaptiveStackTooltips.cs"))),
			Does.Contain("GetComponentInChildren<CanShowTooltip_UI>"));
	}

	[Test]
	public void ModelAndVaePrefabs_FluxKontextCopyNotSdxlOnly() {
		string models = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel",
			"SD models (dropdown).prefab");
		string vae = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel",
			"SD VAE (dropdown).prefab");
		Assert.That(models, Does.Contain("FLUX.1 / Kontext"));
		Assert.That(models, Does.Contain("ae.safetensors"));
		Assert.That(models, Does.Not.Contain("instead of <b>SD 1.5</b>"));
		Assert.That(vae, Does.Contain("ae.safetensors"));
		Assert.That(vae, Does.Not.Contain("enhancement-filter"));
		string bot = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel",
			"bot sub section.prefab");
		Assert.That(bot, Does.Not.Contain("Checkpoint for Gen Art"),
			"Sampler caption tooltip must not keep Model-dropdown copy.");
		Assert.That(bot, Does.Contain("Keep Euler for Flux"));
	}
}
