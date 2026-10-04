using System.IO;
using NUnit.Framework;

public sealed class HuntLoop316ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop316_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "AddonManager_UI.cs");
		Assert.That(src, Does.Contain("Addon_MGR.instance?.RebuildRibbonOnlyFullscreenDockAfterHostUi();"));
	}
}
