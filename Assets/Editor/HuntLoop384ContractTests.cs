using System.IO;
using NUnit.Framework;

public sealed class HuntLoop384ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop384_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CamerasMGR_PinsZone_UI.cs");
		Assert.That(src, Does.Contain("UserCameras_MGR.instance?.Set_ProjMatrixCenter_ofCamera(cameraIndex, p01);"));
	}
}
