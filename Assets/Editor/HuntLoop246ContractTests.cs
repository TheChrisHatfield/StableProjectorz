using System.IO;
using NUnit.Framework;

public sealed class HuntLoop246ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt246_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "Save_MGR.cs");
		Assert.That(src, Does.Contain(@"				    Viewport_StatusText.instance?.ShowStatusText( ""Export: mesh file not written."", false, 5f, false );"));
	}
}
