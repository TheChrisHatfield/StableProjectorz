using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace spz {

	/// <summary>
	/// Fast-path API for real-time operations that bypass IPC.
	/// Provides safe, validated access to Unity singletons with rate limiting.
	/// </summary>
	public class FastPath_API : MonoBehaviour {
		public static FastPath_API instance { get; private set; }
		
		// Rate limiting to prevent spam (separate clocks so set_pos + set_rot in one frame both apply)
		private float _lastCameraPosUpdate = 0f;
		private float _lastCameraRotUpdate = 0f;
		private const float MIN_CAMERA_UPDATE_INTERVAL = 0.016f; // ~60fps max
		
		// Validation flags
		private bool _isInitialized = false;
		
		void Awake() {
			if (instance != null) { DestroyImmediate(this); return; }
			instance = this;
		}
		
		void Start() {
			// Wait for all managers to be ready
			StartCoroutine(WaitForInitialization());
		}
		
		IEnumerator WaitForInitialization() {
			while (ModelsHandler_3D.instance == null || 
			       UserCameras_MGR.instance == null) {
				yield return null;
			}
			_isInitialized = true;
		}
		
		// ============================================
		// CAMERA OPERATIONS (Real-time)
		// ============================================
		
		/// <summary>
		/// Fast camera position update (validated, rate-limited)
		/// </summary>
		public bool SetCameraPosition(int cameraIndex, float x, float y, float z) {
			if (!_isInitialized) return false;
			if (Time.time - _lastCameraPosUpdate < MIN_CAMERA_UPDATE_INTERVAL) return false;
			
			var cameras = UserCameras_MGR.instance;
			if (cameras == null) return false;
			
			var camera = cameras.GetViewCamera(cameraIndex);
			if (camera == null || !camera.gameObject.activeInHierarchy) return false;
			
			// Validate position (prevent NaN, infinity, extreme values)
			if (!IsValidFloat(x) || !IsValidFloat(y) || !IsValidFloat(z)) {
				return false;
			}
			
			// Clamp to reasonable bounds (adjust as needed)
			x = Mathf.Clamp(x, -1000f, 1000f);
			y = Mathf.Clamp(y, -1000f, 1000f);
			z = Mathf.Clamp(z, -1000f, 1000f);
			
			camera.transform.position = new Vector3(x, y, z);
			_lastCameraPosUpdate = Time.time;
			return true;
		}
		
		/// <summary>
		/// Fast camera rotation update
		/// </summary>
		public bool SetCameraRotation(int cameraIndex, float x, float y, float z, float w) {
			if (!_isInitialized) return false;
			if (Time.time - _lastCameraRotUpdate < MIN_CAMERA_UPDATE_INTERVAL) return false;
			
			var cameras = UserCameras_MGR.instance;
			if (cameras == null) return false;
			
			var camera = cameras.GetViewCamera(cameraIndex);
			if (camera == null || !camera.gameObject.activeInHierarchy) return false;
			
			if (!IsValidFloat(x) || !IsValidFloat(y) || !IsValidFloat(z) || !IsValidFloat(w)) {
				return false;
			}
			
			// Normalize quaternion
			var quat = new Quaternion(x, y, z, w);
			// Check if quaternion is approximately zero (Quaternion doesn't have .magnitude)
			if (Mathf.Abs(quat.x) < 0.01f && Mathf.Abs(quat.y) < 0.01f && Mathf.Abs(quat.z) < 0.01f && Mathf.Abs(quat.w) < 0.01f) {
				return false; // Invalid quaternion
			}
			quat.Normalize();
			
			camera.transform.rotation = quat;
			_lastCameraRotUpdate = Time.time;
			return true;
		}
		
		/// <summary>
		/// Fast camera FOV update
		/// </summary>
		public bool SetCameraFOV(int cameraIndex, float fov) {
			if (!_isInitialized) return false;
			
			var cameras = UserCameras_MGR.instance;
			if (cameras == null) return false;
			
			var camera = cameras.GetViewCamera(cameraIndex);
			if (camera == null || !camera.gameObject.activeInHierarchy) return false;
			
			if (!IsValidFloat(fov) || fov < 1f || fov > 179f) {
				return false;
			}

			float clamped = Mathf.Clamp(fov, 1f, 179f);
			// Must go through fovMgr — GetCameraFOV / RestoreMatrices prefer _trueCameraFov over myCamera.fieldOfView.
			if (camera.fovMgr != null) {
				camera.fovMgr.SetFieldOfView(clamped);
				return true;
			}
			if (camera.myCamera != null) {
				camera.myCamera.fieldOfView = clamped;
				return true;
			}
			
			return false;
		}

		/// <summary>
		/// Snapshot of view cameras (the 3D viewports that render into the main viewport RT). Not projection / SD cams.
		/// </summary>
		public JObject GetViewCamerasStateJson() {
			if (!_isInitialized) return null;
			var mgr = UserCameras_MGR.instance;
			if (mgr == null) return null;
			int n = mgr.GetViewCameraCount();
			var arr = new JArray();
			for (int i = 0; i < n; i++) {
				var vc = mgr.GetViewCamera(i);
				arr.Add(vc != null && vc.gameObject.activeSelf);
			}
			return new JObject {
				["count"] = n,
				["max_count"] = UserCameras_MGR.MAX_NUM_VIEW_CAMERAS,
				["current_index"] = mgr.CurrentViewCameraIndex,
				["num_active"] = mgr.numActiveViewCameras(),
				["active"] = arr,
				["note"] = "Active cameras composite into one full-viewport RT.",
			};
		}

		public JObject GetViewCameraProjectionJson(int cameraIndex) {
			if (!_isInitialized) return null;
			var mgr = UserCameras_MGR.instance;
			var vc = mgr?.GetViewCamera(cameraIndex);
			if (vc == null || vc.myCamera == null) return null;
			var cam = vc.myCamera;
			float fovReport = cam.fieldOfView;
			if (vc.fovMgr != null && vc.fovMgr._trueCameraFov >= 1f && vc.fovMgr._trueCameraFov <= 179f)
				fovReport = vc.fovMgr._trueCameraFov;
			return new JObject {
				["orthographic"] = cam.orthographic,
				["orthographic_size"] = cam.orthographicSize,
				["field_of_view"] = fovReport,
			};
		}

		public bool SetViewCamerasEnabledCount(int num) {
			if (!_isInitialized) return false;
			var mgr = UserCameras_MGR.instance;
			if (mgr == null) return false;
			return mgr.TryEnableExactlyActiveViewCameras(num);
		}

		public bool SetViewCameraActiveRpc(int index, bool active) {
			if (!_isInitialized) return false;
			var mgr = UserCameras_MGR.instance;
			if (mgr == null) return false;
			return mgr.TrySetViewCameraActive(index, active);
		}

		public bool SetCurrentViewCameraIndexRpc(int index) {
			if (!_isInitialized) return false;
			var mgr = UserCameras_MGR.instance;
			if (mgr == null) return false;
			if (UserCameras_MGR.OrbitPresetArmed)
				return mgr.BeginOrbitShotEdit(index);
			return mgr.TrySetCurrentViewCameraIndex(index);
		}

		/// <summary>Optional orthographic / size / FOV; at least one must apply. <paramref name="orthographicSize"/> alone enables orthographic mode.</summary>
		public bool SetViewCameraProjectionRpc(int cameraIndex, bool? orthographic, float? orthographicSize, float? fieldOfView) {
			if (!_isInitialized) return false;
			var mgr = UserCameras_MGR.instance;
			var vc = mgr?.GetViewCamera(cameraIndex);
			if (vc == null || !vc.gameObject.activeInHierarchy || vc.myCamera == null) return false;
			var cam = vc.myCamera;
			if (orthographicSize.HasValue && !IsValidFloat(orthographicSize.Value)) return false;
			if (fieldOfView.HasValue && !IsValidFloat(fieldOfView.Value)) return false;

			bool any = false;
			if (orthographic == false) {
				cam.orthographic = false;
				any = true;
			}
			else if (orthographic == true || (orthographic == null && orthographicSize.HasValue)) {
				cam.orthographic = true;
				if (orthographicSize.HasValue)
					cam.orthographicSize = Mathf.Clamp(orthographicSize.Value, 0.01f, 5000f);
				any = true;
			}
			else if (orthographicSize.HasValue && cam.orthographic) {
				cam.orthographicSize = Mathf.Clamp(orthographicSize.Value, 0.01f, 5000f);
				any = true;
			}
			if (fieldOfView.HasValue) {
				float f = Mathf.Clamp(fieldOfView.Value, 1f, 179f);
				// Do not force perspective when only FOV is sent for an ortho camera.
				if (orthographic == false || (orthographic == null && !cam.orthographic)) {
					cam.orthographic = false;
				}
				if (vc.fovMgr != null)
					vc.fovMgr.SetFieldOfView(f);
				else
					cam.fieldOfView = f;
				any = true;
			}
			return any;
		}

		static JObject Vec3Json(Vector3 v) => new JObject { ["x"] = v.x, ["y"] = v.y, ["z"] = v.z };
		static JObject QuatJson(Quaternion q) => new JObject { ["x"] = q.x, ["y"] = q.y, ["z"] = q.z, ["w"] = q.w };
		static JObject Vec2Json(Vector2 v) => new JObject { ["x"] = v.x, ["y"] = v.y };

		static bool TryParseVec3(JObject o, out Vector3 v) {
			v = default;
			if (o == null) return false;
			try {
				v = new Vector3(o["x"]?.ToObject<float>() ?? 0f, o["y"]?.ToObject<float>() ?? 0f, o["z"]?.ToObject<float>() ?? 0f);
				return IsValidFloat(v.x) && IsValidFloat(v.y) && IsValidFloat(v.z);
			} catch { return false; }
		}

		static bool TryParseQuat(JObject o, out Quaternion q) {
			q = Quaternion.identity;
			if (o == null) return false;
			try {
				q = new Quaternion(o["x"]?.ToObject<float>() ?? 0f, o["y"]?.ToObject<float>() ?? 0f,
					o["z"]?.ToObject<float>() ?? 0f, o["w"]?.ToObject<float>() ?? 1f);
				return IsValidFloat(q.x) && IsValidFloat(q.y) && IsValidFloat(q.z) && IsValidFloat(q.w);
			} catch { return false; }
		}

		static bool TryParseVec2(JObject o, out Vector2 v) {
			v = default;
			if (o == null) return false;
			try {
				v = new Vector2(o["x"]?.ToObject<float>() ?? 0.5f, o["y"]?.ToObject<float>() ?? 0.5f);
				return IsValidFloat(v.x) && IsValidFloat(v.y);
			} catch { return false; }
		}

		static JObject CameraPovInfoJson(int index, CameraPovInfo inf) => new JObject {
			["index"] = index,
			["was_enabled"] = inf.wasEnabled,
			["position"] = Vec3Json(inf.camera_pos),
			["rotation"] = QuatJson(inf.camera_rot),
			["fov"] = inf.camera_fov,
			["perspective_center"] = Vec2Json(inf.perspectiveCenter01),
		};

		/// <summary>Full multiview POV snapshot (all slots, including inactive).</summary>
		public JObject GetViewCameraPovsJson() {
			if (!_isInitialized) return null;
			var mgr = UserCameras_MGR.instance;
			if (mgr == null) return null;
			var infos = mgr.get_viewCams_PovInfos();
			var arr = new JArray();
			for (int i = 0; i < infos.Count; i++) {
				arr.Add(CameraPovInfoJson(i, infos[i]));
			}
			float contentAspect = 1f;
			var cam0 = mgr.GetViewCamera(0);
			if (cam0 != null && cam0.contentCam != null && IsValidFloat(cam0.contentCam.cameraAspect) && cam0.contentCam.cameraAspect > 1e-4f)
				contentAspect = cam0.contentCam.cameraAspect;
			// The preset hold hides the camera the user is framing. Custom view needs that live pose.
			var liveCam = mgr.GetViewCamera(mgr.CurrentViewCameraIndex);
			JObject live = null;
			if (liveCam != null) {
				float liveFov = liveCam.fovMgr != null ? liveCam.fovMgr._trueCameraFov : 60f;
				live = new JObject {
					["index"] = mgr.CurrentViewCameraIndex,
					["position"] = Vec3Json(liveCam.transform.position),
					["rotation"] = QuatJson(liveCam.transform.rotation),
					["fov"] = liveFov,
				};
			}
			return new JObject {
				["count"] = infos.Count,
				["max_count"] = UserCameras_MGR.MAX_NUM_VIEW_CAMERAS,
				["num_enabled"] = infos.Count(p => p.wasEnabled),
				["current_index"] = mgr.CurrentViewCameraIndex,
				["content_aspect"] = contentAspect,
				["live"] = live,
				["povs"] = arr,
			};
		}

		/// <summary>Restore multiview placements from addon preset JSON (same shape as get_view_camera_povs).</summary>
		public bool RestoreViewCameraPovsFromJson(JArray povsArray) {
			if (!_isInitialized || povsArray == null) return false;
			var mgr = UserCameras_MGR.instance;
			if (mgr == null) return false;
			int slotCount = mgr.GetViewCameraCount();
			if (slotCount <= 0 || povsArray.Count == 0) return false;
			var byIndex = new CameraPovInfo[slotCount];
			bool anyParsed = false;
			int seqFallback = 0;
			foreach (var tok in povsArray) {
				if (tok is not JObject item) continue;
				int ix = item["index"]?.ToObject<int>() ?? seqFallback;
				seqFallback = ix + 1;
				if (ix < 0 || ix >= slotCount) continue;
				bool wasEnabled = item["was_enabled"]?.ToObject<bool>() ?? false;
				if (!TryParseVec3(item["position"] as JObject, out Vector3 pos)) continue;
				if (!TryParseQuat(item["rotation"] as JObject, out Quaternion rot)) continue;
				float fov = item["fov"]?.ToObject<float>() ?? 60f;
				if (!IsValidFloat(fov)) fov = 60f;
				TryParseVec2(item["perspective_center"] as JObject, out Vector2 pc);
				byIndex[ix] = new CameraPovInfo(wasEnabled, pos, rot, fov, pc);
				anyParsed = true;
			}
			if (!anyParsed) return false;
			var povs = new List<CameraPovInfo>(slotCount);
			for (int i = 0; i < slotCount; i++) {
				if (byIndex[i] != null) {
					povs.Add(byIndex[i]);
				} else {
					var vc = mgr.GetViewCamera(i);
					if (vc != null) {
						povs.Add(new CameraPovInfo(false, vc.transform.position, vc.transform.rotation,
							vc.fovMgr != null ? vc.fovMgr._trueCameraFov : 60f, vc._projectionMat_center));
					} else {
						povs.Add(new CameraPovInfo(false, Vector3.zero, Quaternion.identity, 60f, new Vector2(0.5f, 0.5f)));
					}
				}
			}
			Vector3 center = ModelsHandler_3D.instance != null
				? ModelsHandler_3D.instance.GetTotalBounds_ofSelectedMeshes().center
				: Vector3.zero;
			var dummy = new GenData2D(GenerationData_Kind.TemporaryDummyNoPics, use_many_icons: true, center, povs);
			mgr.Restore_CamerasPlacements(dummy);
			// Restore_CamerasPlacements skips transform writes for disabled slots; preset recall needs them.
			for (int i = 0; i < povs.Count; i++) {
				if (povs[i].wasEnabled) continue;
				var vc = mgr.GetViewCamera(i);
				if (vc == null) continue;
				vc.transform.SetPositionAndRotation(povs[i].camera_pos, povs[i].camera_rot);
				if (vc.fovMgr != null)
					vc.fovMgr.Restore_FieldOfView(povs[i].camera_fov);
				else if (vc.myCamera != null)
					vc.myCamera.fieldOfView = povs[i].camera_fov;
				vc.Set_ProjMat_center(povs[i].perspectiveCenter01);
				CamerasMGR_PinsZone_UI.instance?.RepositionPinUIFromPovData(i);
			}
			dummy.Dispose_internal();
			return true;
		}

		/// <summary>Enable only the given view camera index.</summary>
		public bool IsolateViewCameraRpc(int index) {
			if (!_isInitialized) return false;
			var mgr = UserCameras_MGR.instance;
			if (mgr == null) return false;
			return mgr.TryIsolateViewCamera(index);
		}

		/// <summary>Apply pose/FOV/pin to one slot (works when inactive).</summary>
		public bool ApplyViewCameraSlotPovRpc(int index, JObject pov) {
			if (!_isInitialized || pov == null) return false;
			var mgr = UserCameras_MGR.instance;
			var vc = mgr?.GetViewCamera(index);
			if (vc == null) return false;
			if (!TryParseVec3(pov["position"] as JObject, out Vector3 pos)) return false;
			if (!TryParseQuat(pov["rotation"] as JObject, out Quaternion rot)) return false;
			float fov = pov["fov"]?.ToObject<float>() ?? 60f;
			if (vc.fovMgr != null && pov["fov"] == null)
				fov = vc.fovMgr._trueCameraFov;
			if (!IsValidFloat(fov) || fov < 1f || fov > 179f) return false;
			TryParseVec2(pov["perspective_center"] as JObject, out Vector2 pc);
			vc.transform.SetPositionAndRotation(pos, rot);
			if (vc.fovMgr != null)
				vc.fovMgr.SetFieldOfView(fov, compensateByDistanceOffset: true);
			else if (vc.myCamera != null)
				vc.myCamera.fieldOfView = fov;
			vc.Set_ProjMat_center(pc);
			CamerasMGR_PinsZone_UI.instance?.RepositionPinUIFromPovData(index);
			if (pov.TryGetValue("was_enabled", out JToken enTok) && enTok != null && enTok.Type != JTokenType.Null) {
				mgr.TrySetViewCameraActive(index, enTok.ToObject<bool>());
			}
			return true;
		}

		/// <summary>
		/// Synchronous orbit snap. Writes pose, clears orthographic, sets FOV without moving the camera,
		/// sets the content perspective center, enables a contiguous prefix, then leaves edit mode.
		/// Does not animate, compensate FOV, or lerp pin centers.
		/// </summary>
		public bool SnapViewCameraPovsFromJson(JArray povsArray) {
			if (!_isInitialized || povsArray == null) return false;
			var mgr = UserCameras_MGR.instance;
			if (mgr == null) return false;
			int slotCount = mgr.GetViewCameraCount();
			if (slotCount <= 0 || povsArray.Count == 0) return false;
			var byIndex = new CameraPovInfo[slotCount];
			bool[] seen = new bool[slotCount];
			foreach (var tok in povsArray) {
				if (tok is not JObject item) return false;
				int ix = item["index"]?.ToObject<int>() ?? -1;
				if (ix < 0 || ix >= slotCount || seen[ix]) return false;
				bool wasEnabled = item["was_enabled"]?.ToObject<bool>() ?? false;
				if (!TryParseVec3(item["position"] as JObject, out Vector3 pos)) return false;
				if (!TryParseQuat(item["rotation"] as JObject, out Quaternion rot)) return false;
				float fov = item["fov"]?.ToObject<float>() ?? 60f;
				if (!IsValidFloat(fov) || fov < 1f || fov > 179f) return false;
				if (!TryParseVec2(item["perspective_center"] as JObject, out Vector2 pc)) return false;
				byIndex[ix] = new CameraPovInfo(wasEnabled, pos, rot, fov, pc);
				seen[ix] = true;
			}
			for (int i = 0; i < slotCount; i++) {
				if (!seen[i] || mgr.GetViewCamera(i) == null) return false;
			}
			int numEnabled = 0;
			for (int i = 0; i < slotCount; i++) {
				if (byIndex[i].wasEnabled) numEnabled++;
			}
			if (numEnabled < 1 || numEnabled > UserCameras_MGR.MAX_NUM_VIEW_CAMERAS) return false;
			for (int i = 0; i < slotCount; i++) {
				bool expect = i < numEnabled;
				if (byIndex[i].wasEnabled != expect) return false;
			}
			if (numEnabled > 1 && MultiView_Ribbon_UI.instance == null) return false;

			float sharedFov = byIndex[0].camera_fov;
			for (int i = 0; i < slotCount; i++) {
				var vc = mgr.GetViewCamera(i);
				var inf = byIndex[i];
				if (vc.cameraFocus != null)
					vc.cameraFocus.InterruptCurrentFly();
				if (vc.fovMgr != null)
					vc.fovMgr.CancelRestoreFieldOfView();
				vc.transform.SetPositionAndRotation(inf.camera_pos, inf.camera_rot);
				if (vc.myCamera != null)
					vc.myCamera.orthographic = false;
				if (vc.fovMgr != null)
					vc.fovMgr.SetFieldOfView(inf.camera_fov, compensateByDistanceOffset: false);
				else if (vc.myCamera != null)
					vc.myCamera.fieldOfView = inf.camera_fov;
				if (inf.wasEnabled)
					sharedFov = inf.camera_fov;
			}
			if (!mgr.TryEnableExactlyActiveViewCameras(numEnabled)) return false;
			MultiView_Ribbon_UI.instance?.LeaveEditModeForOrbitSnap(numEnabled);
			mgr.EnsureEnabledViewCamerasInLiveHierarchy();
			mgr.TrySetCurrentViewCameraIndex(0);
			for (int i = 0; i < slotCount; i++) {
				mgr.GetViewCamera(i).Set_ProjMat_center(byIndex[i].perspectiveCenter01);
				CamerasMGR_PinsZone_UI.instance?.RepositionPinUIFromPovData(i);
			}
			CamerasMGR_PinsZone_UI.instance?.StopPinLayoutLerp();
			CamerasMGR_PinsZone_UI.instance?.ReleasePinMeshLocks();
			// Poses and column centers stay on the cameras for capture.
			// The viewport shows only the current camera, centered, so the user sees one figure.
			UserCameras_MGR.OrbitPresetArmed = true;
			UserCameras_MGR.OrbitCaptureHidesExtraViews = true;
			mgr.RememberOrbitPresetHold();
			mgr.SyncOrbitCaptureCameraEnabled();
			CamerasMGR_PinsZone_UI.instance?.SetOrbitPinsHidden(true);
			UserCameras_MGR._Act_OnFovChanged?.Invoke(sharedFov);
			for (int i = 0; i < slotCount; i++) {
				var vc = mgr.GetViewCamera(i);
				if (vc == null || !vc.gameObject.activeInHierarchy) continue;
				vc.OnUpdateParams();
				if (vc.contentCam != null) vc.contentCam.OnUpdateParams();
				if (vc.depthCam != null) vc.depthCam.OnUpdateParams();
			}
			return true;
		}
		
		// ============================================
		// SELECTION OPERATIONS (Real-time)
		// ============================================
		
		/// <summary>
		/// Fast mesh selection by ID
		/// </summary>
		public bool SelectMesh(ushort meshId) {
			if (!_isInitialized) return false;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return false;
			
			// Get mesh by ID through the safe API
			var mesh = modelsHandler.getMesh_byUniqueID(meshId);
			if (mesh == null) return false;
			
			// Use the existing selection mechanism
			// Check if already selected
			if (mesh._isSelected) return true;
			
			// Change selection status
			mesh.TryChange_SelectionStatus(true, out bool isSuccess, isDeselectOthers: false);
			return isSuccess;
		}
		
		/// <summary>
		/// Fast mesh deselection
		/// </summary>
		public bool DeselectMesh(ushort meshId) {
			if (!_isInitialized) return false;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return false;
			
			var mesh = modelsHandler.getMesh_byUniqueID(meshId);
			if (mesh == null) return false;
			
			// Check if already deselected
			if (!mesh._isSelected) return true;
			
			// Change selection status
			mesh.TryChange_SelectionStatus(false, out bool isSuccess, isDeselectOthers: false, preventDeselect_ifLast: false);
			return isSuccess;
		}
		
		/// <summary>
		/// Select all meshes in scene
		/// </summary>
		public bool SelectAllMeshes() {
			if (!_isInitialized) return false;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return false;
			
			SD_3D_Mesh.SelectAll();
			return true;
		}
		
		/// <summary>
		/// Deselect all meshes (keeps at least one selected)
		/// </summary>
		public bool DeselectAllMeshes() {
			if (!_isInitialized) return false;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return false;
			
			SD_3D_Mesh.DeselectAll();
			return true;
		}
		
		// ============================================
		// TRANSFORM OPERATIONS (Real-time)
		// ============================================
		
		/// <summary>
		/// Fast mesh transform update
		/// </summary>
		public bool SetMeshPosition(ushort meshId, float x, float y, float z) {
			if (!_isInitialized) return false;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return false;
			
			var mesh = modelsHandler.getMesh_byUniqueID(meshId);
			if (mesh == null) return false;
			
			if (!IsValidFloat(x) || !IsValidFloat(y) || !IsValidFloat(z)) {
				return false;
			}
			
			// Clamp to reasonable bounds
			x = Mathf.Clamp(x, -1000f, 1000f);
			y = Mathf.Clamp(y, -1000f, 1000f);
			z = Mathf.Clamp(z, -1000f, 1000f);
			
			mesh.transform.position = new Vector3(x, y, z);
			return true;
		}
		
		/// <summary>
		/// Set mesh rotation (quaternion)
		/// </summary>
		public bool SetMeshRotation(ushort meshId, float x, float y, float z, float w) {
			if (!_isInitialized) return false;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return false;
			
			var mesh = modelsHandler.getMesh_byUniqueID(meshId);
			if (mesh == null) return false;
			
			if (!IsValidFloat(x) || !IsValidFloat(y) || !IsValidFloat(z) || !IsValidFloat(w)) {
				return false;
			}
			
			var quat = new Quaternion(x, y, z, w);
			// Check if quaternion is approximately zero
			if (Mathf.Abs(quat.x) < 0.01f && Mathf.Abs(quat.y) < 0.01f && Mathf.Abs(quat.z) < 0.01f && Mathf.Abs(quat.w) < 0.01f) {
				return false;
			}
			quat.Normalize();
			
			mesh.transform.rotation = quat;
			return true;
		}
		
		/// <summary>
		/// Set mesh scale
		/// </summary>
		public bool SetMeshScale(ushort meshId, float x, float y, float z) {
			if (!_isInitialized) return false;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return false;
			
			var mesh = modelsHandler.getMesh_byUniqueID(meshId);
			if (mesh == null) return false;
			
			if (!IsValidFloat(x) || !IsValidFloat(y) || !IsValidFloat(z)) {
				return false;
			}
			
			// Clamp scale to reasonable bounds
			x = Mathf.Clamp(x, 0.001f, 100f);
			y = Mathf.Clamp(y, 0.001f, 100f);
			z = Mathf.Clamp(z, 0.001f, 100f);
			
			mesh.transform.localScale = new Vector3(x, y, z);
			return true;
		}
		
		/// <summary>
		/// Batch set mesh positions (performance optimization)
		/// </summary>
		public int SetMeshPositions(List<ushort> meshIds, List<Vector3> positions) {
			if (!_isInitialized) return 0;
			if (meshIds == null || positions == null) return 0;
			if (meshIds.Count != positions.Count) return 0;
			
			// Edge case: Empty batch
			if (meshIds.Count == 0) return 0;
			
			// Edge case: Batch size limit to prevent performance issues
			const int MAX_BATCH_SIZE = 1000;
			if (meshIds.Count > MAX_BATCH_SIZE) {
				UnityEngine.Debug.LogWarning($"[FastPath_API] Batch size {meshIds.Count} exceeds limit {MAX_BATCH_SIZE}, truncating");
				meshIds = meshIds.GetRange(0, MAX_BATCH_SIZE);
				positions = positions.GetRange(0, MAX_BATCH_SIZE);
			}
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return 0;
			
			int successCount = 0;
			for (int i = 0; i < meshIds.Count; i++) {
				var mesh = modelsHandler.getMesh_byUniqueID(meshIds[i]);
				if (mesh == null) continue;
				
				var pos = positions[i];
				if (!IsValidFloat(pos.x) || !IsValidFloat(pos.y) || !IsValidFloat(pos.z)) continue;
				
				pos.x = Mathf.Clamp(pos.x, -1000f, 1000f);
				pos.y = Mathf.Clamp(pos.y, -1000f, 1000f);
				pos.z = Mathf.Clamp(pos.z, -1000f, 1000f);
				
				mesh.transform.position = pos;
				successCount++;
			}
			
			return successCount;
		}
		
		/// <summary>
		/// Batch set mesh rotations (performance optimization)
		/// </summary>
		public int SetMeshRotations(List<ushort> meshIds, List<Quaternion> rotations) {
			if (!_isInitialized) return 0;
			if (meshIds == null || rotations == null) return 0;
			if (meshIds.Count != rotations.Count) return 0;
			
			// Edge case: Empty batch
			if (meshIds.Count == 0) return 0;
			
			// Edge case: Batch size limit
			const int MAX_BATCH_SIZE = 1000;
			if (meshIds.Count > MAX_BATCH_SIZE) {
				UnityEngine.Debug.LogWarning($"[FastPath_API] Batch size {meshIds.Count} exceeds limit {MAX_BATCH_SIZE}, truncating");
				meshIds = meshIds.GetRange(0, MAX_BATCH_SIZE);
				rotations = rotations.GetRange(0, MAX_BATCH_SIZE);
			}
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return 0;
			
			int successCount = 0;
			for (int i = 0; i < meshIds.Count; i++) {
				var mesh = modelsHandler.getMesh_byUniqueID(meshIds[i]);
				if (mesh == null) continue;
				
				var rot = rotations[i];
				if (!IsValidFloat(rot.x) || !IsValidFloat(rot.y) || !IsValidFloat(rot.z) || !IsValidFloat(rot.w)) continue;
				
				// Check if quaternion is approximately zero
				if (Mathf.Abs(rot.x) < 0.01f && Mathf.Abs(rot.y) < 0.01f && Mathf.Abs(rot.z) < 0.01f && Mathf.Abs(rot.w) < 0.01f) continue;
				rot.Normalize();
				
				mesh.transform.rotation = rot;
				successCount++;
			}
			
			return successCount;
		}
		
		/// <summary>
		/// Batch set mesh scales (performance optimization)
		/// </summary>
		public int SetMeshScales(List<ushort> meshIds, List<Vector3> scales) {
			if (!_isInitialized) return 0;
			if (meshIds == null || scales == null) return 0;
			if (meshIds.Count != scales.Count) return 0;
			
			// Edge case: Empty batch
			if (meshIds.Count == 0) return 0;
			
			// Edge case: Batch size limit
			const int MAX_BATCH_SIZE = 1000;
			if (meshIds.Count > MAX_BATCH_SIZE) {
				UnityEngine.Debug.LogWarning($"[FastPath_API] Batch size {meshIds.Count} exceeds limit {MAX_BATCH_SIZE}, truncating");
				meshIds = meshIds.GetRange(0, MAX_BATCH_SIZE);
				scales = scales.GetRange(0, MAX_BATCH_SIZE);
			}
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return 0;
			
			int successCount = 0;
			for (int i = 0; i < meshIds.Count; i++) {
				var mesh = modelsHandler.getMesh_byUniqueID(meshIds[i]);
				if (mesh == null) continue;
				
				var scale = scales[i];
				if (!IsValidFloat(scale.x) || !IsValidFloat(scale.y) || !IsValidFloat(scale.z)) continue;
				
				scale.x = Mathf.Clamp(scale.x, 0.001f, 100f);
				scale.y = Mathf.Clamp(scale.y, 0.001f, 100f);
				scale.z = Mathf.Clamp(scale.z, 0.001f, 100f);
				
				mesh.transform.localScale = scale;
				successCount++;
			}
			
			return successCount;
		}
		
		/// <summary>
		/// Set mesh visibility
		/// </summary>
		public bool SetMeshVisibility(ushort meshId, bool visible) {
			if (!_isInitialized) return false;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return false;
			
			var mesh = modelsHandler.getMesh_byUniqueID(meshId);
			if (mesh == null) return false;
			
			mesh.ToggleRender(visible);
			return true;
		}
		
		/// <summary>
		/// Get mesh position
		/// </summary>
		public Vector3? GetMeshPosition(ushort meshId) {
			if (!_isInitialized) return null;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return null;
			
			var mesh = modelsHandler.getMesh_byUniqueID(meshId);
			if (mesh == null) return null;
			
			return mesh.transform.position;
		}
		
		/// <summary>
		/// Get mesh rotation
		/// </summary>
		public Quaternion? GetMeshRotation(ushort meshId) {
			if (!_isInitialized) return null;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return null;
			
			var mesh = modelsHandler.getMesh_byUniqueID(meshId);
			if (mesh == null) return null;
			
			return mesh.transform.rotation;
		}
		
		/// <summary>
		/// Get mesh scale
		/// </summary>
		public Vector3? GetMeshScale(ushort meshId) {
			if (!_isInitialized) return null;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return null;
			
			var mesh = modelsHandler.getMesh_byUniqueID(meshId);
			if (mesh == null) return null;
			
			return mesh.transform.localScale;
		}
		
		/// <summary>
		/// Get mesh bounds
		/// </summary>
		public Bounds? GetMeshBounds(ushort meshId) {
			if (!_isInitialized) return null;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return null;
			
			var mesh = modelsHandler.getMesh_byUniqueID(meshId);
			if (mesh == null) return null;
			
			return mesh.bounds;
		}
		
		/// <summary>
		/// Get mesh visibility
		/// </summary>
		public bool? GetMeshVisibility(ushort meshId) {
			if (!_isInitialized) return null;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return null;
			
			var mesh = modelsHandler.getMesh_byUniqueID(meshId);
			if (mesh == null) return null;
			
			return mesh._isVisible;
		}
		
		/// <summary>
		/// Get mesh name
		/// </summary>
		public string GetMeshName(ushort meshId) {
			if (!_isInitialized) return null;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return null;
			
			var mesh = modelsHandler.getMesh_byUniqueID(meshId);
			if (mesh == null) return null;
			
			return mesh.gameObject.name;
		}
		
		// ============================================
		// READ OPERATIONS (Fast, but cached)
		// ============================================
		
		/// <summary>
		/// Get current camera position (cached, updates every frame)
		/// </summary>
		public Vector3? GetCameraPosition(int cameraIndex) {
			if (!_isInitialized) return null;
			
			var cameras = UserCameras_MGR.instance;
			if (cameras == null) return null;
			
			var camera = cameras.GetViewCamera(cameraIndex);
			if (camera == null || !camera.gameObject.activeInHierarchy) return null;
			
			return camera.transform.position;
		}
		
		/// <summary>
		/// Get current camera rotation
		/// </summary>
		public Quaternion? GetCameraRotation(int cameraIndex) {
			if (!_isInitialized) return null;
			
			var cameras = UserCameras_MGR.instance;
			if (cameras == null) return null;
			
			var camera = cameras.GetViewCamera(cameraIndex);
			if (camera == null || !camera.gameObject.activeInHierarchy) return null;
			
			return camera.transform.rotation;
		}
		
		/// <summary>
		/// Get current camera FOV
		/// </summary>
		public float? GetCameraFOV(int cameraIndex) {
			if (!_isInitialized) return null;
			
			var cameras = UserCameras_MGR.instance;
			if (cameras == null) return null;
			
			var camera = cameras.GetViewCamera(cameraIndex);
			if (camera == null || !camera.gameObject.activeInHierarchy) return null;
			
			if (camera.fovMgr != null && camera.fovMgr._trueCameraFov >= 1f && camera.fovMgr._trueCameraFov <= 179f)
				return camera.fovMgr._trueCameraFov;
			if (camera.myCamera != null) {
				return camera.myCamera.fieldOfView;
			}
			
			return null;
		}
		
		// ============================================
		// UTILITY FUNCTIONS
		// ============================================
		
		/// <summary>
		/// Validates a float value (NaN and Infinity check)
		/// Uses epsilon-based validation for edge cases
		/// </summary>
		private static bool IsValidFloat(float value) {
			// Check for NaN and Infinity
			if (float.IsNaN(value) || float.IsInfinity(value)) {
				return false;
			}
			
			// Additional check: Very extreme values might indicate errors
			// Using epsilon-greedy strategy: be strict about extreme values
			const float MAX_REASONABLE_VALUE = 1e6f; // 1 million
			if (Mathf.Abs(value) > MAX_REASONABLE_VALUE) {
				UnityEngine.Debug.LogWarning($"[FastPath_API] Extreme float value detected: {value}");
				return false;
			}
			
			return true;
		}
		
		/// <summary>
		/// Epsilon-based float comparison for precise operations
		/// </summary>
		private const float EPSILON = 0.0001f;
		
		private bool FloatEquals(float a, float b) {
			return Mathf.Abs(a - b) < EPSILON;
		}
		
		/// <summary>
		/// Check if fast-path is ready
		/// </summary>
		public bool IsReady() {
			return _isInitialized;
		}
		
		/// <summary>
		/// Get number of available cameras
		/// </summary>
		public int GetCameraCount() {
			if (!_isInitialized) return 0;
			var cameras = UserCameras_MGR.instance;
			if (cameras == null) return 0;
			return cameras.GetViewCameraCount();
		}
		
		/// <summary>
		/// Get all camera positions
		/// </summary>
		public List<Vector3> GetAllCameraPositions() {
			var positions = new List<Vector3>();
			if (!_isInitialized) return positions;
			
			var cameras = UserCameras_MGR.instance;
			if (cameras == null) return positions;
			
			int count = cameras.GetViewCameraCount();
			for (int i = 0; i < count; i++) {
				var camera = cameras.GetViewCamera(i);
				// Keep index alignment with GetViewCameraCount / get_camera_pos(i); inactive → zero.
				if (camera != null)
					positions.Add(camera.transform.position);
				else
					positions.Add(Vector3.zero);
			}
			
			return positions;
		}
		
		/// <summary>
		/// Get all camera rotations
		/// </summary>
		public List<Quaternion> GetAllCameraRotations() {
			var rotations = new List<Quaternion>();
			if (!_isInitialized) return rotations;
			
			var cameras = UserCameras_MGR.instance;
			if (cameras == null) return rotations;
			
			int count = cameras.GetViewCameraCount();
			for (int i = 0; i < count; i++) {
				var camera = cameras.GetViewCamera(i);
				if (camera != null)
					rotations.Add(camera.transform.rotation);
				else
					rotations.Add(Quaternion.identity);
			}
			
			return rotations;
		}
		
		/// <summary>
		/// Get all camera FOVs
		/// </summary>
		public List<float> GetAllCameraFOVs() {
			var fovs = new List<float>();
			if (!_isInitialized) return fovs;
			
			var cameras = UserCameras_MGR.instance;
			if (cameras == null) return fovs;
			
			int count = cameras.GetViewCameraCount();
			for (int i = 0; i < count; i++) {
				var camera = cameras.GetViewCamera(i);
				if (camera != null && camera.fovMgr != null && camera.fovMgr._trueCameraFov >= 1f && camera.fovMgr._trueCameraFov <= 179f)
					fovs.Add(camera.fovMgr._trueCameraFov);
				else if (camera != null && camera.myCamera != null)
					fovs.Add(camera.myCamera.fieldOfView);
				else
					fovs.Add(0f);
			}
			
			return fovs;
		}
		
		/// <summary>
		/// Get list of selected mesh IDs
		/// </summary>
		public List<ushort> GetSelectedMeshIDs() {
			if (!_isInitialized) return new List<ushort>();
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return new List<ushort>();
			
			var selected = modelsHandler.selectedMeshes;
			var ids = new List<ushort>();
			foreach (var mesh in selected) {
				if (mesh != null) {
					ids.Add(mesh.unique_id);
				}
			}
			return ids;
		}
		
		/// <summary>
		/// When multiple submeshes are selected, the mesh under the cursor (or last selected) for single-target transform; prefer over <c>GetSelectedMeshIDs()[0]</c>.
		/// </summary>
		public ushort GetManipulationTargetMeshId() {
			if (!_isInitialized) return 0;
			var m = ModelsHandler_3D.instance != null ? ModelsHandler_3D.instance.GetManipulationTargetMesh() : null;
			return m != null ? m.unique_id : (ushort)0;
		}
		
		// ============================================
		// SCENE INFORMATION
		// ============================================
		
		/// <summary>
		/// Get total mesh count in scene
		/// </summary>
		public int GetTotalMeshCount() {
			if (!_isInitialized) return 0;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return 0;
			
			return modelsHandler.meshes.Count;
		}
		
		/// <summary>
		/// Get selected mesh count
		/// </summary>
		public int GetSelectedMeshCount() {
			if (!_isInitialized) return 0;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return 0;
			
			return modelsHandler.selectedMeshes.Count;
		}
		
		/// <summary>
		/// Get all mesh IDs in scene
		/// </summary>
		public List<ushort> GetAllMeshIDs() {
			if (!_isInitialized) return new List<ushort>();
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return new List<ushort>();
			
			var ids = new List<ushort>();
			foreach (var mesh in modelsHandler.meshes) {
				if (mesh != null) {
					ids.Add(mesh.unique_id);
				}
			}
			return ids;
		}
		
		/// <summary>
		/// Get bounds of all selected meshes
		/// </summary>
		public Bounds? GetSelectedMeshesBounds() {
			if (!_isInitialized) return null;
			
			var modelsHandler = ModelsHandler_3D.instance;
			if (modelsHandler == null) return null;
			
			if (modelsHandler.selectedMeshes.Count == 0) return null;
			
			return modelsHandler.GetTotalBounds_ofSelectedMeshes();
		}
		
		// ============================================
		// STABLE DIFFUSION OPERATIONS
		// ============================================
		
		/// <summary>
		/// Get positive prompt
		/// </summary>
		public string GetPositivePrompt() {
			if (!_isInitialized) return null;
			
			var prompts = StableDiffusion_Prompts_UI.instance;
			if (prompts == null) return null;
			
			return prompts.positivePrompt;
		}
		
		/// <summary>
		/// Set positive prompt
		/// </summary>
		public bool SetPositivePrompt(string prompt) {
			if (!_isInitialized) return false;
			// Match SetNegativePrompt / RPC default (params["prompt"] ?? ""): allow "" to clear; reject null only.
			if (prompt == null) return false;
			
			var prompts = StableDiffusion_Prompts_UI.instance;
			if (prompts == null) return false;
			
			prompts.SetPositivePrompt(prompt);
			return true;
		}
		
		/// <summary>
		/// Get negative prompt
		/// </summary>
		public string GetNegativePrompt() {
			if (!_isInitialized) return null;
			
			var prompts = StableDiffusion_Prompts_UI.instance;
			if (prompts == null) return null;
			
			return prompts.negativePrompt;
		}
		
		/// <summary>
		/// Set negative prompt
		/// </summary>
		public bool SetNegativePrompt(string prompt) {
			if (!_isInitialized) return false;
			if (prompt == null) return false;
			
			var prompts = StableDiffusion_Prompts_UI.instance;
			if (prompts == null) return false;
			
			prompts.SetNegativePrompt(prompt);
			return true;
		}
		
		/// <summary>
		/// Trigger texture generation
		/// </summary>
		public bool TriggerTextureGeneration(bool isBackground = false) {
			if (!_isInitialized) return false;
			
			var sdHub = StableDiffusion_Hub.instance;
			if (sdHub == null) return false;
			
			if (sdHub._generating) return false; // Already generating
			
			sdHub.Generate(isMakingBackgrounds: isBackground);
			// Generate() is void and may early-return from DenyWithMessage — only success if work started.
			return sdHub._generating || sdHub._finalPreparations_beforeGen;
		}
		
		/// <summary>
		/// Stop current generation
		/// </summary>
		public bool StopGeneration() {
			if (!_isInitialized) return false;

			bool hubBusy = StableDiffusion_Hub.instance != null && StableDiffusion_Hub.instance._generating;
			bool gen3dBusy = Gen3D_API.instance != null && Gen3D_API.instance.isBusy;
			if (!hubBusy && !gen3dBusy) return false;

			// Multicast cancel (SD Hub, rembg, ShadowR, HDR, Gen3D) — Hub.OnStop alone ignores custom workflows.
			GenerateButtons_UI.OnCancelGenerationButton?.Invoke();
			return true;
		}
		
		/// <summary>
		/// Check if generation is in progress
		/// </summary>
		public bool IsGenerating() {
			if (!_isInitialized) return false;
			
			// Gen3D jobs must count too — agents/bridge polled false during live 3D generation.
			var gen3d = Gen3D_API.instance;
			if (gen3d != null && gen3d.isBusy) return true;
			
			var sdHub = StableDiffusion_Hub.instance;
			if (sdHub == null) return false;

			// Match TriggerTextureGeneration honesty: prep frames are live work. Polling only
			// _generating lets add-ons export the previous UV as if the new map had landed.
			return sdHub._generating || sdHub._finalPreparations_beforeGen;
		}
		
		/// <summary>
		/// Check if Stable Diffusion service is connected
		/// </summary>
		public bool IsSDConnected() {
			if (!_isInitialized) return false;
			return Connection_MGR.is_sd_connected;
		}

		/// <summary>Force SERV strip disconnected (Cloud Inference Disconnect — do not wait for ping timeout).</summary>
		public bool MarkSdDisconnected() {
			if (!_isInitialized) return false;
			return Connection_MGR.ForceMarkSdDisconnected();
		}

		public bool TryGetSdConnectionEndpoint(out string ip, out int port) {
			ip = "";
			port = 0;
			if (!_isInitialized) return false;
			return Connection_MGR.TryGetSdConnectionEndpoint(out ip, out port);
		}

		public bool SetSdConnectionEndpoint(string ip, int port) {
			if (!_isInitialized) return false;
			return Connection_MGR.SetSdConnectionEndpoint(ip, port);
		}
		
		/// <summary>
		/// Check if 3D generation service is connected
		/// </summary>
		public bool Is3DConnected() {
			if (!_isInitialized) return false;
			return Connection_MGR.is_3d_connected;
		}
		
		/// <summary>
		/// Check if 3D generation can start
		/// </summary>
		public bool Is3DGenerationReady() {
			if (!_isInitialized) return false;
			return Gen3D_MGR.isCanStart_make_meshes_and_tex();
		}
		
		/// <summary>
		/// Check if 3D generation is in progress
		/// </summary>
		public bool Is3DGenerationInProgress() {
			if (!_isInitialized) return false;
			var gen3D = Gen3D_API.instance;
			if (gen3D == null) return false;
			return gen3D.isBusy;
		}
		
		/// <summary>
		/// Trigger 3D generation (make_meshes_and_tex)
		/// Note: This uses default UI inputs. For custom parameters, use Gen3D_MGR directly.
		/// </summary>
		public bool Trigger3DGeneration() {
			if (!_isInitialized) return false;
			
			var gen3D = Gen3D_MGR.instance;
			if (gen3D == null) return false;
			
			return gen3D.Trigger3DGeneration();
		}
		
		// ============================================
		// PROJECTION CAMERA OPERATIONS
		// ============================================
		
		/// <summary>
		/// Get projection camera count
		/// </summary>
		public int GetProjectionCameraCount() {
			if (!_isInitialized) return 0;
			
			var projMGR = ProjectorCameras_MGR.instance;
			if (projMGR == null) return 0;
			
			return projMGR.num_projCameras;
		}
		
		/// <summary>
		/// Get projection camera position
		/// </summary>
		public Vector3? GetProjectionCameraPosition(int cameraIndex) {
			if (!_isInitialized) return null;
			
			var projMGR = ProjectorCameras_MGR.instance;
			if (projMGR == null) return null;
			
			var projCam = projMGR.ix_toProjCam(cameraIndex);
			if (projCam == null) return null;
			
			return projCam.transform.position;
		}
		
		// ============================================
		// EXPORT OPERATIONS
		// ============================================
		
		/// <summary>
		/// Export 3D model with textures
		/// </summary>
		public bool Export3DWithTextures() {
			if (!_isInitialized) return false;
			
			var saveMGR = Save_MGR.instance;
			if (saveMGR == null) return false;
			
			return saveMGR.Export3D_with_textures();
		}

		/// <summary>
		/// Send current visible geometry directly to the Blender SPZ GO listener.
		/// This is geometry-only; the existing FBX/texture export remains the progressive completion path.
		/// </summary>
		public bool StreamCurrentModelToBlender(
			string host, int port, bool useGzip, out int meshCount, out string error
		) {
			meshCount = 0;
			error = null;
			if (!_isInitialized) {
				error = "FastPath API not initialized";
				return false;
			}
			var save = Save_MGR.instance;
			if (save != null
			    && (save._isSaving
			        || save._isLoading
			        || (save.SaveLoadHelper != null && save.SaveLoadHelper.IsProjectSaveInFlight))) {
				error = "another save, load, or export is in progress";
				return false;
			}
			var mh = ModelsHandler_3D.instance;
			if (mh == null) {
				error = "ModelsHandler unavailable";
				return false;
			}
			return mh.TryStreamCurrentModelToBlender(host, port, useGzip, out meshCount, out error);
		}
		
		/// <summary>
		/// Load a 3D file from an absolute path (DCC / automation; same as Load model, no file dialog).
		/// </summary>
		public bool Import3DModelFromFile(string absolutePath, string hostIdHint = null, string albedoFilepath = null) {
			if (!_isInitialized) {
				UnityEngine.Debug.LogWarning("[FastPath_API] Import3DModelFromFile: API not initialized yet.");
				return false;
			}
			if (string.IsNullOrEmpty(absolutePath)) {
				UnityEngine.Debug.LogWarning("[FastPath_API] Import3DModelFromFile: empty path.");
				return false;
			}
			if (!File.Exists(absolutePath)) {
				UnityEngine.Debug.LogWarning("[FastPath_API] Import3DModelFromFile: file not found: " + absolutePath);
				return false;
			}
			var mh = ModelsHandler_3D.instance;
			if (mh == null) {
				UnityEngine.Debug.LogWarning("[FastPath_API] Import3DModelFromFile: ModelsHandler_3D.instance is null.");
				return false;
			}
			// Assimp snapshots the shared basis at load. A ZBrush OBJ must not come in on Blender's
			// last orientation just because that host exported more recently.
			string hostId = SpzGoHostPrefs.ResolveHostIdForExport(absolutePath, hostIdHint);
			SpzGoHostPrefs.TryApplyExportBasisForPath(absolutePath, hostIdHint);
			bool applyExportAxisBasis = SpzGoHostPrefs.ShouldApplyExportAxisBasisOnImport(hostId);
			string albedo = albedoFilepath;
			if (string.IsNullOrEmpty(albedo) || !File.Exists(albedo)) {
				try {
					string sibling = Path.ChangeExtension(absolutePath, ".png");
					if (!string.IsNullOrEmpty(sibling) && File.Exists(sibling))
						albedo = sibling;
				} catch {
					albedo = albedoFilepath;
				}
			}
			// Always reset first: a previous GO/FBX handshake PNG must not stamp this mesh.
			mh.SetPendingExchangeAlbedo(null);
			if (!string.IsNullOrEmpty(albedo) && File.Exists(albedo))
				mh.SetPendingExchangeAlbedo(albedo);
			bool started = mh.TryImportModelFromFile(absolutePath, applyExportAxisBasis);
			if (!started)
				mh.SetPendingExchangeAlbedo(null);
			return started;
		}
		
		/// <summary>
		/// Export 3D + associated textures to a known full mesh path (no file dialog; textures share base name).
		/// Optional <paramref name="hostId"/> (or exchange-path inference) pushes that host's axis/flip into
		/// the shared writer basis before the mesh is encoded — DCC HTTP pulls must not reuse another
		/// host's orientation from the last logo Export.
		/// </summary>
		public bool Export3DWithTexturesToPath(string meshFilePath, string hostId = null) {
			if (!_isInitialized) {
				UnityEngine.Debug.LogWarning("[FastPath_API] Export3DWithTexturesToPath: API not initialized yet.");
				return false;
			}
			if (string.IsNullOrEmpty(meshFilePath)) {
				UnityEngine.Debug.LogWarning("[FastPath_API] Export3DWithTexturesToPath: empty mesh file path.");
				return false;
			}
			var sm = Save_MGR.instance;
			if (sm == null) {
				UnityEngine.Debug.LogWarning("[FastPath_API] Export3DWithTexturesToPath: Save_MGR.instance is null.");
				return false;
			}
			string norm;
			try {
				norm = Path.GetFullPath(meshFilePath);
			} catch {
				UnityEngine.Debug.LogWarning("[FastPath_API] Export3DWithTexturesToPath: invalid path: " + meshFilePath);
				return false;
			}
			if (string.IsNullOrEmpty(Path.GetFileName(norm))) {
				UnityEngine.Debug.LogWarning("[FastPath_API] Export3DWithTexturesToPath: missing filename in path: " + norm);
				return false;
			}
			try {
				var dir = Path.GetDirectoryName(norm);
				if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) {
					Directory.CreateDirectory(dir);
				}
			} catch {
				UnityEngine.Debug.LogWarning("[FastPath_API] Export3DWithTexturesToPath: cannot create directory for: " + norm);
				return false;
			}
			SpzGoHostPrefs.TryApplyExportBasisForPath(norm, hostId);
			return sm.Export3D_with_textures_ToPath(norm);
		}

		const string SpzGoBridgeShipSubpath = "Addons/StableProjectorzGO/BlenderBridge";
		const int SpzGoBlenderInstallTimeoutMs = 180_000;

		/// <summary>
		/// Shipped Blender bridge folder under StreamingAssets (player builds include it).
		/// </summary>
		public static string GetSpzGoBlenderBridgeShipDir() {
			try {
				return Path.GetFullPath(Path.Combine(Application.streamingAssetsPath, SpzGoBridgeShipSubpath));
			} catch {
				return null;
			}
		}

		/// <summary>
		/// Best-effort locate blender.exe (Windows Program Files / LocalAppData / Steam; else PATH "blender").
		/// When several installs exist, the highest <c>Blender major.minor</c> in the path wins.
		/// </summary>
		public static string FindBlenderExecutable() {
			try {
				if (Application.platform == RuntimePlatform.WindowsPlayer
				    || Application.platform == RuntimePlatform.WindowsEditor) {
					var candidates = new List<string>();
					void AddGlobs(string root) {
						if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return;
						string foundation = Path.Combine(root, "Blender Foundation");
						if (!Directory.Exists(foundation)) return;
						foreach (var dir in Directory.GetDirectories(foundation, "Blender *")) {
							string ex = Path.Combine(dir, "blender.exe");
							if (File.Exists(ex)) candidates.Add(ex);
						}
					}
					AddGlobs(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));
					AddGlobs(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
					string localProgs = Path.Combine(
						Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
					if (Directory.Exists(localProgs)) {
						foreach (var dir in Directory.GetDirectories(localProgs)) {
							if (Path.GetFileName(dir).IndexOf("Blender", StringComparison.OrdinalIgnoreCase) < 0)
								continue;
							string ex = Path.Combine(dir, "blender.exe");
							if (File.Exists(ex)) candidates.Add(ex);
						}
					}
					string steam = Path.Combine(
						Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
						"Steam", "steamapps", "common");
					if (Directory.Exists(steam)) {
						foreach (var dir in Directory.GetDirectories(steam, "Blender *")) {
							string ex = Path.Combine(dir, "blender.exe");
							if (File.Exists(ex)) candidates.Add(ex);
						}
					}
					return PickBlenderExecutable(candidates);
				}
				// Non-Windows: PATH
				string pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
				foreach (var part in pathEnv.Split(Path.PathSeparator)) {
					if (string.IsNullOrEmpty(part)) continue;
					string cand = Path.Combine(part, "blender");
					if (File.Exists(cand)) return cand;
				}
			} catch (Exception ex) {
				UnityEngine.Debug.LogWarning("[FastPath_API] FindBlenderExecutable: " + ex.Message);
			}
			return null;
		}

		/// <summary>
		/// Among discovered <c>blender.exe</c> paths, pick the highest Blender major.minor embedded in the
		/// path (e.g. <c>Blender 4.2</c> beats <c>Blender 3.6</c>). Unversioned paths rank last.
		/// </summary>
		public static string PickBlenderExecutable(IEnumerable<string> candidates) {
			if (candidates == null) return null;
			return candidates
				.Where(p => !string.IsNullOrEmpty(p))
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.OrderByDescending(ParseBlenderVersionFromPath)
				.FirstOrDefault();
		}

		public static (int major, int minor) ParseBlenderVersionFromPath(string path) {
			if (string.IsNullOrEmpty(path)) return (0, 0);
			var m = System.Text.RegularExpressions.Regex.Match(path, @"Blender (\d+)\.(\d+)",
				System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			if (!m.Success) return (0, 0);
			return (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
		}

		/// <summary>
		/// Install/update SPZ GO into the user's Blender via <c>blender --background --python install_into_blender.py</c>.
		/// Uses Win32 CreateProcess (StartExternalProcess) — System.Diagnostics.Process.Start asserts under IL2CPP.
		/// </summary>
		public bool TryInstallSpzGoBlenderBridge(string blenderExe, bool force, out string message) {
			message = null;
			string ship = GetSpzGoBlenderBridgeShipDir();
			if (string.IsNullOrEmpty(ship) || !Directory.Exists(ship)) {
				message = "BlenderBridge ship folder missing under StreamingAssets";
				return false;
			}
			string script = Path.Combine(ship, "install_into_blender.py");
			if (!File.Exists(script)) {
				message = "install_into_blender.py missing";
				return false;
			}
			if (string.IsNullOrWhiteSpace(blenderExe) || !File.Exists(blenderExe)) {
				blenderExe = FindBlenderExecutable();
			}
			if (string.IsNullOrWhiteSpace(blenderExe) || !File.Exists(blenderExe)) {
				message = "blender.exe not found — set Blender path";
				return false;
			}

#if !(UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN)
			message = "Blender install from Unity is Windows-only in this build";
			return false;
#else
			string logPath = Path.Combine(Path.GetTempPath(), "spz_go_blender_install_" + Guid.NewGuid().ToString("N") + ".log");
			string batPath = Path.Combine(Path.GetTempPath(), "spz_go_blender_install_" + Guid.NewGuid().ToString("N") + ".bat");
			try {
				var bat = new StringBuilder();
				bat.AppendLine("@echo off");
				bat.Append('"').Append(blenderExe).Append('"');
				bat.Append(" --background --python \"").Append(script).Append("\" -- --src \"").Append(ship).Append('"');
				if (force)
					bat.Append(" --force");
				bat.Append(" > \"").Append(logPath).Append("\" 2>&1");
				bat.AppendLine();
				File.WriteAllText(batPath, bat.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

				string workDir = Path.GetDirectoryName(blenderExe);
				if (string.IsNullOrEmpty(workDir) || !Directory.Exists(workDir))
					workDir = Path.GetTempPath();

				uint pid = Lavender.Systems.StartExternalProcess.Run_Bat_or_Shortcut_or_Command(
					batPath, isJustFile: true, workDir, keepWindow: false, hidden: true, attachToConsole: false);
				if (pid == 0) {
					message = "failed to start blender (CreateProcess)";
					return false;
				}
				if (!Lavender.Systems.StartExternalProcess.WaitForProcessExit(pid, SpzGoBlenderInstallTimeoutMs)) {
					try { Lavender.Systems.StartExternalProcess.KillProcessTree(pid); } catch { }
					message = "blender install timed out";
					return false;
				}
				// Brief settle — redirected log may still flush after cmd.exe exits.
				System.Threading.Thread.Sleep(100);

				string combined = "";
				if (File.Exists(logPath)) {
					try { combined = File.ReadAllText(logPath); } catch { combined = ""; }
				}
				// If log still empty but child somehow lingering, poll briefly for markers.
				if (string.IsNullOrEmpty(combined)) {
					for (int i = 0; i < 20; i++) {
						System.Threading.Thread.Sleep(100);
						if (File.Exists(logPath)) {
							try { combined = File.ReadAllText(logPath); } catch { combined = ""; }
							if (!string.IsNullOrEmpty(combined)) break;
						}
						if (!Lavender.Systems.StartExternalProcess.IsProcessRunning(pid) && File.Exists(logPath))
							break;
					}
				}
				string marker = null;
				foreach (var line in combined.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
					string s = line.Trim();
					if (s.StartsWith("SPZ_GO_INSTALL_OK", StringComparison.Ordinal)
					    || s.StartsWith("SPZ_GO_INSTALL_SKIP", StringComparison.Ordinal)
					    || s.StartsWith("SPZ_GO_INSTALL_FAIL", StringComparison.Ordinal)) {
						marker = s;
					}
				}
				if (string.IsNullOrEmpty(marker)) {
					message = string.IsNullOrEmpty(combined)
						? "no status marker from blender (empty log)"
						: "no status marker from blender";
					return false;
				}
				message = marker;
				return marker.StartsWith("SPZ_GO_INSTALL_OK", StringComparison.Ordinal)
				       || marker.StartsWith("SPZ_GO_INSTALL_SKIP", StringComparison.Ordinal);
			} catch (Exception ex) {
				message = ex.Message;
				return false;
			} finally {
				try { if (File.Exists(batPath)) File.Delete(batPath); } catch { }
				try { if (File.Exists(logPath)) File.Delete(logPath); } catch { }
			}
#endif
		}

		const string SpzGoZBrushBridgeShipSubpath = "Addons/StableProjectorzGO/ZBrushBridge";
		const string SpzGoPainterBridgeShipSubpath = "Addons/StableProjectorzGO/PainterBridge";

		public static string GetSpzGoZBrushBridgeShipDir() => GetSpzGoShipDir(SpzGoZBrushBridgeShipSubpath);
		public static string GetSpzGoPainterBridgeShipDir() => GetSpzGoShipDir(SpzGoPainterBridgeShipSubpath);

		static string GetSpzGoShipDir(string subpath) {
			try {
				return Path.GetFullPath(Path.Combine(Application.streamingAssetsPath, subpath));
			} catch {
				return null;
			}
		}

		/// <summary>
		/// User-writable ZBrush data folder (never Program Files). ZBrush 2026 keeps user data under
		/// Public Documents (e.g. <c>C:\Users\Public\Documents\ZBrushData2026</c>), not the personal
		/// Documents folder, so search there first, then personal Documents / home. Returns the newest
		/// matching ZBrushData* root; empty when none is found.
		/// </summary>
		public static string FindZBrushUserScriptsDir() {
			try {
				string publicRoot = Environment.GetEnvironmentVariable("PUBLIC");
				if (string.IsNullOrEmpty(publicRoot)) publicRoot = @"C:\Users\Public";
				string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
				string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
				return PickZBrushDataDir(new[] {
					Path.Combine(publicRoot, "Documents"),
					Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
					Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
					Path.Combine(roaming, "Maxon"),
					Path.Combine(local, "Maxon"),
					roaming,
				});
			} catch (Exception ex) {
				UnityEngine.Debug.LogWarning("[FastPath_API] FindZBrushUserScriptsDir: " + ex.Message);
				return "";
			}
		}

		/// <summary>
		/// When ZBrush is installed but has never created its user tree, make
		/// <c>Public\Documents\ZBrushData&lt;year&gt;</c> from the registry year. Empty when ZBrush
		/// is not installed. Never writes the install directory or a GoZ folder.
		/// </summary>
		public static string EnsureZBrushUserDataDir() {
			string found = FindZBrushUserScriptsDir();
			if (!string.IsNullOrEmpty(found)) return found;
			int year = DiscoverInstalledZBrushYear();
			if (year < 2000) return "";
			try {
				string publicRoot = Environment.GetEnvironmentVariable("PUBLIC");
				if (string.IsNullOrEmpty(publicRoot)) publicRoot = @"C:\Users\Public";
				string dir = Path.Combine(publicRoot, "Documents", "ZBrushData" + year);
				Directory.CreateDirectory(dir);
				return dir;
			} catch (Exception ex) {
				UnityEngine.Debug.LogWarning("[FastPath_API] EnsureZBrushUserDataDir: " + ex.Message);
				return "";
			}
		}

		/// <summary>Year from a ZBrush display name or version string; 0 when none.</summary>
		public static int ParseZBrushYearFromText(string text) {
			if (string.IsNullOrEmpty(text)) return 0;
			var m = System.Text.RegularExpressions.Regex.Match(text, @"20\d{2}");
			return m.Success && int.TryParse(m.Value, out int year) ? year : 0;
		}

		/// <summary>
		/// Highest ZBrush year recorded under the Maxon or Uninstall registry keys. 0 when ZBrush
		/// is not installed. Read-only.
		/// </summary>
		public static int DiscoverInstalledZBrushYear() {
			try {
				int best = 0;
				best = Math.Max(best, ReadZBrushYearFromKey(
					Microsoft.Win32.Registry.LocalMachine, @"SOFTWARE\Maxon"));
				best = Math.Max(best, ReadZBrushYearFromKey(
					Microsoft.Win32.Registry.CurrentUser, @"SOFTWARE\Maxon"));
				best = Math.Max(best, ReadZBrushYearFromUninstall(
					Microsoft.Win32.Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"));
				best = Math.Max(best, ReadZBrushYearFromUninstall(
					Microsoft.Win32.Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"));
				return best;
			} catch (Exception ex) {
				UnityEngine.Debug.LogWarning("[FastPath_API] DiscoverInstalledZBrushYear: " + ex.Message);
				return 0;
			}
		}

		static int ReadZBrushYearFromKey(Microsoft.Win32.RegistryKey hive, string path) {
			using (var key = hive.OpenSubKey(path)) {
				if (key == null) return 0;
				int best = 0;
				foreach (var name in key.GetSubKeyNames()) {
					if (name.IndexOf("zbrush", StringComparison.OrdinalIgnoreCase) < 0) continue;
					best = Math.Max(best, ParseZBrushYearFromText(name));
					using (var sub = key.OpenSubKey(name)) {
						if (sub == null) continue;
						foreach (var valueName in new[] { "Version", "DisplayVersion", "DisplayName" }) {
							best = Math.Max(best, ParseZBrushYearFromText(sub.GetValue(valueName) as string));
						}
					}
				}
				return best;
			}
		}

		static int ReadZBrushYearFromUninstall(Microsoft.Win32.RegistryKey hive, string path) {
			using (var key = hive.OpenSubKey(path)) {
				if (key == null) return 0;
				int best = 0;
				foreach (var name in key.GetSubKeyNames()) {
					using (var sub = key.OpenSubKey(name)) {
						if (sub == null) continue;
						string display = sub.GetValue("DisplayName") as string;
						if (string.IsNullOrEmpty(display) || display.IndexOf("zbrush", StringComparison.OrdinalIgnoreCase) < 0)
							continue;
						best = Math.Max(best, ParseZBrushYearFromText(display));
						best = Math.Max(best, ParseZBrushYearFromText(sub.GetValue("DisplayVersion") as string));
					}
				}
				return best;
			}
		}

		/// <summary>
		/// Rank ZBrush data folders found under <paramref name="roots"/>. "ZBrushData&lt;year&gt;" is the
		/// folder ZBrush actually creates and wins first (highest year, then mtime). A Maxon
		/// <c>ZBrush_*</c> user-asset folder is next. Anything that merely contains "zbrush" is last.
		/// </summary>
		public static string PickZBrushDataDir(IEnumerable<string> roots) {
			var canonical = new List<string>();
			var asset = new List<string>();
			var loose = new List<string>();
			foreach (var root in roots) {
				if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
				foreach (var dir in Directory.GetDirectories(root)) {
					string name = Path.GetFileName(dir);
					if (name.StartsWith("ZBrushData", StringComparison.OrdinalIgnoreCase))
						canonical.Add(dir);
					else if (IsMaxonZBrushAssetDir(dir))
						asset.Add(dir);
					else if (name.IndexOf("zbrush", StringComparison.OrdinalIgnoreCase) >= 0)
						loose.Add(dir);
				}
			}
			if (canonical.Count > 0) {
				return canonical
					.OrderByDescending(ParseZBrushDataYear)
					.ThenByDescending(ZBrushDirMtime)
					.FirstOrDefault() ?? "";
			}
			if (asset.Count > 0)
				return asset.OrderByDescending(ZBrushDirMtime).FirstOrDefault() ?? "";
			return loose.OrderByDescending(ZBrushDirMtime).FirstOrDefault() ?? "";
		}

		/// <summary>A <c>Maxon\ZBrush*</c> user-asset folder (2026.1 hash tree), not a scratch folder.</summary>
		public static bool IsMaxonZBrushAssetDir(string dir) {
			if (string.IsNullOrEmpty(dir)) return false;
			string name = Path.GetFileName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
			if (name.IndexOf("zbrush", StringComparison.OrdinalIgnoreCase) < 0) return false;
			string parent = Path.GetFileName(Path.GetDirectoryName(dir) ?? "");
			return parent.Equals("Maxon", StringComparison.OrdinalIgnoreCase);
		}

		static DateTime ZBrushDirMtime(string path) {
			try { return Directory.GetLastWriteTimeUtc(path); } catch { return DateTime.MinValue; }
		}

		public const string ZBrushAutoloadFolderName = "SpzGoAutoload";

		/// <summary>
		/// Keep every existing <c>ZBRUSH_PLUGIN_PATH</c> entry and point exactly one at
		/// <paramref name="autoloadDir"/>. A previous SpzGoAutoload entry is replaced.
		/// </summary>
		public static string MergeZBrushPluginPath(string existing, string autoloadDir) {
			var parts = new List<string>();
			if (!string.IsNullOrEmpty(existing)) {
				foreach (var raw in existing.Split(';')) {
					string item = (raw ?? "").Trim().Trim('"');
					if (item.Length == 0) continue;
					string tail = Path.GetFileName(item.TrimEnd('\\', '/'));
					if (string.Equals(tail, ZBrushAutoloadFolderName, StringComparison.OrdinalIgnoreCase))
						continue;
					parts.Add(item);
				}
			}
			if (!string.IsNullOrEmpty(autoloadDir))
				parts.Add(autoloadDir);
			return string.Join(";", parts);
		}

		[System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true, CharSet = System.Runtime.InteropServices.CharSet.Auto)]
		static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, UIntPtr wParam, string lParam, uint fuFlags, uint uTimeout, out UIntPtr lpdwResult);

		/// <summary>
		/// Raw HKCU value, without expanding <c>REG_EXPAND_SZ</c>. Writing the expanded text
		/// back would freeze another plugin's <c>%USERPROFILE%</c> entry into a literal path.
		/// </summary>
		public static string ReadUserEnvironmentRaw(string name) {
			if (string.IsNullOrEmpty(name)) return "";
			using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Environment", writable: false)) {
				if (key == null) return "";
				object value = key.GetValue(name, "", Microsoft.Win32.RegistryValueOptions.DoNotExpandEnvironmentNames);
				return value as string ?? "";
			}
		}

		/// <summary>
		/// Append the autoload folder to the user ZBRUSH_PLUGIN_PATH. Keeps unexpanded
		/// entries already there, and notifies Explorer off the Install click's thread.
		/// </summary>
		public static bool TryRegisterZBrushPluginAutoload(string autoloadDir, out string message) {
			message = null;
			if (string.IsNullOrEmpty(autoloadDir)) {
				message = "autoload folder missing";
				return false;
			}
			try {
				string existing = ReadUserEnvironmentRaw("ZBRUSH_PLUGIN_PATH");
				string merged = MergeZBrushPluginPath(existing, autoloadDir);
				using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey("Environment", writable: true)) {
					if (key == null) {
						message = "could not open HKCU Environment";
						return false;
					}
					key.SetValue("ZBRUSH_PLUGIN_PATH", merged, Microsoft.Win32.RegistryValueKind.ExpandString);
				}
				// Explorer only picks up the new variable after WM_SETTINGCHANGE. Broadcast off the
				// UI thread: HWND_BROADCAST from the Install click waits on every top-level window.
				var broadcast = new System.Threading.Thread(BroadcastEnvironmentChange);
				broadcast.IsBackground = true;
				broadcast.Name = "SpzGoEnvBroadcast";
				broadcast.Start();
				message = merged;
				return true;
			} catch (Exception e) {
				message = e.Message;
				return false;
			}
		}

		static void BroadcastEnvironmentChange() {
			try {
				SendMessageTimeout(new IntPtr(0xffff), 0x001A, UIntPtr.Zero, "Environment", 2, 1000, out _);
			} catch { /* registry write already landed; a fresh logon still sees it */ }
		}

		/// <summary>Year from <c>ZBrushData2026</c>; 0 when the name has no trailing year.</summary>
		public static int ParseZBrushDataYear(string pathOrName) {
			if (string.IsNullOrEmpty(pathOrName)) return 0;
			string name = Path.GetFileName(pathOrName.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
			var m = System.Text.RegularExpressions.Regex.Match(name, @"ZBrushData(\d{4})",
				System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			return m.Success && int.TryParse(m.Groups[1].Value, out int year) ? year : 0;
		}

		/// <summary>
		/// Substance Painter install records from the Uninstall keys (64-bit and 32-bit views, machine and
		/// user) and App Paths. Read-only. Works for any install drive or folder.
		/// </summary>
		public static List<PainterInstallInfo> ReadPainterInstallsFromRegistry() {
			var found = new List<PainterInstallInfo>();
			try {
				var roots = new[] {
					Microsoft.Win32.Registry.LocalMachine,
					Microsoft.Win32.Registry.CurrentUser,
				};
				string[] uninstallPaths = {
					@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
					@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
				};
				foreach (var hive in roots) {
					foreach (var up in uninstallPaths) {
						try {
							using (var key = hive.OpenSubKey(up)) {
								if (key == null) continue;
								foreach (var sub in key.GetSubKeyNames()) {
									using (var k = key.OpenSubKey(sub)) {
										if (k == null) continue;
										string name = k.GetValue("DisplayName") as string;
										if (!PainterInstallLocator.IsPainterName(name)) continue;
										string loc = k.GetValue("InstallLocation") as string;
										if (string.IsNullOrEmpty(loc)) loc = k.GetValue("DisplayIcon") as string;
										found.Add(new PainterInstallInfo {
											DisplayName = name,
											DisplayVersion = k.GetValue("DisplayVersion") as string ?? "",
											InstallLocation = loc ?? "",
										});
									}
								}
							}
						} catch { }
					}
				}
				// App Paths: default value is the exe path. Used when the uninstall entry has no folder.
				try {
					using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
						@"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\Adobe Substance 3D Painter.exe")) {
						string exe = key != null ? key.GetValue(null) as string : null;
						if (!string.IsNullOrEmpty(exe)) {
							found.Add(new PainterInstallInfo {
								DisplayName = "Adobe Substance 3D Painter",
								DisplayVersion = "",
								InstallLocation = exe,
							});
						}
					}
				} catch { }
			} catch (Exception ex) {
				UnityEngine.Debug.LogWarning("[FastPath_API] ReadPainterInstallsFromRegistry: " + ex.Message);
			}
			return found;
		}

		/// <summary>
		/// Painter's own log (<c>%LOCALAPPDATA%\Adobe\Adobe Substance 3D Painter\log.txt</c>). Read with
		/// shared access because a running Painter keeps it open. Empty when missing.
		/// </summary>
		public static string ReadPainterLogText() {
			try {
				string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
				string path = Path.Combine(local, "Adobe", PainterInstallLocator.DefaultUserFolderLeaf, "log.txt");
				if (!File.Exists(path)) return "";
				// The plugin search line is written once at Painter startup. A long session pushes it up the
				// log, so keep a generous tail (16 MB) rather than the last 1 MB, which missed it in long
				// sessions and fell back to a Documents guess. Still bounded, so the read stays cheap.
				const long maxBytes = 16L * 1024 * 1024;
				using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) {
					if (fs.Length > maxBytes) fs.Seek(-maxBytes, SeekOrigin.End);
					using (var sr = new StreamReader(fs)) {
						return sr.ReadToEnd();
					}
				}
			} catch (Exception ex) {
				UnityEngine.Debug.LogWarning("[FastPath_API] ReadPainterLogText: " + ex.Message);
				return "";
			}
		}

		/// <summary>
		/// Finds Painter's install and the user python folder the bridge should be copied into. Never
		/// writes into Program Files. Creates the default user tree only when Painter is installed and has
		/// never created one.
		/// </summary>
		public static PainterLocation LocatePainter() {
			try {
				var docs = new List<string>();
				string myDocs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
				if (!string.IsNullOrEmpty(myDocs)) docs.Add(myDocs);
				string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
				if (!string.IsNullOrEmpty(profile)) {
					string profileDocs = Path.Combine(profile, "Documents");
					if (!docs.Any(d => string.Equals(d, profileDocs, StringComparison.OrdinalIgnoreCase))) docs.Add(profileDocs);
				}
				return PainterInstallLocator.Resolve(
					ReadPainterInstallsFromRegistry(), ReadPainterLogText(), docs, new PainterDiskFileSystem());
			} catch (Exception ex) {
				UnityEngine.Debug.LogWarning("[FastPath_API] LocatePainter: " + ex.Message);
				return new PainterLocation();
			}
		}

		/// <summary>Painter <c>python</c> folder for the bridge, or "" when Painter cannot be located.</summary>
		public static string FindPainterPythonRoot() => LocatePainter().PythonRoot ?? "";

		/// <summary>
		/// Copy a host bridge's ship files into a user-writable target and record the install marker.
		/// Pure file copy (no DCC subprocess): ZBrush/Painter both expose per-user script/plugin folders,
		/// so the logo lights up only after a real copy the probe can later re-verify (R13).
		/// </summary>
		public static bool TryInstallSpzGoBridgeByCopy(string hostId, string shipDir, string destDir,
			string[] shipFiles, string destSubdir, out string message, bool recordMarker = true) {
			message = null;
			if (string.IsNullOrEmpty(shipDir) || !Directory.Exists(shipDir)) {
				message = "bridge ship folder missing under StreamingAssets";
				return false;
			}
			if (string.IsNullOrEmpty(destDir)) {
				message = "could not resolve a user install folder for this host";
				return false;
			}
			string dest = string.IsNullOrEmpty(destSubdir) ? destDir : Path.Combine(destDir, destSubdir);
			if (shipFiles == null || shipFiles.Length == 0) {
				message = "no ship files";
				return false;
			}
			// Prove every ship file exists before touching dest. Copying as we go used to overwrite
			// the first plugin file and then return when a later one was missing, leaving a half update.
			var sources = new string[shipFiles.Length];
			for (int i = 0; i < shipFiles.Length; i++) {
				string name = shipFiles[i];
				if (string.IsNullOrEmpty(name)) {
					message = "invalid ship file name";
					return false;
				}
				sources[i] = Path.Combine(shipDir, name);
				if (!File.Exists(sources[i])) {
					message = "missing ship file " + name;
					return false;
				}
			}
			var staged = new string[shipFiles.Length];
			try {
				Directory.CreateDirectory(dest);
				for (int i = 0; i < shipFiles.Length; i++) {
					staged[i] = Path.Combine(dest, shipFiles[i] + ".spz_new");
					File.Copy(sources[i], staged[i], overwrite: true);
				}
				for (int i = 0; i < shipFiles.Length; i++) {
					string live = Path.Combine(dest, shipFiles[i]);
					if (File.Exists(live))
						File.Replace(staged[i], live, null);
					else
						File.Move(staged[i], live);
					staged[i] = null;
				}
			} catch (Exception e) {
				message = "copy failed: " + e.Message;
				return false;
			} finally {
				for (int i = 0; i < staged.Length; i++) {
					if (string.IsNullOrEmpty(staged[i])) continue;
					try { if (File.Exists(staged[i])) File.Delete(staged[i]); } catch { }
				}
			}
			// Readiness is read back from the marker, not from this return value. If the marker cannot be
			// written the copy is useless to the UI — the logo would stay not-ready and activating it
			// would report "bridge not installed" right after we claimed success.
			if (recordMarker && !SpzGoBridgeInstall.MarkInstalled(hostId, dest)) {
				message = "files copied to " + dest + " but the install marker could not be written";
				return false;
			}
			message = "SPZ_GO_INSTALL_OK: " + dest;
			return true;
		}

		/// <summary>
		/// Copy the bridge and its one-file startup hook. Every ship file is checked before either
		/// live folder is touched, so a missing autoload cannot replace a bridge the user already has.
		/// Does not write the install marker or the user environment variable.
		/// </summary>
		public static bool TryCopyZBrushBridgeFiles(string shipDir, string zbrushDataRoot, out string message) {
			message = null;
			if (string.IsNullOrEmpty(shipDir) || !Directory.Exists(shipDir)) {
				message = "bridge ship folder missing under StreamingAssets";
				return false;
			}
			if (string.IsNullOrEmpty(zbrushDataRoot)) {
				message = "could not resolve a user install folder for this host";
				return false;
			}
			string[] names = { "spz_zbrush_bridge.py", "spz_http.py", "spz_go_autoload.py" };
			for (int i = 0; i < names.Length; i++) {
				if (!File.Exists(Path.Combine(shipDir, names[i]))) {
					message = "missing ship file " + names[i];
					return false;
				}
			}
			string pyRoot = Path.Combine(zbrushDataRoot, "ZStartup", "Python");
			// Modules and the autoload are separate folders: ZBrush executes every .py on
			// ZBRUSH_PLUGIN_PATH, so spz_http.py must not sit in the startup folder.
			if (!TryInstallSpzGoBridgeByCopy(
				SpzGoHosts.ZBrushId, shipDir, pyRoot,
				new[] { "spz_zbrush_bridge.py", "spz_http.py" }, "SpzGo", out message, recordMarker: false))
				return false;
			return TryInstallSpzGoBridgeByCopy(
				SpzGoHosts.ZBrushId, shipDir, pyRoot,
				new[] { "spz_go_autoload.py" }, ZBrushAutoloadFolderName, out message, recordMarker: false);
		}

		public bool TryInstallSpzGoZBrushBridge(out string message) {
			string root = EnsureZBrushUserDataDir();
			if (string.IsNullOrEmpty(root)) {
				message = "could not find a ZBrush user folder — launch ZBrush once, then Install again";
				return false;
			}
			if (!TryCopyZBrushBridgeFiles(GetSpzGoZBrushBridgeShipDir(), root, out message))
				return false;
			string pyRoot = Path.Combine(root, "ZStartup", "Python");
			string autoDir = Path.Combine(pyRoot, ZBrushAutoloadFolderName);
			if (!TryRegisterZBrushPluginAutoload(autoDir, out string envMsg)) {
				message = "files copied but ZBrush startup was not registered: " + envMsg;
				return false;
			}
			string moduleDir = Path.Combine(pyRoot, "SpzGo");
			if (!SpzGoBridgeInstall.MarkInstalled(SpzGoHosts.ZBrushId, moduleDir)) {
				message = "files copied to " + moduleDir + " but the install marker could not be written";
				return false;
			}
			message = "SPZ_GO_INSTALL_OK: " + moduleDir + " — quit and reopen ZBrush; Tool:SPZ GO and ZPlugin:SPZ GO load on startup";
			return true;
		}

		/// <summary>
		/// Mirror of <see cref="TryCopyZBrushBridgeFiles"/> for Substance Painter. Modules and the
		/// one-file startup hook live in separate folders: Painter loads every module in
		/// <c>python/plugins</c> as a plugin, so the bridge and HTTP helper must not sit there.
		/// The first-generation flat files in <c>plugins/</c> are removed after a successful copy.
		/// </summary>
		public static bool TryCopyPainterBridgeFiles(string shipDir, string painterPythonRoot, out string message) {
			message = null;
			if (string.IsNullOrEmpty(shipDir) || !Directory.Exists(shipDir)) {
				message = "bridge ship folder missing under StreamingAssets";
				return false;
			}
			if (string.IsNullOrEmpty(painterPythonRoot)) {
				message = "could not resolve a Painter user python folder";
				return false;
			}
			string[] names = { "spz_painter_bridge.py", "spz_http.py", "spz_go_autoload.py" };
			for (int i = 0; i < names.Length; i++) {
				if (!File.Exists(Path.Combine(shipDir, names[i]))) {
					message = "missing ship file " + names[i];
					return false;
				}
			}
			if (!TryInstallSpzGoBridgeByCopy(
				SpzGoHosts.PainterId, shipDir, painterPythonRoot,
				new[] { "spz_painter_bridge.py", "spz_http.py" }, Path.Combine("modules", "SpzGo"),
				out message, recordMarker: false))
				return false;
			if (!TryInstallSpzGoBridgeByCopy(
				SpzGoHosts.PainterId, shipDir, painterPythonRoot,
				new[] { "spz_go_autoload.py" }, "startup", out message, recordMarker: false))
				return false;
			foreach (var legacy in new[] { "spz_painter_plugin.py", "spz_http.py" }) {
				try {
					string p = Path.Combine(painterPythonRoot, "plugins", legacy);
					if (File.Exists(p)) File.Delete(p);
				} catch (Exception e) {
					UnityEngine.Debug.LogWarning("[FastPath_API] could not remove legacy Painter file " + legacy + ": " + e.Message);
				}
			}
			return true;
		}

		public bool TryInstallSpzGoPainterBridge(out string message) {
			PainterLocation loc = LocatePainter();
			if (string.IsNullOrEmpty(loc.PythonRoot)) {
				message = string.IsNullOrEmpty(loc.InstallDir)
					? "Substance Painter was not found on this PC (no install in the registry and no user folder). Install Painter 12.x, then Install again."
					: "found Substance Painter at " + loc.InstallDir + " but could not pick a user folder for it";
				return false;
			}
			if (!TryCopyPainterBridgeFiles(GetSpzGoPainterBridgeShipDir(), loc.PythonRoot, out message))
				return false;
			string moduleDir = Path.Combine(loc.PythonRoot, "modules", "SpzGo");
			if (!SpzGoBridgeInstall.MarkInstalled(SpzGoHosts.PainterId, moduleDir)) {
				message = "files copied to " + moduleDir + " but the install marker could not be written";
				return false;
			}
			string where = (string.IsNullOrEmpty(loc.InstallDir) ? "" : " (Painter " + (loc.Version.Length > 0 ? loc.Version : "version unknown") + " at " + loc.InstallDir + ")")
				+ (loc.TreeCreated ? " — created the user folder Painter had not made yet" : "");
			message = "SPZ_GO_INSTALL_OK: " + moduleDir + where + " — restart Substance Painter; the SPZ GO menu loads on startup";
			return true;
		}

		/// <summary>
		/// Export projection textures
		/// </summary>
		public bool ExportProjectionTextures(bool isDilate = true) {
			if (!_isInitialized) return false;
			
			var saveMGR = Save_MGR.instance;
			if (saveMGR == null) return false;
			if (saveMGR._isSaving || saveMGR._isLoading) return false;
			
			// SaveProjectionTextures is void/async (file dialog); success means save actually started.
			saveMGR.SaveProjectionTextures(isDilate);
			return saveMGR._isSaving;
		}

		/// <summary>
		/// Export projection UV textures to a known PNG base path (no dialog). Waits via deferred JSON-RPC like ToPath mesh export.
		/// </summary>
		public bool ExportProjectionTexturesToPath(string textureBasePath, bool isDilate = true) {
			if (!_isInitialized) return false;
			if (string.IsNullOrEmpty(textureBasePath)) return false;
			var saveMGR = Save_MGR.instance;
			if (saveMGR == null) return false;
			if (saveMGR._isSaving || saveMGR._isLoading) return false;
			return saveMGR.ExportProjectionTexturesToPath(textureBasePath, isDilate);
		}
		
		/// <summary>
		/// Export view textures (what camera sees)
		/// </summary>
		public bool ExportViewTextures() {
			if (!_isInitialized) return false;
			
			var saveMGR = Save_MGR.instance;
			if (saveMGR == null) return false;
			if (saveMGR._isSaving || saveMGR._isLoading) return false;
			
			// SaveViewTextures is void/async (file dialog); success means save actually started.
			saveMGR.SaveViewTextures();
			return saveMGR._isSaving;
		}
		
		// ============================================
		// WORKFLOW MODE OPERATIONS
		// ============================================
		
		/// <summary>
		/// Get current workflow mode
		/// Returns: "ProjectionsMasking", "Inpaint_Color", "Inpaint_NoColor", "TotalObject", "WhereEmpty", "AntiShade"
		/// </summary>
		public string GetWorkflowMode() {
			if (!_isInitialized) return null;
			
			var workflow = WorkflowRibbon_UI.instance;
			if (workflow == null) return null;
			
			return workflow.currentMode().ToString();
		}
		
		/// <summary>
		/// Set workflow mode
		/// Valid modes: "ProjectionsMasking", "Inpaint_Color", "Inpaint_NoColor", "TotalObject", "WhereEmpty", "AntiShade"
		/// </summary>
		public bool SetWorkflowMode(string modeStr) {
			if (!_isInitialized) return false;
			if (string.IsNullOrEmpty(modeStr)) return false;
			
			var workflow = WorkflowRibbon_UI.instance;
			if (workflow == null) return false;
			
			if (Enum.TryParse<WorkflowRibbon_CurrMode>(modeStr, true, out var mode)) {
				workflow.Set_CurrentMode(mode, playAttentionAnim: false);
				return true;
			}
			
			return false;
		}

		// --- SD / Forge-facing generation options (workflow ribbon → WebUI) ---

		public void PopulateSdWorkflowOptions(JObject result) {
			// Settings-backed flags are useful even when the SD ribbon host is not yet resolved (load order / toolchest).
			var setMgr = Settings_MGR.instance;
			if (setMgr != null) {
				result["strict_mask_isolation"] = setMgr.get_sd_strictMaskIsolation();
				result["strict_mask_isolation_flip"] = setMgr.get_sd_strictIsolationFlipMask();
				result["inpainting_mask_invert"] = setMgr.get_sd_inpaintingMaskInvert();
			}
			var sd = SD_WorkflowOptionsRibbon_UI.instance;
			if (sd == null) {
				result["success"] = false;
				result["error"] = "SD_WorkflowOptionsRibbon_UI not available";
				return;
			}
			result["success"] = true;
			result["denoising_strength"] = sd.denoisingStrength;
			result["mask_blur_step01"] = sd.maskBlur_StepLength01;
			result["soft_inpaint"] = sd.isSoftInpaint;
			result["tileable_inpaint"] = sd.isTileable;
			result["ignore_depth_or_normals"] = sd.ignoreDepthOrNormals;
			result["edge_thresh"] = sd.edgeThresh;
			result["edge_thick"] = sd.edgeThick;
			var wf = WorkflowRibbon_UI.instance;
			if (wf != null)
				result["workflow_mode"] = wf.currentMode().ToString();
			result["sd_connected"] = Connection_MGR.is_sd_connected;
		}

		/// <summary>Settings strict inpaint isolation. Off leaves classic redo as OG. Persists in PlayerPrefs.</summary>
		public bool SetSdStrictMaskIsolation(bool on) {
			if (Settings_MGR.instance == null) return false;
			Settings_MGR.instance?.set_sd_strictMaskIsolation(on);
			return true;
		}

		/// <summary>Inverts post-SD strict isolation clamp vs screen mask (same as Paint tab / Settings). Persists in PlayerPrefs.</summary>
		public bool SetSdStrictIsolationFlip(bool on) {
			PaintTab_StrictIsolationBrushOptions.SetFlipInvertIsolationMask(on);
			return true;
		}

		/// <summary>WebUI <c>inpainting_mask_invert</c>: when true, SD inpaints outside the brush mask (see Settings).</summary>
		public bool SetSdInpaintingMaskInvert(bool on) {
			if (Settings_MGR.instance == null) return false;
			Settings_MGR.instance?.set_sd_inpaintingMaskInvert_from_api(on);
			return true;
		}

		public bool SetSdDenoisingStrength(float value) {
			if (!IsValidFloat(value)) return false;
			var sd = SD_WorkflowOptionsRibbon_UI.instance;
			return sd != null && sd.TrySetDenoisingStrengthFromApi(value);
		}

		public bool SetSdMaskBlurStep(float value) {
			if (!IsValidFloat(value)) return false;
			var sd = SD_WorkflowOptionsRibbon_UI.instance;
			return sd != null && sd.TrySetMaskBlurStepFromApi(value);
		}

		public bool SetSdSoftInpaint(bool on) {
			var sd = SD_WorkflowOptionsRibbon_UI.instance;
			if (sd == null) return false;
			sd.SetIsSoftInpaint_from_script(on);
			return true;
		}

		public bool SetSdTileableInpaint(bool on) {
			var sd = SD_WorkflowOptionsRibbon_UI.instance;
			if (sd == null) return false;
			sd.SetIsTileable_from_script(on);
			return true;
		}

		public bool SetSdIgnoreDepthOrNormals(bool on) {
			var sd = SD_WorkflowOptionsRibbon_UI.instance;
			if (sd == null) return false;
			sd.SetIgnoreDepthOrNormals_from_script(on);
			return true;
		}
		
		// ============================================
		// CONTROLNET OPERATIONS
		// ============================================
		
		/// <summary>
		/// Get number of ControlNet units
		/// </summary>
		public int GetControlNetUnitCount() {
			if (!_isInitialized) return 0;
			
			var ctrlNets = SD_ControlNetsList_UI.instance;
			if (ctrlNets == null) return 0;
			
			return ctrlNets.numTotalUnitsExisting();
		}
		
		/// <summary>
		/// Get number of active ControlNet units
		/// </summary>
		public int GetActiveControlNetUnitCount() {
			if (!_isInitialized) return 0;
			
			var ctrlNets = SD_ControlNetsList_UI.instance;
			if (ctrlNets == null) return 0;
			
			return ctrlNets.numActiveUnits();
		}
		
		/// <summary>
		/// Get ControlNet unit by index
		/// </summary>
		private ControlNetUnit_UI GetControlNetUnit(int unitIndex) {
			if (!_isInitialized) return null;
			
			var ctrlNets = SD_ControlNetsList_UI.instance;
			if (ctrlNets == null) return null;
			
			return ctrlNets.GetUnit(unitIndex);
		}
		
		/// <summary>
		/// Set ControlNet unit enabled state
		/// </summary>
		public bool SetControlNetUnitEnabled(int unitIndex, bool enabled) {
			var unit = GetControlNetUnit(unitIndex);
			if (unit == null) return false;
			
			if (unit.isActivated != enabled) {
				unit.ToggleSection();
			}
			return true;
		}
		
		/// <summary>
		/// Get ControlNet unit enabled state
		/// </summary>
		public bool? GetControlNetUnitEnabled(int unitIndex) {
			var unit = GetControlNetUnit(unitIndex);
			if (unit == null) return null;
			
			return unit.isActivated;
		}
		
		/// <summary>
		/// Set ControlNet unit weight
		/// </summary>
		public bool SetControlNetUnitWeight(int unitIndex, float weight) {
			var unit = GetControlNetUnit(unitIndex);
			if (unit == null) return false;
			
			if (!IsValidFloat(weight)) return false;
			weight = Mathf.Clamp(weight, 0f, 2f);
			
			unit.SetControlWeight(weight);
			return true;
		}
		
		/// <summary>
		/// Get ControlNet unit weight
		/// </summary>
		public float? GetControlNetUnitWeight(int unitIndex) {
			var unit = GetControlNetUnit(unitIndex);
			if (unit == null) return null;
			
			return unit.GetControlWeight();
		}
		
		/// <summary>
		/// Get ControlNet unit model name
		/// </summary>
		public string GetControlNetUnitModel(int unitIndex) {
			var unit = GetControlNetUnit(unitIndex);
			if (unit == null) return null;
			
			return unit.currModelName();
		}

		public string GetControlNetWhatToSend(int unitIndex) {
			var unit = GetControlNetUnit(unitIndex);
			if (unit == null) return null;
			return unit._whatImageToSend.ToString();
		}

		/// <summary>
		/// Point a ControlNet unit at Depth, ContentCam, Cryptomatte, and so on.
		/// Cryptomatte is a Comfy C=6/EXR tap on any slot. CustomFile does not open a picker.
		/// </summary>
		public bool SetControlNetWhatToSend(int unitIndex, string what) {
			return SetControlNetWhatToSend(unitIndex, what, out _);
		}

		public bool SetControlNetWhatToSend(int unitIndex, string what, out string error) {
			error = null;
			var unit = GetControlNetUnit(unitIndex);
			if (unit == null) {
				error = "unit_index out of range";
				return false;
			}
			if (string.IsNullOrWhiteSpace(what)) {
				error = "what_to_send is empty";
				return false;
			}
			if (!Enum.TryParse(typeof(WhatImageToSend_CTRLNET), what.Trim(), true, out object parsed) || parsed == null) {
				error = "what_to_send must be None|Depth|Normals|VertexColors|ContentCam|CustomFile|Cryptomatte";
				return false;
			}
			if (!unit.TrySetWhatImageToSend((WhatImageToSend_CTRLNET)parsed, allowOpenFileDialog: false)) {
				error = "Failed to set what_to_send=" + what.Trim();
				return false;
			}
			return true;
		}
		
		// ============================================
		// BACKGROUND/SKYBOX OPERATIONS
		// ============================================
		
		/// <summary>
		/// Set skybox gradient color (top or bottom)
		/// </summary>
		public bool SetSkyboxColor(bool isTop, float r, float g, float b, float a) {
			if (!_isInitialized) return false;
			
			var skybox = SkyboxBackground_MGR.instance;
			if (skybox == null) return false;
			
			if (!IsValidFloat(r) || !IsValidFloat(g) || !IsValidFloat(b) || !IsValidFloat(a)) {
				return false;
			}
			
			r = Mathf.Clamp01(r);
			g = Mathf.Clamp01(g);
			b = Mathf.Clamp01(b);
			a = Mathf.Clamp01(a);
			
			skybox.SetTopOrBottomColor(isTop, new Color(r, g, b, a));
			return true;
		}
		
		/// <summary>
		/// Check if skybox gradient is clear (no gradient colors)
		/// </summary>
		public bool IsSkyboxGradientClear() {
			if (!_isInitialized) return false;
			
			var skybox = SkyboxBackground_MGR.instance;
			if (skybox == null) return false;
			
			return skybox.isGradientColorClear;
		}
		
		/// <summary>
		/// Get skybox top gradient color
		/// </summary>
		public Color? GetSkyboxTopColor() {
			if (!_isInitialized) return null;
			
			var skybox = SkyboxBackground_MGR.instance;
			if (skybox == null) return null;
			
			return skybox.GetTopColor();
		}
		
		/// <summary>
		/// Get skybox bottom gradient color
		/// </summary>
		public Color? GetSkyboxBottomColor() {
			if (!_isInitialized) return null;
			
			var skybox = SkyboxBackground_MGR.instance;
			if (skybox == null) return null;
			
			return skybox.GetBottomColor();
		}
		
		// ============================================
		// PROJECT MANAGEMENT OPERATIONS
		// ============================================
		
		/// <summary>
		/// Save project (shows file dialog)
		/// Note: This is async - returns immediately, actual save happens in background
		/// </summary>
		public bool SaveProject(string filepath = null) {
			if (!_isInitialized) return false;
			
			var saveMGR = Save_MGR.instance;
			if (saveMGR == null) return false;
			
			// Check if already saving/loading (including save dialog open — _isSaving is false until path chosen).
			if (saveMGR._isSaving || saveMGR._isLoading) return false;
			if (saveMGR.SaveLoadHelper != null && saveMGR.SaveLoadHelper.IsProjectSaveInFlight) return false;
			
			// Check if generating (blocks save)
			if (StableDiffusion_Hub.instance != null && StableDiffusion_Hub.instance._generating) {
				return false;
			}
			if (Gen3D_API.instance != null && Gen3D_API.instance.isBusy) {
				return false;
			}
			if (ModelsHandler_3D.instance != null && ModelsHandler_3D.instance._isImportingModel) {
				return false;
			}
			
			// Null/empty filepath keeps the file dialog; HTTP/RPC may pass an explicit path.
			saveMGR.DoSaveProject(filepath);
			// DoSaveProject may early-return without arming — only report success when the helper is in flight.
			return saveMGR.SaveLoadHelper != null && saveMGR.SaveLoadHelper.IsProjectSaveInFlight;
		}
		
		/// <summary>
		/// Load project. Null/empty <paramref name="filepath"/> shows the file dialog; otherwise loads that .spz.
		/// Note: This is async - returns immediately, actual load happens in background
		/// </summary>
		public bool LoadProject(string filepath = null) {
			if (!_isInitialized) return false;
			
			var saveMGR = Save_MGR.instance;
			if (saveMGR == null) return false;
			
			// Check if already saving/loading
			if (saveMGR._isSaving || saveMGR._isLoading) return false;
			if (saveMGR.SaveLoadHelper != null && saveMGR.SaveLoadHelper.IsProjectSaveInFlight) return false;
			
			// Check if generating (blocks load)
			if (StableDiffusion_Hub.instance != null && StableDiffusion_Hub.instance._generating) {
				return false;
			}
			if (Gen3D_API.instance != null && Gen3D_API.instance.isBusy) {
				return false;
			}
			if (ModelsHandler_3D.instance != null && ModelsHandler_3D.instance._isImportingModel) {
				return false;
			}
			
			saveMGR.DoLoadProject(filepath);
			// DoLoadProject may early-return before arming _isLoading — do not claim success then.
			return saveMGR._isLoading;
		}
		
		/// <summary>
		/// Get current project filepath (if saved)
		/// </summary>
		public string GetProjectPath() {
			if (!_isInitialized) return null;
			
			var saveMGR = Save_MGR.instance;
			if (saveMGR == null) return null;
			
			var helper = saveMGR.GetComponent<ProjectSaveLoad_Helper>();
			if (helper == null) return null;
			
			string path = helper.GetLastSaveFilepath();
			return string.IsNullOrEmpty(path) ? null : path;
		}
		
		/// <summary>
		/// Data directory for a saved project: folder containing the .spz + <c>ProjectName_Data</c> — or null if not saved.
		/// Does not require <see cref="_isInitialized"/>; uses <see cref="Save_MGR"/> / <see cref="ProjectSaveLoad_Helper"/> only.
		/// </summary>
		static string GetSavedProjectDataDirIfAny() {
			var saveMGR = Save_MGR.instance;
			if (saveMGR == null) {
				return null;
			}
			var helper = saveMGR.GetComponent<ProjectSaveLoad_Helper>();
			if (helper == null) {
				return null;
			}
			string projectPath = helper.GetLastSaveFilepath();
			if (string.IsNullOrEmpty(projectPath)) {
				return null;
			}
			string projectDir = System.IO.Path.GetDirectoryName(projectPath);
			if (string.IsNullOrEmpty(projectDir)) {
				return null;
			}
			return System.IO.Path.Combine(
				projectDir,
				System.IO.Path.GetFileNameWithoutExtension(projectPath) + "_Data"
			);
		}

		/// <summary>
		/// Get project data directory (if project is saved)
		/// </summary>
		public string GetProjectDataDir() {
			if (!_isInitialized) {
				return null;
			}
			return GetSavedProjectDataDirIfAny();
		}

		const string SessionDataDirSubfolder = "StableProjectorzGO_session";

		/// <summary>True when there is no on-disk .spz path, so <see cref="GetProjectDataDirOrSession"/> uses the session exchange folder — independent of <see cref="_isInitialized"/>.</summary>
		public bool IsSpzGoSessionDataDir() {
			return string.IsNullOrEmpty(GetSavedProjectDataDirIfAny());
		}

		/// <summary>
		/// <see cref="GetProjectDataDir"/> when a .spz is saved, otherwise a persistent session folder
		/// so HTTP/Blender SPZ GO (exchange FBX) works without a saved file — similar to a temp work directory.
		/// Works before the FastPath coroutine flips <see cref="_isInitialized"/>, as long as <see cref="Save_MGR"/> exists.
		/// </summary>
		public string GetProjectDataDirOrSession() {
			string saved = GetSavedProjectDataDirIfAny();
			if (!string.IsNullOrEmpty(saved)) {
				return saved;
			}
			// Unsaved: session is valid even before the FastPath init coroutine (_isInitialized), so early HTTP/Blender works.
			try {
				string root = System.IO.Path.Combine(Application.persistentDataPath, SessionDataDirSubfolder);
				System.IO.Directory.CreateDirectory(root);
				return root;
			} catch (System.Exception) {
				return null;
			}
		}

		/// <summary>
		/// Delete the SPZ GO session root under <see cref="Application.persistentDataPath"/> on exit so
		/// unsaved-session FBX/texture exchange files do not accumulate. When a .spz is saved, the real
		/// <c>_Data</c> path is used instead, so this folder is only the temporary SPZ GO bridge.
		/// </summary>
		/// <remarks>
		/// <b>Player only:</b> In the Unity Editor, stopping Play Mode calls <see cref="Addon_MGR"/>'s
		/// <c>OnDestroy</c> → <see cref="Addon_MGR.ShutdownAddonApiBeforeQuit"/> — the same as a real
		/// application exit. Skipping here avoids deleting the exchange as soon as you leave Play
		/// (e.g. Blender can still be using <c>from_spz.fbx</c> under the same session path).
		/// Closing the whole Editor is not forced-cleaned here; delete under LocalLow if needed.
		/// </remarks>
		public static void TryDeleteSpzGoSessionFolderOnQuit() {
			if (Application.isEditor) {
				return;
			}
			// Quit path: never block the Unity main thread on disk I/O. A large exchange folder (meshes/textures)
			// can take seconds to delete, and Windows marks the window "Not Responding" while the main thread is stalled.
			// Fire-and-forget on a background thread; the force-exit watchdog bounds the process lifetime.
			string root;
			try {
				root = System.IO.Path.Combine(Application.persistentDataPath, SessionDataDirSubfolder);
			} catch (System.Exception ex) {
				UnityEngine.Debug.LogWarning("[FastPath_API] SPZ GO session folder cleanup: " + ex.Message);
				return;
			}
			var cleaner = new System.Threading.Thread(() => {
				try {
					if (System.IO.Directory.Exists(root)) {
						System.IO.Directory.Delete(root, true);
					}
				} catch (System.Exception ex) {
					UnityEngine.Debug.LogWarning("[FastPath_API] SPZ GO session folder cleanup: " + ex.Message);
				}
			}) { IsBackground = true, Name = "SPZ_GoSessionCleanup" };
			cleaner.Start();
		}
		
		/// <summary>
		/// Get project version string
		/// </summary>
		public string GetProjectVersion() {
			if (!_isInitialized) return null;
			
			// Get version from CheckForUpdates_MGR
			return CheckForUpdates_MGR.CURRENT_VERSION_HERE;
		}
		
		/// <summary>
		/// Check if project is currently being saved or loaded
		/// </summary>
		public bool IsProjectOperationInProgress() {
			if (!_isInitialized) return false;

			var saveMGR = Save_MGR.instance;
			if (saveMGR != null) {
				if (saveMGR._isSaving || saveMGR._isLoading) return true;
				if (saveMGR.SaveLoadHelper != null && saveMGR.SaveLoadHelper.IsProjectSaveInFlight) return true;
			}
			var mh = ModelsHandler_3D.instance;
			if (mh != null && mh._isImportingModel) return true;
			return false;
		}
		
		// ============================================
		// PROJECTION CAMERA OPERATIONS
		// ============================================
		
		/// <summary>
		/// Get projection camera rotation
		/// </summary>
		public Quaternion? GetProjectionCameraRotation(int cameraIndex) {
			if (!_isInitialized) return null;
			
			var projMGR = ProjectorCameras_MGR.instance;
			if (projMGR == null) return null;
			
			var projCam = projMGR.ix_toProjCam(cameraIndex);
			if (projCam == null) return null;
			
			return projCam.transform.rotation;
		}
		
		/// <summary>
		/// Set projection camera position
		/// </summary>
		public bool SetProjectionCameraPosition(int cameraIndex, float x, float y, float z) {
			if (!_isInitialized) return false;
			
			var projMGR = ProjectorCameras_MGR.instance;
			if (projMGR == null) return false;
			
			var projCam = projMGR.ix_toProjCam(cameraIndex);
			if (projCam == null) return false;
			
			if (!IsValidFloat(x) || !IsValidFloat(y) || !IsValidFloat(z)) {
				return false;
			}
			
			x = Mathf.Clamp(x, -1000f, 1000f);
			y = Mathf.Clamp(y, -1000f, 1000f);
			z = Mathf.Clamp(z, -1000f, 1000f);
			
			projCam.transform.position = new Vector3(x, y, z);
			return true;
		}
		
		/// <summary>
		/// Set projection camera rotation
		/// </summary>
		public bool SetProjectionCameraRotation(int cameraIndex, float x, float y, float z, float w) {
			if (!_isInitialized) return false;
			
			var projMGR = ProjectorCameras_MGR.instance;
			if (projMGR == null) return false;
			
			var projCam = projMGR.ix_toProjCam(cameraIndex);
			if (projCam == null) return false;
			
			if (!IsValidFloat(x) || !IsValidFloat(y) || !IsValidFloat(z) || !IsValidFloat(w)) {
				return false;
			}
			
			var quat = new Quaternion(x, y, z, w);
			// Check if quaternion is approximately zero
			if (Mathf.Abs(quat.x) < 0.01f && Mathf.Abs(quat.y) < 0.01f && Mathf.Abs(quat.z) < 0.01f && Mathf.Abs(quat.w) < 0.01f) {
				return false;
			}
			quat.Normalize();
			
			projCam.transform.rotation = quat;
			return true;
		}

		// ============================================
		// ADD-ON DISCOVERY / CONTEXT (single-call snapshot for external tools)
		// ============================================

		/// <summary>
		/// One JSON object with scene, pipeline, project, brush, paint layers, and SD workflow snapshot
		/// (same data as separate spz.cmd.* calls; for add-on ergonomics).
		/// </summary>
		public void PopulateAddonContext(JObject root) {
			root["success"] = _isInitialized;
			root["fast_path_ready"] = _isInitialized;
			root["viewport_camera_count"] = GetCameraCount();
			root["total_mesh_count"] = GetTotalMeshCount();
			root["selected_mesh_count"] = GetSelectedMeshCount();
			root["selected_mesh_ids"] = JArray.FromObject(GetSelectedMeshIDs());
			string wmStr = GetWorkflowMode();
			root["workflow_mode"] = wmStr != null ? wmStr : (JToken)JValue.CreateNull();
			root["sd_connected"] = Connection_MGR.is_sd_connected;
			root["sd_generating"] = IsGenerating();
			root["is_3d_connected"] = Is3DConnected();
			root["is_3d_generation_ready"] = Is3DGenerationReady();
			root["is_3d_generation_in_progress"] = Is3DGenerationInProgress();
			root["projection_camera_count"] = GetProjectionCameraCount();
			root["project_operation_in_progress"] = IsProjectOperationInProgress();
			string pp = GetProjectPath();
			root["project_path"] = pp != null ? pp : (JToken)JValue.CreateNull();
			string dd = GetProjectDataDirOrSession();
			root["project_data_dir"] = dd != null ? dd : (JToken)JValue.CreateNull();
			root["project_data_dir_is_session"] = IsSpzGoSessionDataDir();
			string ver = GetProjectVersion();
			root["spz_release_version"] = ver != null ? ver : (JToken)JValue.CreateNull();

			var brush = new JObject();
			PopulateBrushSettings(brush);
			root["brush"] = brush;

			var paint = new JObject();
			PopulatePaintLayers(paint);
			root["paint_layers"] = paint;

			var sdw = new JObject();
			PopulateSdWorkflowOptions(sdw);
			root["sd_workflow"] = sdw;
		}

		// ============================================
		// BRUSH + PAINT LAYERS (viewport / inpaint stack)
		// ============================================

		/// <summary> Fill <paramref name="result"/> with current brush + stamp index (for spz.cmd.get_brush_settings). </summary>
		public void PopulateBrushSettings(JObject result) {
			result["success"] = true;
			result["size01"] = BrushRibbon_UI_Size.GetBrushSize01();
			result["spacing01"] = BrushRibbon_UI_Size.GetBrushSpacing01();
			result["angle_deg"] = BrushRibbon_UI_Size.GetBrushAngleDeg();
			result["roundness01"] = BrushRibbon_UI_Size.GetBrushRoundness01();
			result["opacity01"] = BrushRibbon_UI.instance != null ? BrushRibbon_UI.instance.brushOpacity01 : 1f;
			result["symmetry_x"] = BrushRibbon_UI_Size.GetPaintSymmetryXOn();
			result["tip_follows_stroke"] = BrushRibbon_UI_Size.GetBrushTipFollowsStroke();
			var sz = BrushRibbon_UI_Size.instance;
			result["scatter_mode"] = sz != null ? (int)sz.scatterMode : 0;
			int idx = 0, cnt = 0;
			string bname = "";
			if (BrushAlphas_MGR.instance != null) {
				cnt = BrushAlphas_MGR.instance.AllEntries.Count;
				idx = BrushAlphas_MGR.instance.CurrentIndex;
				if (cnt > 0 && idx >= 0 && idx < cnt) {
					var ent = BrushAlphas_MGR.instance.AllEntries[idx];
					bname = string.IsNullOrEmpty(ent.name) ? "" : ent.name;
				}
			}
			result["brush_index"] = idx;
			result["brush_count"] = cnt;
			result["brush_name"] = bname;

			var sdOpt = SD_WorkflowOptionsRibbon_UI.instance;
			if (sdOpt != null) {
				result["brush_tool_mode"] = (int)sdOpt.brushToolMode;
				result["is_positive"] = sdOpt.isPositive;
				result["is_smudge"] = sdOpt.isSmudge;
				var bc = sdOpt.brushColor;
				result["brush_color"] = new JObject { ["r"] = bc.r, ["g"] = bc.g, ["b"] = bc.b, ["a"] = bc.a };
				result["depth_limit_slider01"] = sdOpt.GetBrushDepthLimitSlider01();
			}
			var wfRib = WorkflowRibbon_UI.instance;
			if (wfRib != null)
				result["workflow_mode"] = wfRib.currentMode().ToString();
		}

		/// <summary> Fill layer list summary for spz.cmd.get_paint_layers. </summary>
		public void PopulatePaintLayers(JObject result) {
			var stack = PaintLayerStack_MGR.instance;
			if (stack == null) {
				result["success"] = false;
				result["error"] = "PaintLayerStack_MGR not available";
				return;
			}
			result["success"] = true;
			result["active_index"] = stack.ActiveLayerIndex;
			var arr = new JArray();
			for (int i = 0; i < stack.Layers.Count; i++) {
				var L = stack.Layers[i];
				if (L == null) continue;
				arr.Add(new JObject {
					["index"] = i,
					["name"] = L.Name ?? "",
					["visible"] = L.Visible,
					["opacity"] = L.Opacity,
				});
			}
			result["layers"] = arr;
		}

		public bool SetBrushSize01(float size01) {
			if (!IsValidFloat(size01) || size01 < 0f || size01 > 1f) return false;
			if (BrushRibbon_UI.instance != null) {
				BrushRibbon_UI.instance?.SetBrushSize(size01);
				ValuePaintProposalApplier.NotifyUserSizeChanged(size01);
				return true;
			}
			if (BrushRibbon_UI_Size.instance != null) {
				BrushRibbon_UI_Size.instance?.SetBrushSize(size01);
				ValuePaintProposalApplier.NotifyUserSizeChanged(size01);
				return true;
			}
			return false;
		}

		public bool SetBrushSpacing01(float spacing01) {
			if (!IsValidFloat(spacing01) || spacing01 < 0f || spacing01 > 1f) return false;
			if (BrushRibbon_UI.instance != null) {
				BrushRibbon_UI.instance?.SetBrushSpacing(spacing01);
				return true;
			}
			if (BrushRibbon_UI_Size.instance != null) {
				BrushRibbon_UI_Size.instance?.SetBrushSpacing(spacing01);
				return true;
			}
			return false;
		}

		public bool SetBrushAngleDeg(float deg) {
			if (!IsValidFloat(deg)) return false;
			if (BrushRibbon_UI.instance != null) {
				BrushRibbon_UI.instance?.SetBrushAngle(deg);
				return true;
			}
			if (BrushRibbon_UI_Size.instance != null) {
				BrushRibbon_UI_Size.instance?.SetBrushAngle(deg);
				return true;
			}
			return false;
		}

		public bool SetBrushRoundness01(float r01) {
			if (!IsValidFloat(r01) || r01 < 0f || r01 > 1f) return false;
			if (BrushRibbon_UI.instance != null) {
				BrushRibbon_UI.instance?.SetBrushRoundness(r01);
				return true;
			}
			if (BrushRibbon_UI_Size.instance != null) {
				BrushRibbon_UI_Size.instance?.SetBrushRoundness(r01);
				return true;
			}
			return false;
		}

		public bool SetBrushOpacity01(float opacity01) {
			if (!IsValidFloat(opacity01) || opacity01 < 0f || opacity01 > 1f) return false;
			bool any = false;
			if (BrushRibbon_UI.instance != null) {
				BrushRibbon_UI.instance?.SetBrushOpacity01(opacity01);
				any = true;
			}
			// Smudge / SD mask paint read SD_WorkflowOptionsRibbon_UI.maskBrushOpacity — keep both in sync.
			var sdRibbon = SD_WorkflowOptionsRibbon_UI.instance;
			if (sdRibbon != null) {
				var opac = sdRibbon.GetComponentInChildren<BrushRibbon_UI_Opacity>(true);
				if (opac != null) {
					opac.SetOpacity01(opacity01);
					any = true;
				}
			}
			return any;
		}

		public bool SetBrushStampIndex(int index) {
			if (index < 0) return false;
			if (BrushAlphas_MGR.instance == null) return false;
			if (BrushAlphas_MGR.instance.AllEntries.Count == 0) return false;
			if (index >= BrushAlphas_MGR.instance.AllEntries.Count) return false;
			BrushAlphas_MGR.instance.CurrentIndex = index;
			return BrushAlphas_MGR.instance.CurrentIndex == index;
		}

		public bool SetActivePaintLayerIndex(int index) {
			var stack = PaintLayerStack_MGR.instance;
			if (stack == null) return false;
			if (index < 0 || index >= stack.Layers.Count) return false;
			stack.SetActiveLayer(index);
			return stack.ActiveLayerIndex == index;
		}

		public bool SetPaintLayerVisible(int index, bool visible) {
			var stack = PaintLayerStack_MGR.instance;
			if (stack == null) return false;
			if (index < 0 || index >= stack.Layers.Count) return false;
			stack.SetLayerVisible(index, visible);
			return true;
		}

		public bool SetPaintLayerOpacity01(int index, float opacity01) {
			if (!IsValidFloat(opacity01)) return false;
			opacity01 = Mathf.Clamp01(opacity01);
			var stack = PaintLayerStack_MGR.instance;
			if (stack == null) return false;
			if (index < 0 || index >= stack.Layers.Count) return false;
			stack.SetLayerOpacity(index, opacity01);
			return true;
		}

		public bool SetPaintLayerName(int index, string name) {
			var stack = PaintLayerStack_MGR.instance;
			if (stack == null || name == null) return false;
			if (index < 0 || index >= stack.Layers.Count) return false;
			stack.SetLayerName(index, name);
			return true;
		}

		public bool SetBrushSymmetryX(bool on) {
			if (BrushRibbon_UI_Size.instance == null) return false;
			BrushRibbon_UI_Size.instance?.SetPaintSymmetryXOn(on);
			return true;
		}

		public bool SetBrushScatterMode(int modeInt) {
			if (modeInt < 0 || modeInt > 2) return false;
			if (BrushRibbon_UI_Size.instance == null) return false;
			BrushRibbon_UI_Size.instance?.SetScatterMode((BrushScatterMode)modeInt);
			return true;
		}

		public bool SetBrushTipFollowsStroke(bool follows) {
			if (BrushRibbon_UI_Size.instance == null) return false;
			BrushRibbon_UI_Size.instance?.SetTipAngleMode(follows ? BrushTipAngleMode.FollowStroke : BrushTipAngleMode.FixedAngle);
			return true;
		}

		public bool SetWorkflowModeByName(string modeName) {
			if (string.IsNullOrEmpty(modeName) || WorkflowRibbon_UI.instance == null) return false;
			if (!Enum.TryParse<WorkflowRibbon_CurrMode>(modeName, true, out var mode)) return false;
			WorkflowRibbon_UI.instance?.Set_CurrentMode(mode, false);
			return true;
		}

		public bool SetBrushToolModeFromApi(int modeInt) {
			var sd = SD_WorkflowOptionsRibbon_UI.instance;
			if (sd == null) return false;
			return sd.TrySetBrushToolModeFromApi(modeInt);
		}

		public bool SetBrushColorFromApi(float r, float g, float b, float a) {
			if (!IsValidFloat(r) || !IsValidFloat(g) || !IsValidFloat(b) || !IsValidFloat(a)) return false;
			var sd = SD_WorkflowOptionsRibbon_UI.instance;
			if (sd == null) return false;
			return sd.SetBrushColorFromApi(r, g, b, Mathf.Clamp01(a));
		}

		public bool SetBrushDepthLimitSlider01(float slider01) {
			if (!IsValidFloat(slider01)) return false;
			var sd = SD_WorkflowOptionsRibbon_UI.instance;
			if (sd == null) return false;
			sd.SetBrushDepthLimitFromSlider01(Mathf.Clamp01(slider01));
			return true;
		}

		/// <summary> Fill brush alpha catalogue for spz.cmd.list_brushes. </summary>
		public void PopulateBrushCatalog(JObject result) {
			var mgr = BrushAlphas_MGR.instance;
			if (mgr == null) {
				result["success"] = false;
				result["error"] = "BrushAlphas_MGR not available";
				return;
			}
			result["success"] = true;
			result["current_index"] = mgr.CurrentIndex;
			var arr = new JArray();
			for (int i = 0; i < mgr.AllEntries.Count; i++) {
				var e = mgr.AllEntries[i];
				arr.Add(new JObject {
					["index"] = i,
					["name"] = e.name ?? "",
					["is_builtin"] = e.isBuiltIn,
					["group"] = e.uiGroupIndex,
				});
			}
			result["brushes"] = arr;
			result["brush_count"] = arr.Count;
		}

		public bool SetBrushStampByName(string name) {
			if (string.IsNullOrEmpty(name) || BrushAlphas_MGR.instance == null) return false;
			var entries = BrushAlphas_MGR.instance.AllEntries;
			int found = -1;
			for (int i = 0; i < entries.Count; i++) {
				if (string.Equals(entries[i].name, name, System.StringComparison.Ordinal)) {
					found = i;
					break;
				}
			}
			if (found < 0) {
				for (int i = 0; i < entries.Count; i++) {
					if (string.Equals(entries[i].name, name, System.StringComparison.OrdinalIgnoreCase)) {
						found = i;
						break;
					}
				}
			}
			if (found < 0) {
				for (int i = 0; i < entries.Count; i++) {
					string n = entries[i].name ?? "";
					if (n.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0) {
						found = i;
						break;
					}
				}
			}
			return found >= 0 && SetBrushStampIndex(found);
		}

		public bool AddPaintLayer(string name, out int index) {
			index = -1;
			var stack = PaintLayerStack_MGR.instance;
			if (stack == null) return false;
			var layer = stack.AddLayer(string.IsNullOrWhiteSpace(name) ? null : name);
			if (layer == null) return false;
			index = stack.ActiveLayerIndex;
			return index >= 0;
		}

		public bool RemovePaintLayer(int index) {
			var stack = PaintLayerStack_MGR.instance;
			if (stack == null) return false;
			if (index < 0 || index >= stack.Layers.Count) return false;
			stack.RemoveLayer(index);
			return true;
		}

		public bool MovePaintLayer(int fromIndex, int toIndex) {
			var stack = PaintLayerStack_MGR.instance;
			if (stack == null) return false;
			if (fromIndex < 0 || fromIndex >= stack.Layers.Count) return false;
			if (toIndex < 0 || toIndex >= stack.Layers.Count) return false;
			if (fromIndex == toIndex) return true;
			stack.MoveLayer(fromIndex, toIndex);
			return true;
		}

		/// <summary> Current palette swatches for spz.cmd.get_palette. </summary>
		public void PopulatePalette(JObject result) {
			var mgr = ColorPalette_MGR.instance;
			if (mgr == null) {
				result["success"] = false;
				result["error"] = "ColorPalette_MGR not available";
				return;
			}
			result["success"] = true;
			result["name"] = mgr.CurrentPaletteName ?? "";
			result["has_palette"] = mgr.HasPalette;
			var arr = new JArray();
			var colors = mgr.CurrentPalette;
			for (int i = 0; i < colors.Count; i++) {
				var c = colors[i];
				arr.Add(new JObject {
					["index"] = i,
					["r"] = c.r, ["g"] = c.g, ["b"] = c.b, ["a"] = c.a,
				});
			}
			result["swatches"] = arr;
			result["swatch_count"] = arr.Count;
		}

		/// <summary> Palette files under the user Palettes folder. </summary>
		public void PopulatePaletteFileList(JObject result) {
			result["success"] = true;
			result["folder"] = PaletteLoader.PalettesFolderPath ?? "";
			var arr = new JArray();
			var paths = ColorPalette_MGR.GetPalettePathsInFolder();
			for (int i = 0; i < paths.Count; i++) {
				string p = paths[i];
				arr.Add(new JObject {
					["path"] = p,
					["name"] = System.IO.Path.GetFileName(p),
				});
			}
			result["palettes"] = arr;
			result["count"] = arr.Count;
		}

		public bool LoadPaletteFromApi(string pathOrName) {
			if (string.IsNullOrEmpty(pathOrName) || ColorPalette_MGR.instance == null) return false;
			return ColorPalette_MGR.instance.LoadPalette(pathOrName);
		}

		public bool SetPaletteSwatchColor(int index, float r, float g, float b, float a) {
			if (!IsValidFloat(r) || !IsValidFloat(g) || !IsValidFloat(b) || !IsValidFloat(a)) return false;
			var mgr = ColorPalette_MGR.instance;
			if (mgr == null) return false;
			return mgr.SetColorAt(index, new Color(r, g, b, Mathf.Clamp01(a)));
		}

		public bool AddPaletteSwatch(float r, float g, float b, float a) {
			if (!IsValidFloat(r) || !IsValidFloat(g) || !IsValidFloat(b) || !IsValidFloat(a)) return false;
			var mgr = ColorPalette_MGR.instance;
			if (mgr == null) return false;
			mgr.EnsureDefaultPaletteIfEmpty();
			mgr.AddSwatch(new Color(r, g, b, Mathf.Clamp01(a)));
			return true;
		}

		public bool RemovePaletteSwatch(int index) {
			var mgr = ColorPalette_MGR.instance;
			if (mgr == null) return false;
			return mgr.RemoveSwatchAt(index);
		}

		public bool ApplyPaletteSwatchToBrush(int index) {
			var mgr = ColorPalette_MGR.instance;
			if (mgr == null || !mgr.HasPalette) return false;
			if (index < 0 || index >= mgr.CurrentPalette.Count) return false;
			Color c = mgr.GetColor(index);
			return SetBrushColorFromApi(c.r, c.g, c.b, c.a);
		}

		MaskPainter ResolvePainterForApi(string painterHint) {
			if (!string.IsNullOrEmpty(painterHint)) {
				if (string.Equals(painterHint, "background", System.StringComparison.OrdinalIgnoreCase)
				    || string.Equals(painterHint, "bg", System.StringComparison.OrdinalIgnoreCase))
					return Background_Painter.instance;
				if (string.Equals(painterHint, "projections", System.StringComparison.OrdinalIgnoreCase)
				    || string.Equals(painterHint, "projection", System.StringComparison.OrdinalIgnoreCase)
				    || string.Equals(painterHint, "mask", System.StringComparison.OrdinalIgnoreCase))
					return Projections_MaskPainter.instance;
				if (string.Equals(painterHint, "inpaint", System.StringComparison.OrdinalIgnoreCase)
				    || string.Equals(painterHint, "paint", System.StringComparison.OrdinalIgnoreCase)
				    || string.Equals(painterHint, "color", System.StringComparison.OrdinalIgnoreCase))
					return Inpaint_MaskPainter.instance;
			}
			var wf = WorkflowRibbon_UI.instance;
			if (wf != null) {
				if (wf.currentMode() == WorkflowRibbon_CurrMode.ProjectionsMasking)
					return Projections_MaskPainter.instance as MaskPainter;
				if (wf.isMode_using_img2img())
					return Inpaint_MaskPainter.instance as MaskPainter;
			}
			if (Inpaint_MaskPainter.instance != null) return Inpaint_MaskPainter.instance;
			if (Background_Painter.instance != null) return Background_Painter.instance;
			return Projections_MaskPainter.instance;
		}

		static bool TryParseViewportPoint(JToken tok, out Vector2 point) {
			point = default;
			if (tok == null) return false;
			if (tok is JObject jo) {
				float x = jo["x"]?.ToObject<float>() ?? jo["X"]?.ToObject<float>() ?? float.NaN;
				float y = jo["y"]?.ToObject<float>() ?? jo["Y"]?.ToObject<float>() ?? float.NaN;
				if (!IsValidFloat(x) || !IsValidFloat(y)) return false;
				point = new Vector2(x, y);
				return true;
			}
			if (tok is JArray ja && ja.Count >= 2) {
				float x = ja[0]?.ToObject<float>() ?? float.NaN;
				float y = ja[1]?.ToObject<float>() ?? float.NaN;
				if (!IsValidFloat(x) || !IsValidFloat(y)) return false;
				point = new Vector2(x, y);
				return true;
			}
			return false;
		}

		/// <summary> Paint a viewport polyline via MaskPainter.TryApiPaintStroke (spz.cmd.paint_viewport_stroke). </summary>
		public bool PaintViewportStroke(JArray pointsTok, string painterHint, out string error, out string painterUsed) {
			error = null;
			painterUsed = null;
			if (pointsTok == null || pointsTok.Count < 1) {
				error = "points array required";
				return false;
			}
			var pts = new System.Collections.Generic.List<Vector2>(pointsTok.Count);
			for (int i = 0; i < pointsTok.Count; i++) {
				if (!TryParseViewportPoint(pointsTok[i], out Vector2 p)) {
					error = "invalid point at index " + i + " (expect {x,y} or [x,y])";
					return false;
				}
				pts.Add(p);
			}
			MaskPainter painter = ResolvePainterForApi(painterHint);
			if (painter == null) {
				error = "no MaskPainter available";
				return false;
			}
			painterUsed = painter.GetType().Name;
			return painter.TryApiPaintStroke(pts, out error);
		}
	}
}
