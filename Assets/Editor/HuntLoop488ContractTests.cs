using System.IO;
using NUnit.Framework;

public sealed class HuntLoop488ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop488_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Settings", "Settings_MGR.cs");
		Assert.That(src, Does.Contain("GenData2D_Archive.instance?.Dispose_ALL_genData();"));
	}
}
