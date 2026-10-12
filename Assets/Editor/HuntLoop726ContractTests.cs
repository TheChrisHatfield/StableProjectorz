using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing loadModel button so the rest of setup still runs.</summary>
public sealed class HuntLoop726ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt726_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Models", "ModelsHandler_3D_UI.cs");
		Assert.That(src, Does.Contain(@"if (_loadModel_button != null)"));
		Assert.That(src, Does.Contain(@"_loadModel_button.onClick.AddListener( OnImportModel_button );"));
		Assert.That(src, Does.Contain("var importHover = _loadModel_button.GetComponent<MouseHoverSensor_UI>();"));
		Assert.That(src, Does.Contain("if (importHover != null)"));
	}
}
