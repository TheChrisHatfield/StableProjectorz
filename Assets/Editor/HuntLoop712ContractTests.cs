using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing radiance toggle so the rest of setup still runs.</summary>
public sealed class HuntLoop712ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt712_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_VideoPreview_UI.cs");
		Assert.That(src, Does.Contain(@"if (_radiance_toggle != null)"));
		Assert.That(src, Does.Contain(@"_radiance_toggle.onValueChanged.AddListener( isOn => OnVideoTypeToggle(_radiance_toggle, isOn) );"));
	}
}
