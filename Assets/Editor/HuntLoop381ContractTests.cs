using System.IO;
using NUnit.Framework;

public sealed class HuntLoop381ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop381_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CameraOrbit.cs");
		Assert.That(src, Does.Contain("UserCameras_MGR.instance?.ClearNavigationCameraLock(this);"));
	}
}
