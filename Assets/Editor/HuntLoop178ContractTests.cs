using System.IO;
using NUnit.Framework;

public sealed class HuntLoop178ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PaintLayersMissing_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI.cs");
		Assert.That(src, Does.Contain("Paint layers not available"));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText"));
	}
}
