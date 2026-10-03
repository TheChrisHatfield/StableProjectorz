using System.IO;
using NUnit.Framework;

public sealed class HuntLoop188ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void HttpMeshImport_WaitsUpTo1200Seconds() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_HttpServer.cs");
		Assert.That(src, Does.Contain("mh._isImportingModel && elapsed < 1200f"));
	}
}
