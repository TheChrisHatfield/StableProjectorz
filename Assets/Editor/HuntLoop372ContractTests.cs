using System.IO;
using NUnit.Framework;

public sealed class HuntLoop372ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop372_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Multi-View", "MultiView_CamerasFOV.cs");
		Assert.That(src, Does.Contain("UserCameras_MGR.instance?.SetFieldOfView_allCameras(value);"));
	}
}
