using System.IO;
using NUnit.Framework;

/// <summary>RMB fly look-around evaluated a missing FOV curve.</summary>
public sealed class HuntLoop548ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void FlyLook_UsesUnitScaleWithoutCurve() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CameraMove.cs");
		Assert.That(src, Does.Contain("_rotationSpeed_byFov != null ? _rotationSpeed_byFov.Evaluate(fov) : 1f"));
	}
}
