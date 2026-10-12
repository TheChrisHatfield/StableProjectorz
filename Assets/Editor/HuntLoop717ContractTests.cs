using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing moreInfo button so the rest of setup still runs.</summary>
public sealed class HuntLoop717ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt717_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_CatalogueRow_UI.cs");
		Assert.That(src, Does.Contain(@"if (_moreInfo_button != null)"));
		Assert.That(src, Does.Contain(@"_moreInfo_button.onClick.AddListener(OnButton_MoreInfo);"));
	}
}
