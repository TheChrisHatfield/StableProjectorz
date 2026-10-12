using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing showInExplorer button so the rest of setup still runs.</summary>
public sealed class HuntLoop718ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt718_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_CatalogueRow_UI.cs");
		Assert.That(src, Does.Contain(@"if (_showInExplorer_button != null)"));
		Assert.That(src, Does.Contain(@"_showInExplorer_button.onClick.AddListener(OnButton_ShowInExplorer);"));
	}
}
