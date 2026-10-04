using System.IO;
using NUnit.Framework;

public sealed class HuntLoop437ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop437_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_MaskPainter.cs");
		Assert.That(src, Does.Contain("Cursor_UI.instance?.SetCursorColor(sd.isPositive ? Color.white : Color.black);"));
	}
}
