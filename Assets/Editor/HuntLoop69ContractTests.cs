using System.IO;
using NUnit.Framework;

/// <summary>
/// The color inpaint mask allocated from the content camera before the workflow ribbon existed.
/// </summary>
public sealed class HuntLoop69ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ColorInpaintMask_SkipsMissingCameraRibbonAndRenderer() {
		string mask = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_ScreenMasker_Original.cs");
		Assert.That(mask, Does.Contain("if (arg == null) return"));
		Assert.That(mask, Does.Contain("if (!Alloc_ScreenMaskRT_maybe()) return"));
		Assert.That(mask, Does.Contain("bool Alloc_ScreenMaskRT_maybe()"));
		Assert.That(mask, Does.Contain("if (content == null) return false"));
		Assert.That(mask, Does.Contain("WorkflowRibbon_UI.instance == null"));
		Assert.That(mask, Does.Contain("if (renderer == null || arg == null || modeRibbon == null || objectUV_brushedColorRGBA == null) return"));
		Assert.That(mask, Does.Contain("if (BlurTextures_MGR.instance == null) return"));
	}
}
