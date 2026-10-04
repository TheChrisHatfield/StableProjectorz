using System.IO;
using NUnit.Framework;

public sealed class HuntLoop406ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop406_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI_ClickAndHover.cs");
		Assert.That(src, Does.Contain("UserCameras_MGR.instance?.Restore_CamerasPlacements(genData);"));
	}
}
