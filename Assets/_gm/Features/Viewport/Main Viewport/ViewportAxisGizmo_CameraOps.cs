using UnityEngine;

namespace spz {

	/// <summary>
	/// Camera side of the viewport orientation gizmo: read the current view rotation for the axis discs,
	/// and fly the resolved <see cref="View_UserCamera"/> (nav-lock → current → first active) to a world axis
	/// (front / back / left / right / top / bottom) or back to an overview of the whole scene.
	/// Snapping reuses <see cref="CameraFocus.Restore_CameraPlacement"/> so the move is the same animated
	/// "selfie stick" lerp as camera-icon restore, instead of teleporting the transform.
	/// </summary>
	public static class ViewportAxisGizmo_CameraOps {

		/// <summary>
		/// Camera the gizmo reflects and drives.
		/// A corner-docked chrome control must NOT use <see cref="UserCameras_MGR.NearestToCursor"/>: the cursor is
		/// over the top-right of the composite when the user clicks the gizmo, so Voronoi / pin distance always
		/// resolves to the rightmost multiview column. Prefer the sticky nav lock (mid-orbit/pan), then the
		/// marked-current camera, then the first active view.
		/// </summary>
		public static View_UserCamera ResolveGizmoCamera() {
			var mgr = UserCameras_MGR.instance;
			if (mgr == null) {
				return null;
			}
			// Mid-gesture: orbit/pan/move lock owns the column even if _curr has not caught up yet.
			var locked = mgr.TryGetNavigationLockedCamera();
			if (locked != null) {
				return locked;
			}
			var cam = mgr._curr_viewCamera;
			if (cam != null && cam.gameObject.activeInHierarchy) {
				return cam;
			}
			for (int i = 0; i < mgr.GetViewCameraCount(); i++) {
				var c = mgr.GetViewCamera(i);
				if (c != null && c.gameObject.activeInHierarchy) {
					return c;
				}
			}
			return cam;
		}

		/// <summary>World rotation of the camera the balls orbit around; identity when no camera rig is loaded yet.</summary>
		public static Quaternion CurrentViewRotation() {
			var cam = ResolveGizmoCamera();
			return cam != null ? cam.transform.rotation : Quaternion.identity;
		}

		/// <summary>
		/// Orbit target for axis snaps. Prefer the current selection (same pivot orbit / F use); when nothing is
		/// selected, fall back to every loaded mesh so a deselect does not silently snap around world origin.
		/// </summary>
		public static Vector3 ResolvePivot() {
			var models = ModelsHandler_3D.instance;
			if (models == null) {
				return Vector3.zero;
			}
			var selected = models.selectedMeshes;
			if (selected != null && selected.Count > 0) {
				return models.GetTotalBounds_ofSelectedMeshes().center;
			}
			var all = models.meshes;
			if (all != null && all.Count > 0) {
				return models.GetTotalBounds_ofAllMeshes().center;
			}
			return Vector3.zero;
		}

		public static bool IsGizmoUsable() {
			if (ResolveGizmoCamera() == null) {
				return false;
			}
			var dim = DimensionMode_MGR.instance;
			return dim == null || dim.is_3d_navigation_allowed;
		}

		/// <summary>
		/// Fly the current view camera onto <paramref name="worldAxis"/> (direction from the framed point
		/// towards the camera), keeping the current zoom (depth along the view) and FOV. Does not recenter
		/// onto the mesh bounds or the startup camera pose. Clicking the axis the view is already aligned to
		/// flips to the opposite side (Blender navigation gizmo). False when no camera / 3D navigation is off.
		/// </summary>
		public static bool TrySnapToAxis(Vector3 worldAxis) {
			if (worldAxis.sqrMagnitude < 1e-6f) {
				return false;
			}
			if (!IsGizmoUsable()) {
				return false;
			}
			var cam = ResolveGizmoCamera();
			var focus = cam != null ? cam.cameraFocus : null;
			if (focus == null || Coroutines_MGR.instance == null) {
				return false;
			}
			AbortConflictingNavGestures();
			Vector3 snapAxis = ViewportAxisGizmo_Math.ResolveClickedSnapAxis(cam.transform.rotation, worldAxis);
			ViewportAxisGizmo_Math.ResolveSnapFraming(
				cam.transform.position, cam.transform.forward, ResolvePivot(),
				out Vector3 framed, out float distance);
			Vector3 destPos = ViewportAxisGizmo_Math.CameraPositionForAxis(framed, snapAxis, distance);
			Quaternion destRot = ViewportAxisGizmo_Math.CameraRotationForAxis(snapAxis);
			var pov = new CameraPovInfo(true, destPos, destRot, ResolveFov(cam), cam._projectionMat_center);
			// Clicking a second axis mid-flight must retarget, not be dropped on the floor.
			return focus.Restore_CameraPlacement(pov, framed, interruptCurrentFly: true);
		}

