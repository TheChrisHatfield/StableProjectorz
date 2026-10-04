using System.IO;
using NUnit.Framework;

public sealed class PaintLayerNullSlotContractTests {

	[Test]
	public void LayerEdits_SkipANullSlot() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Paint", "Layers", "PaintLayerStack_MGR.cs"));
		Assert.That(src, Does.Contain("if (removed != null) removed.Dispose();"));
		Assert.That(src, Does.Contain("if (layer != null) layer.Dispose();"));
		Assert.That(src, Does.Contain("if (layer == null || layer.Visible == visible) return;"));
		Assert.That(src, Does.Contain("if (layer != null && layer.EnsureContent"));
	}
}
