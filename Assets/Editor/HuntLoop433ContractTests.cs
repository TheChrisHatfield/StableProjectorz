using System.IO;
using NUnit.Framework;

public sealed class HuntLoop433ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop433_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "BrushRibbon_UI", "Gen3D_BrushRibbon_UI_Direction.cs");
		Assert.That(src, Does.Contain("Cursor_UI.instance?.SetCursorColor(_brushAdd_Toggle.isOn ? Color.white : Color.black );"));
	}
}