		static Vector3 _lockedGizmoPivot;
		static bool _hasLockedGizmoPivot;

		/// <summary>
		/// Start a Blender-style LMB drag-orbit on the gizmo sphere. Locks the resolved view camera so
		/// multiview cannot jump columns mid-drag, and aborts an in-flight snap/overview lerp.
		/// The orbit pivot is the current view framing (same point an axis click keeps), captured once
		/// so a drag cannot recenter onto the bounds center.
		/// </summary>
		public static bool BeginGizmoOrbit(object lockOwner) {
			if (lockOwner == null || !IsGizmoUsable()) {
				return false;
			}
			var cam = ResolveGizmoCamera();
			if (cam == null) {
				return false;
			}
			cam.cameraFocus?.InterruptCurrentFly();
			AbortConflictingNavGestures();
			ViewportAxisGizmo_Math.ResolveSnapFraming(
				cam.transform.position, cam.transform.forward, ResolvePivot(),
				out _lockedGizmoPivot, out _);
			_hasLockedGizmoPivot = true;
			var mgr = UserCameras_MGR.instance;
			if (mgr != null) {
				int ix = mgr.ix_specificViewCam(cam);
				mgr.LockNavigationCamera(ix, lockOwner, stealIfHeldByOther: true);
			}
			return true;
		}

		/// <summary>Apply one EventSystem drag delta as a turntable orbit around the gizmo pivot (same math as Alt+LMB).</summary>
		public static bool TryOrbitByScreenDelta(Vector2 pixelDelta) {
			if (pixelDelta.sqrMagnitude < 1e-8f) {
				return false;
			}
			if (!IsGizmoUsable()) {
				return false;
			}
			var cam = ResolveGizmoCamera();
			if (cam == null) {
				return false;
			}
			Vector3 pivot = _hasLockedGizmoPivot
				? _lockedGizmoPivot
				: FramedPivot(cam);
			CameraOrbit.ApplyTurntableDeltaPixels(cam.transform, pivot, pixelDelta);
			return true;
		}

		public static void EndGizmoOrbit(object lockOwner) {
			_hasLockedGizmoPivot = false;
			UserCameras_MGR.instance?.ClearNavigationCameraLock(lockOwner);
		}

		static void AbortConflictingNavGestures() {
			CameraOrbit.StopCurrentOrbitIfAny();
			CameraPanning.StopCurrentPanIfAny();
			CameraMove.StopCurrentMoveIfAny();
		}

		static Vector3 FramedPivot(View_UserCamera cam) {
			ViewportAxisGizmo_Math.ResolveSnapFraming(
				cam.transform.position, cam.transform.forward, ResolvePivot(),
				out Vector3 framed, out _);
			return framed;
		}

		/// <summary>
		/// FOV to record in the snap POV. <see cref="ViewCamera_FOV._trueCameraFov"/> stays -1 until something sets
		/// it, so fall back to the live camera instead of writing a nonsense FOV into the POV info.
		/// </summary>
		public static float ResolveFov(View_UserCamera cam) {
			if (cam == null) {
				return 60f;
			}
			float tracked = cam.fovMgr != null ? cam.fovMgr._trueCameraFov : -1f;
			if (tracked >= 1f && tracked <= 179f) {
				return tracked;
			}
			return cam.myCamera != null ? cam.myCamera.fieldOfView : 60f;
		}

		/// <summary>
		/// Lantern center button: frame the whole scene (every loaded mesh), not just the current selection — the
		/// gizmo lantern is an "overview / frame all" control. Flies the current camera the same animated way as F.
		/// </summary>
		public static bool TryOverview() {
			if (!IsGizmoUsable()) {
				return false;
			}
			var cam = ResolveGizmoCamera();
			var focus = cam != null ? cam.cameraFocus : null;
			if (focus == null) {
				return false;
			}
			AbortConflictingNavGestures();
			// Frame_Bounds_maybe returns false when the fly cannot start (missing camera / coroutine host).
			if (!HasSomethingToFrame()) {
				Viewport_StatusText.instance?.ShowStatusText(
					"Nothing loaded to frame — import a mesh first.", false, 2f, false);
				return false;
			}
			return focus.Frame_Bounds_maybe(ResolveSceneBounds(), forceTheFocus: true);
		}

		/// <summary>World-space bounds of the whole scene (all meshes) the lantern frames.</summary>
		public static Bounds ResolveSceneBounds() {
			var models = ModelsHandler_3D.instance;
			return models != null ? models.GetTotalBounds_ofAllMeshes() : new Bounds();
		}

		/// <summary>Overview needs at least one loaded mesh — the lantern frames the entire scene, selected or not.</summary>
		public static bool HasSomethingToFrame() {
			var models = ModelsHandler_3D.instance;
			if (models == null) {
				return false;
			}
			var all = models.meshes;
			return all != null && all.Count > 0;
		}
	}
}
