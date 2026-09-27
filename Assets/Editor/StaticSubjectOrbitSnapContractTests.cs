using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>Orbit snap writes cameras without the animated restore or the pin lerp.</summary>
public sealed class StaticSubjectOrbitSnapContractTests {

	[Test]
	public void FastPath_SnapDoesNotUseAnimatedOrCompensatedWrites() {
		string path = Path.GetFullPath(Path.Combine(
			Application.dataPath, "_gm/Features/AddonSystem/FastPath_API.cs"));
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("public bool SnapViewCameraPovsFromJson(JArray povsArray)"));
		Assert.That(src, Does.Contain("public bool RestoreViewCameraPovsFromJson(JArray povsArray)"));
		Assert.That(src, Does.Contain("compensateByDistanceOffset: true"));
		string body = MethodBody(src, "public bool SnapViewCameraPovsFromJson");
		Assert.That(body, Does.Contain("InterruptCurrentFly"));
		Assert.That(body, Does.Contain("CancelRestoreFieldOfView"));
		Assert.That(body, Does.Contain("compensateByDistanceOffset: false"));
		Assert.That(body, Does.Contain("ix >= slotCount || seen[ix]) return false"));
		Assert.That(body, Does.Contain("GetViewCamera(i) == null) return false"));
		int enableAt = body.IndexOf("TryEnableExactlyActiveViewCameras");
		int centerAt = body.IndexOf("Set_ProjMat_center");
		Assert.That(enableAt, Is.GreaterThanOrEqualTo(0));
		Assert.That(centerAt, Is.GreaterThan(enableAt));
		Assert.That(body, Does.Contain("TryEnableExactlyActiveViewCameras"));
		Assert.That(body, Does.Contain("LeaveEditModeForOrbitSnap"));
		Assert.That(body, Does.Contain("_Act_OnFovChanged"));
		Assert.That(body, Does.Contain("contentCam.OnUpdateParams()"));
		Assert.That(body, Does.Contain("depthCam.OnUpdateParams()"));
		Assert.That(body, Does.Not.Contain("SetFieldOfView_allCameras"));
		Assert.That(body, Does.Not.Contain("StartFOV_compensatedAdjustment"));
		Assert.That(body, Does.Contain("EnsureEnabledViewCamerasInLiveHierarchy"));
		Assert.That(body, Does.Contain("StopPinLayoutLerp"));
		Assert.That(body, Does.Contain("ReleasePinMeshLocks"));
		Assert.That(body, Does.Contain("OrbitPresetArmed = true"));
		Assert.That(body, Does.Contain("OrbitCaptureHidesExtraViews = false"));
		Assert.That(body, Does.Contain("SyncOrbitCaptureCameraEnabled"));
		Assert.That(body, Does.Contain("SetOrbitPinsHidden(false)"));
		Assert.That(body, Does.Not.Contain("ApplyCurrentDefaultPinLayout"));
		Assert.That(body, Does.Not.Contain("Restore_CamerasPlacements"));
		Assert.That(body, Does.Not.Contain("_Act_OnRestoreCameraPlacements"));
		Assert.That(body, Does.Not.Contain(".aspect"));
	}

	[Test]
	public void Ribbon_LeaveEditIsPublicAndPinTogglesDoNotGainIt() {
		string path = Path.GetFullPath(Path.Combine(
			Application.dataPath, "_gm/Features/Camera/Multi-View/MultiView_Ribbon_UI.cs"));
		string src = File.ReadAllText(path);
		string leave = MethodBody(src, "public void LeaveEditModeForOrbitSnap");
		Assert.That(leave, Does.Contain("_wantedNumCams = enabledCount"));
		Assert.That(leave, Does.Contain("_prevSliderValue = enabledCount"));
		Assert.That(leave, Does.Contain("keepEdit_if_currIcon_has_1_POV: false"));
		Assert.That(leave, Does.Not.Contain("ApplyCurrentDefaultPinLayout"));
		string toggled = MethodBody(src, "void OnViewCamera_Toggled");
		Assert.That(toggled, Does.Not.Contain("StopEditMode"));
		string hints = MethodBody(src, "void LateUpdate_PrntHints_maybe");
		Assert.That(hints, Does.Contain("if (_prevSliderValue == _wantedNumCams) { return; }"));
		string blend = MethodBody(src, "public void EnterBlendModeAfterOrbitGeneration");
		Assert.That(blend, Does.Contain("OrbitAutoBlendAfterGenerate"));
		Assert.That(blend, Does.Contain("OrbitCaptureHidesExtraViews"));
		Assert.That(blend, Does.Contain("_wantedNumCams = 1"));
		string helper = File.ReadAllText(Path.GetFullPath(Path.Combine(
			Application.dataPath, "_gm/Features/StableDiffusion/Input Panel/SD_GenRequests_Helper.cs")));
		Assert.That(helper, Does.Contain("EnterBlendModeAfterOrbitGeneration(finishedGen)"));
	}

	[Test]
	public void Socket_WiresSnapCommand() {
		string path = Path.GetFullPath(Path.Combine(
			Application.dataPath, "_gm/Features/AddonSystem/Addon_SocketServer.cs"));
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("spz.cmd.snap_view_camera_povs"));
		Assert.That(src, Does.Contain("spz.cmd.set_orbit_auto_blend"));
		Assert.That(src, Does.Contain("SnapViewCameraPovsFromJson"));
	}

	static string MethodBody(string src, string signature) {
		int start = src.IndexOf(signature);
		Assert.That(start, Is.GreaterThanOrEqualTo(0), signature);
		int brace = src.IndexOf('{', start);
		int depth = 0;
		for (int i = brace; i < src.Length; i++) {
			if (src[i] == '{') depth++;
			else if (src[i] == '}') {
				depth--;
				if (depth == 0)
					return src.Substring(brace, i - brace + 1);
			}
		}
		Assert.Fail("Unclosed method " + signature);
		return "";
	}
}
