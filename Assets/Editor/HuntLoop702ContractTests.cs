using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing showAlphaOnly toggle so the rest of setup still runs.</summary>
public sealed class HuntLoop702ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt702_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_WorkflowOptionsRibbon_UI.cs");
		Assert.That(src, Does.Contain(@"if (_showAlphaOnly_toggle != null)"));
		Assert.That(src, Does.Contain(@"_showAlphaOnly_toggle.onValueChanged.RemoveListener(OnOptionToggleChromeChanged);"));
	}
}
