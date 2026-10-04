using System.IO;
using NUnit.Framework;

public sealed class HuntLoop373ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop373_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Multi-View", "MultiView_Ribbon_UI.cs");
		Assert.That(src, Does.Contain("UserCameras_MGR.instance?.ClearOrbitPresetHold();"));
	}
}
