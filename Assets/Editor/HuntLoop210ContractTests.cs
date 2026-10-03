using System.IO;
using NUnit.Framework;

public sealed class HuntLoop210ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void HiddenLayerPaint_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_MaskPainter.cs");
		Assert.That(src, Does.Contain("Active layer is hidden"));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText("));
	}
}
