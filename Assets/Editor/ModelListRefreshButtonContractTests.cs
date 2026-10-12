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
		// Icon-only. Bug sweeps keep restoring sampler-row status copy; do not delete these asserts.
		Assert.That(src, Does.Not.Contain("Refresh complete"));
		Assert.That(src, Does.Not.Contain("Model list refresh complete."));
		Assert.That(src, Does.Not.Contain("Refreshing"));
		Assert.That(src, Does.Not.Contain("ShowRefreshStatus"));
		Assert.That(src, Does.Not.Contain("EnsureRefreshStatusLabel"));
		Assert.That(src, Does.Contain("RemoveRefreshStatusLabel"));
		Assert.That(src, Does.Contain("ThemeModelRefreshButton"));
		Assert.That(src, Does.Contain("ShouldRecolorBoundChrome"));
	}
}
