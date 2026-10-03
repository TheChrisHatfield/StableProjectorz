using System.IO;
using NUnit.Framework;

/// <summary>
/// Entering Blend Cams focused the current view camera and reparented the others with no null check.
/// </summary>
public sealed class HuntLoop130ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void StartEditMode_SkipsMissingCameraAndParkParent() {
		string src = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs");
		Assert.That(src, Does.Contain("if (_editMode_disabledGO != null)"));
		Assert.That(src, Does.Contain("canFocus && _curr_viewCamera != null && _curr_viewCamera.cameraFocus != null"));
	}
}
