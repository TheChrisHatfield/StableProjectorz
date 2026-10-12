using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing mesh toggle so the rest of setup still runs.</summary>
public sealed class HuntLoop711ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt711_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_VideoPreview_UI.cs");
		Assert.That(src, Does.Contain(@"if (_mesh_toggle != null)"));
		Assert.That(src, Does.Contain(@"_mesh_toggle.onValueChanged.AddListener( isOn => OnVideoTypeToggle(_mesh_toggle, isOn) );"));
	}
}
