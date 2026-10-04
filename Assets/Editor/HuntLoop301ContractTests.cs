using System.IO;
using NUnit.Framework;

public sealed class HuntLoop301ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop301_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_CatalogueRow_UI.cs");
		Assert.That(src, Does.Contain("Download_MGR.instance?.CancelDownload(url);"));
	}
}
