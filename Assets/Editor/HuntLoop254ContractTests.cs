using System.IO;
using NUnit.Framework;

public sealed class HuntLoop254ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt254_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "Paint", "PaintTab", "PaintTab_CollectPaintUI.cs");
		Assert.That(src, Does.Contain(@"					Viewport_StatusText.instance?.ShowStatusText(""Swatch added"", false, 1.5f, false);"));
	}
}
