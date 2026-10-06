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
		Assert.That(src, Does.Contain("tmp.text = \"Refresh\""));
		Assert.That(src, Does.Contain("/refresh-checkpoints"));
		Assert.That(src, Does.Contain("OnRefreshModelListClicked"));
		Assert.That(src, Does.Contain("ThemeModelRefreshButton"));
		Assert.That(src, Does.Contain("ShouldRecolorBoundChrome"));
	}
}
