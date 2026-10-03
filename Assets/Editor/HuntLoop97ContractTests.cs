using System.IO;
using NUnit.Framework;

/// <summary>
/// Fly-camera speed divided by a zero field of view.
/// </summary>
public sealed class HuntLoop97ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CameraMove_KeepsFovAboveZero() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CameraMove.cs");
		Assert.That(src, Does.Contain("Mathf.Max(0.01f, _cam.contentCam.myCamera.fieldOfView)"));
	}
}
