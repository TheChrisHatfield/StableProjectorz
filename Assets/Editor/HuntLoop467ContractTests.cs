using System.IO;
using NUnit.Framework;

public sealed class HuntLoop467ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop467_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "PaintTab", "PaintTab_LayersPanel_UI.cs");
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.EnsureInpaintColorLayerAppliedForCapture();"));
	}
}
