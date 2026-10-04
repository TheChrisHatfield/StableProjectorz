using System.IO;
using NUnit.Framework;

public sealed class BackgroundPainterFinalizeNullGuardContractTests {

	[Test]
	public void FinalizeStroke_SkipsMissingBlitMaterialAndRenderer() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "BG painter", "Background_Painter.cs"));
		Assert.That(src, Does.Contain("if (mat == null) return"));
		Assert.That(src, Does.Contain("if (mat == null || renderUdims.texArray == null) return"));
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.ReRenderAll_soon()"));
	}
}
