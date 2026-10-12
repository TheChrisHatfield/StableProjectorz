using System.IO;
using NUnit.Framework;

/// <summary>Ignore a ControlNet thumb click that has no unit or preview panel instead of throwing.</summary>
public sealed class HuntLoop693ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt693_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnits_ThumbsList_UI.cs");
		Assert.That(src, Does.Contain(@"if (clickedThumb == null || clickedThumb._myUnit == null || _unit_previewPanel == null) return;"));
	}
}
