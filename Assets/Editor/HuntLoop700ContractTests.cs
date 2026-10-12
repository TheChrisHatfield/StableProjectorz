using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing rembg button so the rest of setup still runs.</summary>
public sealed class HuntLoop700ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt700_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_WorkflowOptionsRibbon_UI.cs");
		Assert.That(src, Does.Contain(@"if (_rembg_button != null)"));
		Assert.That(src, Does.Contain(@"_rembg_button.onClick.AddListener( OnButton_RemBG );"));
	}
}
