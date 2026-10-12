using System.IO;
using NUnit.Framework;

/// <summary>Stop opening the ControlNet preview when its canvas group is missing after the unit data is copied.</summary>
public sealed class HuntLoop694ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt694_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnits_ThumbsList_UI.cs");
		Assert.That(src, Does.Contain(@"if (_unit_previewPanel_canvGrp == null) return;"));
	}
}
