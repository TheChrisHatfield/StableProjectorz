using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing openPanel button so the rest of setup still runs.</summary>
public sealed class HuntLoop733ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt733_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "AddonManager_UI.cs");
		Assert.That(src, Does.Contain(@"if (_openPanel_button != null)"));
		Assert.That(src, Does.Contain(@"_openPanel_button.onClick.AddListener(OpenPanel);"));
	}
}
