using System.IO;
using NUnit.Framework;

public sealed class HuntLoop435ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop435_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "SD_BrushRibbon_UI_Direction.cs");
		Assert.That(src, Does.Contain("Cursor_UI.instance?.SetCursorColor(Color.black);"));
	}
}
