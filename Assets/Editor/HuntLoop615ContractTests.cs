using System.IO;
using NUnit.Framework;

/// <summary>Layer composite left the active render target on a UDIM slice.</summary>
public sealed class HuntLoop615ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SliceComposite_RestoresActiveTarget() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Layers", "PaintLayerStack_MGR.cs");
		Assert.That(src, Does.Contain("RenderTexture prevActive = RenderTexture.active;"));
		Assert.That(src, Does.Contain("RenderTexture.active = prevActive;"));
	}
}
