using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing import andKeepIcons button so the rest of setup still runs.</summary>
public sealed class HuntLoop728ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt728_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Models", "ModelsHandler_3D_UI.cs");
		Assert.That(src, Does.Contain(@"if (_import_andKeepIcons_button != null)"));
		Assert.That(src, Does.Contain(@"_import_andKeepIcons_button.onClick.AddListener( OnImportModel_andKeepIcons_button );"));
	}
}
