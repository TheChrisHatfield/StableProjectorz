using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>View-camera POV snapshot / isolate / restore / per-slot apply RPCs (core FastPath).</summary>
public sealed class FastPathViewCameraPovsContractTests {

	[Test]
	public void FastPath_ExposesMultiviewPovSnapshotAndRestore() {
		string path = Path.GetFullPath(Path.Combine(
			Application.dataPath,
			"_gm/Features/AddonSystem/FastPath_API.cs"));
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("public JObject GetViewCameraPovsJson()"));
		Assert.That(src, Does.Contain("public bool RestoreViewCameraPovsFromJson(JArray povsArray)"));
		Assert.That(src, Does.Contain("public bool IsolateViewCameraRpc(int index)"));
		Assert.That(src, Does.Contain("public bool ApplyViewCameraSlotPovRpc(int index, JObject pov)"));
		Assert.That(src, Does.Contain("mgr.Restore_CamerasPlacements(dummy)"));
		Assert.That(src, Does.Contain("[\"index\"]"));
		Assert.That(src, Does.Contain("anyParsed"));
		Assert.That(src, Does.Contain("RepositionPinUIFromPovData"));
	}

	[Test]
	public void UserCamerasMgr_ExposesTryIsolateViewCamera() {
		string path = Path.GetFullPath(Path.Combine(
			Application.dataPath,
			"_gm/Features/Camera/UserCameras_MGR.cs"));
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("public bool TryIsolateViewCamera(int index)"));
	}

	[Test]
	public void SocketServer_WiresMultiviewPovRpcs() {
		string path = Path.GetFullPath(Path.Combine(
			Application.dataPath,
			"_gm/Features/AddonSystem/Addon_SocketServer.cs"));
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("spz.cmd.get_view_camera_povs"));
		Assert.That(src, Does.Contain("spz.cmd.isolate_view_camera"));
		Assert.That(src, Does.Contain("spz.cmd.restore_view_camera_povs"));
		Assert.That(src, Does.Contain("spz.cmd.apply_view_camera_slot_pov"));
	}
}
