using System.IO;
using NUnit.Framework;

public sealed class HuntLoop482ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop482_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "Save_MGR.cs");
		Assert.That(src, Does.Contain("ModelsHandler_3D.instance?.ClearRecentlyExportedPath();"));
	}
}
