using System.IO;
using NUnit.Framework;

public sealed class HuntLoop439ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop439_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_MaskPainter.cs");
		Assert.That(src, Does.Contain("PaintLayerStack_MGR.instance?.EnsureResolution(new Vector3Int(width, height, numSlices));"));
	}
}
