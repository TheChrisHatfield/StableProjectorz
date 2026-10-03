using System.IO;
using NUnit.Framework;

public sealed class HuntLoop253ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt253_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "BrushRibbon_UI_AlphaPicker.cs");
		Assert.That(src, Does.Contain(@"				if (Viewport_StatusText.instance != null)
					Viewport_StatusText.instance?.ShowStatusText(
						deleteFilePermanently ? ""Brush file deleted and removed from presets."" : ""Brush removed from presets."","));
	}
}
