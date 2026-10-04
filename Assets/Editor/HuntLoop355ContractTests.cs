using System.IO;
using NUnit.Framework;

public sealed class HuntLoop355ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop355_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "FastPath_API.cs");
		Assert.That(src, Does.Contain("BrushRibbon_UI.instance?.SetBrushRoundness(r01);"));
	}
}
