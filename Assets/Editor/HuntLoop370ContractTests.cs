using System.IO;
using NUnit.Framework;

public sealed class HuntLoop370ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop370_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Cryptomatte", "CryptomatteCapture.cs");
		Assert.That(src, Does.Contain("UserCameras_MGR.instance?.EndCryptomatteViewCapture(_viewCaptureRestore);"));
	}
}
