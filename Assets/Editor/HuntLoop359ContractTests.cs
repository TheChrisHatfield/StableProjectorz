using System.IO;
using NUnit.Framework;

public sealed class HuntLoop359ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop359_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "FastPath_API.cs");
		Assert.That(src, Does.Contain("BrushRibbon_UI_Size.instance?.SetScatterMode((BrushScatterMode)modeInt);"));
	}
}
