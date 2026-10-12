using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing multiImage toggle so the rest of setup still runs.</summary>
public sealed class HuntLoop709ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt709_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_All_ImageInputs_UI.cs");
		Assert.That(src, Does.Contain(@"if (_multiImage_toggle != null)"));
		Assert.That(src, Does.Contain(@"_multiImage_toggle.onValueChanged.AddListener(OnTab_MultiImage);"));
	}
}
