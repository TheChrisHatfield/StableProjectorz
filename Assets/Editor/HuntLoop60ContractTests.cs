using System.IO;
using NUnit.Framework;

/// <summary>
/// A missing pin or POV list used to throw during middle-mouse and camera restore.
/// </summary>
public sealed class HuntLoop60ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PinsAndCameraRestore_SkipMissingPinsAndPovs() {
		string pins = Read("Assets", "_gm", "Features", "Camera", "Navigation", "CamerasMGR_PinsZone_UI.cs");
		Assert.That(pins, Does.Contain("if (_cameraPins == null) return 0"));
		Assert.That(pins, Does.Contain("if (p != null && p.activeInHierarchy)"));
		Assert.That(pins, Does.Contain("if (_cameraPins == null) return -1"));
		Assert.That(pins, Does.Contain("pinGO == null || pinGO.activeInHierarchy==false"));
		Assert.That(pins, Does.Contain("genData.povInfos.povs == null) return"));
		Assert.That(pins, Does.Not.Contain("_cameraPins.ForEach"));

		string cams = Read("Assets", "_gm", "Features", "Camera", "UserCameras_MGR.cs");
		int restore = cams.IndexOf("void Restore_CamerasPlacements");
		Assert.That(restore, Is.GreaterThan(0));
		string body = cams.Substring(restore, 280);
		Assert.That(body, Does.Contain("genData.povInfos.povs == null) return"));
		Assert.That(cams, Does.Contain("if (inf == null) continue"));

		string fov = Read("Assets", "_gm", "Features", "Camera", "Multi-View", "MultiView_CamerasFOV.cs");
		Assert.That(fov, Does.Contain("get_Nth_active_pov(0)"));
		Assert.That(fov, Does.Contain("if (active == null) return"));
		Assert.That(fov, Does.Not.Contain("get_Nth_active_pov(0).camera_fov"));
	}
}
