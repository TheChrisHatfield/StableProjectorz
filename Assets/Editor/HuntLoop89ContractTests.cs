using System.IO;
using NUnit.Framework;

/// <summary>
/// Inpaint mask sizing divided by a zero source height, and the on-screen mask did the same.
/// </summary>
public sealed class HuntLoop89ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void InpaintMaskSize_SkipsZeroHeight() {
		string original = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_ScreenMasker_Original.cs");
		string empty = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_ScreenMasker_EmptyNothing.cs");
		string viz = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_MaskVisualizer_UI.cs");
		Assert.That(original, Does.Contain("if (originalWidth <= 0 || originalHeight <= 0)"));
		Assert.That(empty, Does.Contain("if (originalWidth <= 0 || originalHeight <= 0)"));
		Assert.That(viz, Does.Contain("screenMask_ref.height > 0"));
	}
}
