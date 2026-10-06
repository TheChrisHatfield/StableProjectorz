using System.IO;
using NUnit.Framework;

/// <summary>
/// Closing the ControlNet preview used to throw when a hover rect or the panel canvas group was already gone.
/// </summary>
public sealed class HuntLoop543ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void HidePanel_SkipsMissingHoverAndPanel() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnits_ThumbsList_UI.cs");
		Assert.That(src, Does.Contain("if (_listHover[i] == null) continue;"));
		Assert.That(src, Does.Contain("_unit_previewPanel_canvGrp == null || _unit_previewPanel == null"));
	}
}
