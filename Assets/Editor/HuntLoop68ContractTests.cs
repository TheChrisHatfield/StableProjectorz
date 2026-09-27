using System.IO;
using NUnit.Framework;

/// <summary>
/// Empty-nothing inpaint mask threw when the content camera or workflow ribbon was missing.
/// </summary>
public sealed class HuntLoop68ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void EmptyNothingMask_SkipsMissingCameraRibbonAndRenderer() {
		string mask = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_ScreenMasker_EmptyNothing.cs");
		Assert.That(mask, Does.Contain("if (!Alloc_ScreenMaskRT_maybe()) return"));
		Assert.That(mask, Does.Contain("bool Alloc_ScreenMaskRT_maybe()"));
		Assert.That(mask, Does.Contain("if (content == null) return false"));
		Assert.That(mask, Does.Contain("WorkflowRibbon_UI.instance == null"));
		Assert.That(mask, Does.Contain("if (renderer == null || mat == null) return"));
		Assert.That(mask, Does.Contain("if (opts == null || blur == null || helper == null || helper.mask == null) return"));
	}
}
