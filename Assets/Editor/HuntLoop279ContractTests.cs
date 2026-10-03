using System.IO;
using NUnit.Framework;

public sealed class HuntLoop279ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt279_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "AddonManager_UI.cs");
		Assert.That(src, Does.Contain(@"					Viewport_StatusText.instance?.PreferVIsible(this);"));
	}
}
