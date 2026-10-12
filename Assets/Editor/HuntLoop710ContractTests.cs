using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing gauss toggle so the rest of setup still runs.</summary>
public sealed class HuntLoop710ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt710_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_VideoPreview_UI.cs");
		Assert.That(src, Does.Contain(@"if (_gauss_toggle != null)"));
		Assert.That(src, Does.Contain(@"_gauss_toggle.onValueChanged.AddListener( isOn => OnVideoTypeToggle(_gauss_toggle, isOn) );"));
		Assert.That(src, Does.Contain(@"if (_gauss_toggle != null) _gauss_toggle.isOn = true;"));
	}
}
