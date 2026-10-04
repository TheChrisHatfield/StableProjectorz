using System.IO;
using NUnit.Framework;

public sealed class HuntLoop378ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop378_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CameraMove.cs");
		Assert.That(src, Does.Contain("CameraOrbit_ClickPivot.instance?.ForceInFrontOfCamera(_cam);"));
	}
}
