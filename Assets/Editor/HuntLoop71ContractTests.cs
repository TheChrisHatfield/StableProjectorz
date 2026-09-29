using System.IO;
using NUnit.Framework;

/// <summary>
/// Inpaint screen-mask capture and the fade overlay threw when the ribbon, masker, painter, or info texture was missing.
/// </summary>
public sealed class HuntLoop71ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ScreenMask_SkipsMissingRibbonMaskerAndOverlay() {
		string dispatcher = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_ScreenMasker.cs");
		Assert.That(dispatcher, Does.Contain("ribbon == null || _masker_emptyNothing == null || _masker_original == null"));

		string painter = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_MaskPainter.cs");
		Assert.That(painter, Does.Contain("forMask == null || _inpaintScreenMasker == null"));
		Assert.That(painter, Does.Contain("skipAntiEdgeRT == null || antiEdgeRT == null"));
		Assert.That(painter, Does.Contain("_inpaintScreenMasker != null ? _inpaintScreenMasker.ScreenMask_ContentRT_ref(withAntiEdge) : null"));

		string vis = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_MaskVisualizer_UI.cs");
		Assert.That(vis, Does.Contain("if (_show_ScreenMask_ui_image == null) return"));
		Assert.That(vis, Does.Contain("if (inp == null) return"));
		Assert.That(vis, Does.Contain("Inpaint_DummyTextMaker.instance != null"));
		Assert.That(vis, Does.Contain("if (mat == null) return false"));
	}
}
