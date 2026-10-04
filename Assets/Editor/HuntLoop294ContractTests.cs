using System.IO;
using NUnit.Framework;

public sealed class HuntLoop294ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop294_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_MGR.cs");
		Assert.That(src, Does.Contain("Gen3D_Catalogue_UI.instance?.Show();"));
	}
}
