using System.IO;
using NUnit.Framework;

/// <summary>
/// Camera nav must not NRE when MainViewport_UI.instance is missing (boot / unload).
/// </summary>
public sealed class CameraNavViewportNullGuardContractTests {

	[Test]
	public void CameraNav_Sources_UseNullConditionalHover() {
		string[] rel = {
			Path.Combine("Camera", "Navigation", "CameraMove.cs"),
			Path.Combine("Camera", "Navigation", "CameraOrbit.cs"),
			Path.Combine("Camera", "Navigation", "CameraPanning.cs"),
			Path.Combine("Camera", "Navigation", "CameraDolly.cs"),
			Path.Combine("Camera", "Navigation", "CameraFocus.cs"),
			Path.Combine("Camera", "Navigation", "Camera_UV_NavigateHelper.cs"),
		};
		foreach (string r in rel) {
			string path = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "_gm", "Features", r);
			Assert.That(File.Exists(path), Is.True, path);
			string src = File.ReadAllText(path);
			Assert.That(src, Does.Contain("MainViewport_UI.instance?.isCursorHoveringMe()"), path);
			Assert.That(src, Does.Not.Contain("MainViewport_UI.instance.isCursorHoveringMe()"),
				"unguarded hover in " + r);
		}
	}

	[Test]
	public void CameraMove_ClearsStickyLockOnFocusLossInEditor() {
		string path = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "_gm", "Features",
			"Camera", "Navigation", "CameraMove.cs");
		string src = File.ReadAllText(path);
		int i = src.IndexOf("void OnApplicationFocus", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThan(0));
		string body = src.Substring(i, System.Math.Min(700, src.Length - i));
		Assert.That(body, Does.Not.Contain("UNITY_EDITOR"),
			"Skipping focus-loss in the Editor left RMB fly + nav lock stuck after a file dialog — same class of bug as CameraOrbit.");
		Assert.That(body, Does.Contain("if (!focus)"));
		Assert.That(body, Does.Contain("StopMoveRotate"));
	}

	[Test]
	public void DollyAndUvZoom_DoNotReadMouseScrollWithoutANullGuard() {
		string[] rel = {
			Path.Combine("Camera", "Navigation", "CameraDolly.cs"),
			Path.Combine("Camera", "Navigation", "Camera_UV_NavigateHelper.cs"),
		};
		foreach (string r in rel) {
			string path = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "_gm", "Features", r);
			string src = File.ReadAllText(path);
			Assert.That(src, Does.Not.Contain("Mouse.current.scroll"),
				"Unguarded Mouse.current.scroll NREs on pen-only / pre-device frames and aborts the shared navigation multicast (gizmo fly + orbit). " + r);
			Assert.That(src, Does.Contain("KeyMousePenInput.mouseScrollY()"), path);
		}
		string input = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "_gm", "_Core", "IO",
			"Keyboard Mouse Input", "KeyMousePenInput.cs");
		string inputSrc = File.ReadAllText(input);
		Assert.That(inputSrc, Does.Contain("Mouse.current == null"));
		Assert.That(inputSrc, Does.Contain("mouseScrollY()"));
	}

	[Test]
	public void CameraNav_OnUpdate_NoopsWhenTheViewCameraIsDisabled() {
		string[] rel = {
			Path.Combine("Camera", "Navigation", "CameraMove.cs"),
			Path.Combine("Camera", "Navigation", "CameraOrbit.cs"),
			Path.Combine("Camera", "Navigation", "CameraPanning.cs"),
			Path.Combine("Camera", "Navigation", "CameraDolly.cs"),
			Path.Combine("Camera", "Navigation", "CameraFocus.cs"),
		};
		foreach (string r in rel) {
			string path = Path.Combine(Directory.GetCurrentDirectory(), "Assets", "_gm", "Features", r);
			string src = File.ReadAllText(path);
			int i = src.IndexOf("void OnUpdate()", System.StringComparison.Ordinal);
			Assert.That(i, Is.GreaterThan(0), r);
			string body = src.Substring(i, System.Math.Min(400, src.Length - i));
			Assert.That(body, Does.Contain("isActiveAndEnabled"),
				"Navigation is a custom multicast — MultiView can disable a column while NearestToCursor still returns it as _curr. " + r);
		}
		string pan = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), "Assets", "_gm", "Features",
			"Camera", "Navigation", "CameraPanning.cs"));
		Assert.That(pan, Does.Contain("_myViewCam.contentCam.myCamera == null"),
			"Pan FOV scale NREs when the content camera is already gone and aborts the shared navigation multicast (gizmo fly + orbit).");
	}
}
