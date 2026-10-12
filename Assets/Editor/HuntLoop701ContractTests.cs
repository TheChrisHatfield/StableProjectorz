using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing makeScreenshots toggle so the rest of setup still runs.</summary>
public sealed class HuntLoop701ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt701_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_WorkflowOptionsRibbon_UI.cs");
		Assert.That(src, Does.Contain(@"if (_makeScreenshots_toggle != null)"));
		Assert.That(src, Does.Contain(@"_makeScreenshots_toggle.onValueChanged.AddListener( OnMakeScreenshotsToggle );"));
		Assert.That(src, Does.Contain(@"if (_makeScreenshots_toggle != null) _makeScreenshots_toggle.isOn = true;"));
		Assert.That(src, Does.Contain(@"if (_makeScreenshots_toggle != null) _makeScreenshots_toggle.isOn = false;"));
	}
}
