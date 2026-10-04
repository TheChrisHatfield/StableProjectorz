using System.IO;
using NUnit.Framework;

public sealed class HuntLoop438ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop438_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_MaskPainter.cs");
		Assert.That(src, Does.Contain("Cursor_UI.instance?.SetCursorColor(c);"));
	}
}
