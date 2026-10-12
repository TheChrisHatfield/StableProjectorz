using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing saveAddonSettings button so the rest of setup still runs.</summary>
public sealed class HuntLoop734ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt734_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "AddonManager_UI.cs");
		Assert.That(src, Does.Contain(@"if (_saveAddonSettings_button != null)"));
		Assert.That(src, Does.Contain(@"_saveAddonSettings_button.onClick.RemoveAllListeners();"));
	}
}
