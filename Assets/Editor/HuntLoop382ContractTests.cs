using System.IO;
using NUnit.Framework;

public sealed class HuntLoop382ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop382_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CameraPanning.cs");
		Assert.That(src, Does.Contain("UserCameras_MGR.instance?.LockNavigationCamera(UserCameras_MGR.instance.ix_specificViewCam(_myViewCam), this);"));
	}
}
