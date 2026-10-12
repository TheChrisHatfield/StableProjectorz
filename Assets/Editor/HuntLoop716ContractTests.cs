using System.IO;
using NUnit.Framework;

/// <summary>Skip a missing download button so the rest of setup still runs.</summary>
public sealed class HuntLoop716ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt716_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_CatalogueRow_UI.cs");
		Assert.That(src, Does.Contain(@"if (_download_button != null)"));
		Assert.That(src, Does.Contain(@"_download_button.onClick.AddListener(OnButton_Download);"));
	}
}
