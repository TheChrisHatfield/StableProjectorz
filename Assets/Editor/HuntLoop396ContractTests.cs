using System.IO;
using NUnit.Framework;

public sealed class HuntLoop396ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop396_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Icons", "SkyboxBackground_Rect_UI.cs");
		Assert.That(src, Does.Contain("SkyboxBackground_MGR.instance?.InitOther(this);"));
	}
}
