using System.IO;
using NUnit.Framework;

public sealed class HuntLoop352ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop352_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "FastPath_API.cs");
		Assert.That(src, Does.Contain("BrushRibbon_UI_Size.instance?.SetBrushSpacing(spacing01);"));
	}
}
