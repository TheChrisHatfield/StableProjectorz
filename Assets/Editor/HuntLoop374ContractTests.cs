using System.IO;
using NUnit.Framework;

public sealed class HuntLoop374ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop374_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Multi-View", "MultiView_Ribbon_UI.cs");
		Assert.That(src, Does.Contain("UserCameras_MGR.instance?.SyncOrbitCaptureCameraEnabled();"));
	}
}
