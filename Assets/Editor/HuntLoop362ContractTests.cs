using System.IO;
using NUnit.Framework;

public sealed class HuntLoop362ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop362_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Launch_Addons_Bat_File.cs");
		Assert.That(src, Does.Contain("AddonManager_UI.instance?.ShowRestartStatus(FormatRestartLaunchFailure(editorFailKind), false);"));
	}
}
