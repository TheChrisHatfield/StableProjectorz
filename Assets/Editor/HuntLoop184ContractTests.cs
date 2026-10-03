using System.IO;
using NUnit.Framework;

public sealed class HuntLoop184ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void DelightStackReject_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "TextureTools", "Delight", "Delight_MGR.cs");
		Assert.That(src, Does.Contain("Delighter can't work with stacks"));
		Assert.That(src, Does.Contain("Viewport_StatusText.instance?.ShowStatusText(msg, false, 4, false)"));
	}
}
