using System.IO;
using NUnit.Framework;

public sealed class HuntLoop375ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop375_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CameraFocus.cs");
		Assert.That(src, Does.Contain("Coroutines_MGR.instance?.StopCoroutine(_lerpFlyCamera_crtn);"));
	}
}
