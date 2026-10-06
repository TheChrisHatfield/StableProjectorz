using System.IO;
using NUnit.Framework;

/// <summary>The composite fallback read Layers[0] when that slot was empty.</summary>
public sealed class HuntLoop559ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CompositeFallback_SkipsNullFirstLayer() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_MaskPainter.cs");
		Assert.That(src, Does.Contain("var firstLayer = stack.Layers.Count > 0 ? stack.Layers[0] : null;"));
		Assert.That(src, Does.Contain("if (firstLayer != null && firstLayer.Visible && firstLayer.Content != null)"));
	}
}
