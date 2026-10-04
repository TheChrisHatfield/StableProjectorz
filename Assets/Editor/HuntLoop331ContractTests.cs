using System.IO;
using NUnit.Framework;

public sealed class HuntLoop331ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop331_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_MGR.cs");
		Assert.That(src, Does.Contain("Addon_HttpServer.instance?.ShutdownForQuit();"));
	}
}
