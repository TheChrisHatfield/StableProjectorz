using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing singleImage toggle so the rest of setup still runs.</summary>
public sealed class HuntLoop708ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt708_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_All_ImageInputs_UI.cs");
		Assert.That(src, Does.Contain(@"if (_singleImage_toggle != null)"));
		Assert.That(src, Does.Contain(@"_singleImage_toggle.onValueChanged.AddListener(OnTab_SingleImage);"));
	}
}
