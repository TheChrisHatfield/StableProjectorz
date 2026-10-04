using System.IO;
using NUnit.Framework;

public sealed class HuntLoop383ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop383_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CameraPanning.cs");
		Assert.That(src, Does.Contain("UserCameras_MGR.instance?.ClearNavigationCameraLock(this);"));
	}
}
