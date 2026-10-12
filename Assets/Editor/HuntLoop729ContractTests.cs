using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing selectAll button so the rest of setup still runs.</summary>
public sealed class HuntLoop729ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt729_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Models", "ModelsHandler_3D_UI.cs");
		Assert.That(src, Does.Contain(@"if (_selectAll_button != null)"));
		Assert.That(src, Does.Contain(@"_selectAll_button.onClick.AddListener( OnSelectAll_button );"));
	}
}
