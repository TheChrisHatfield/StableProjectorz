using System.IO;
using NUnit.Framework;

public sealed class HuntLoop346ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop346_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		Assert.That(src, Does.Contain("MultiView_Ribbon_UI.instance?.ExitOrbitToSingleStation();"));
	}
}
