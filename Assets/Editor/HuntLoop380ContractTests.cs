using System.IO;
using NUnit.Framework;

public sealed class HuntLoop380ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop380_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CameraOrbit.cs");
		Assert.That(src, Does.Contain("ModelsHandler_3D.instance?.SetManipulationFocusMesh(smHit);"));
	}
}
