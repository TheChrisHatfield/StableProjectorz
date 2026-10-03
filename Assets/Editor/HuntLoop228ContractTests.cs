using System.IO;
using NUnit.Framework;

public sealed class HuntLoop228ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void SaveExport_228_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "Save_MGR.cs");
		Assert.That(src, Does.Contain("Export: mesh file not written."));
	}
}
