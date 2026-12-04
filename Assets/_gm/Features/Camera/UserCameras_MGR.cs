using System.Collections.Generic;
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Experimental.Rendering;

namespace spz {

	public class UserCameras_MGR : MonoBehaviour{
	    public static UserCameras_MGR instance { get; private set; } = null;

	    [SerializeField] UserCameras_MGR_CamTextures _camTextures;
	              public UserCameras_MGR_CamTextures camTextures => _camTextures;
	    [Space(10)]
	    [SerializeField] Transform _noEditMode_enabledGO;
	    [SerializeField] Transform _editMode_disabledGO;//cameras (except the 'current') are parented here when Editing mode is on
	    [Space(10)]
	    [SerializeField] Shader _normalsShader;
	    [SerializeField] Shader _meshIds_and_depth_shader; //for rendering a view-texture, containing ids of materials. Also renders into depth buffer.
	    [SerializeField] Shader _visualizeLastDepth_shader; //for our showLastDepth_DEBUG().
	    [Space(10)]
	    [SerializeField] Material _uvPreview_bg_mat;//draws a background when previewing UV layout
	                                                //a square image with 1 pixel border. When repeated creates a grid for showing UDIM sectors.
	    [Space(10)]
	    [SerializeField] List<View_UserCamera> _viewCameras;
	    [Space(10)]
	    [SerializeField] UserCameras_UV_warp_Helper _uv_warp_helper;
	    [SerializeField] Camera_UV_NavigateHelper _uv_navigate_helper;


	    public static readonly int MAX_NUM_VIEW_CAMERAS = 6;//how many can show at the same time.
	    public View_UserCamera _curr_viewCamera { get; private set; }
	    public int ix_currentViewCam => _viewCameras.IndexOf(_curr_viewCamera);
	    /// <summary>Index of the camera that receives orbit/pan priority and drives primary view RT layering order expectations.</summary>
	    public int CurrentViewCameraIndex => ix_currentViewCam >= 0 ? ix_currentViewCam : 0;
	    public int numActiveViewCameras() => _viewCameras.Count(c => c != null && c.gameObject.activeSelf);

	    /// <summary>
	    /// Multi View Z: extra view cameras stay active for content and depth capture,
	    /// but the viewport renders only the current camera as one full frame.
	    /// </summary>
	    public static bool OrbitCaptureHidesExtraViews;

	    /// <summary>Multi View Z: after Generate, enter Blend Cams unless the add-on turns this off.</summary>
	    public static bool OrbitAutoBlendAfterGenerate = true;

	    /// <summary>A preset snap is active. Columns stay visible; Generate can still enter Blend Cams.</summary>
	    public static bool OrbitPresetArmed;

	    /// <summary>
	    /// Multi View Z: the viewport can orbit without writing the preset cameras.
	    /// Number-pad edit turns this off so that camera is the real shot.
	    /// </summary>
	    public static bool OrbitFreeLook;

	    struct OrbitPoseHold {
		    public Vector3 pos;
		    public Quaternion rot;
		    public float fov;
		    public Vector2 center;
	    }
	    static List<OrbitPoseHold> _orbitPresetHold;
	    static List<OrbitPoseHold> _orbitLiveDuringCapture;
	    static int _orbitCaptureDepth;
	    bool[] _orbitParked;

	    public void RememberOrbitPresetHold() {
		    if (_viewCameras == null) return;
		    _orbitPresetHold = new List<OrbitPoseHold>(_viewCameras.Count);
		    for (int i = 0; i < _viewCameras.Count; i++)
			    _orbitPresetHold.Add(ReadLiveOrbitPose(i));
		    OrbitFreeLook = true;
	    }

	    public void ClearOrbitPresetHold() {
		    _orbitPresetHold = null;
		    _orbitLiveDuringCapture = null;
		    _orbitCaptureDepth = 0;
		    OrbitFreeLook = false;
	    }

	    /// <summary>
	    /// After Generate, leave Multi View Z. Preset shots stay on the cameras.
	    /// No-op when the add-on never armed a preset, so a normal generate is unchanged.
	    /// </summary>
	    public void ReleaseOrbitToTraditional() {
		    if (!OrbitPresetArmed && !OrbitCaptureHidesExtraViews && !OrbitFreeLook && _orbitPresetHold == null)
			    return;
		    if (_orbitPresetHold != null && _viewCameras != null)
			    ApplyHoldToLiveCameras();
		    ClearOrbitPresetHold();
		    OrbitPresetArmed = false;
		    OrbitCaptureHidesExtraViews = false;
		    CamerasMGR_PinsZone_UI.instance?.SetOrbitPinsHidden(false);
		    SyncOrbitCaptureCameraEnabled();
	    }

	    /// <summary>Number pad: show that preset shot and let orbit/pan change it.</summary>
	    public bool BeginOrbitShotEdit(int index) {
		    if (!OrbitPresetArmed || _orbitPresetHold == null || index < 0 || index >= _orbitPresetHold.Count)
			    return TrySetCurrentViewCameraIndex(index);
		    if (OrbitFreeLook)
			    ApplyHoldToLiveCameras();
		    else
			    WriteLiveIntoHold();
		    ApplyHoldIndex(index);
		    OrbitFreeLook = false;
		    return TrySetCurrentViewCameraIndex(index);
	    }

	    /// <summary>Put the preset poses back on the cameras for Blend Cams.</summary>
	    public void SettleOrbitHoldOntoCameras() {
		    if (_orbitPresetHold == null || _viewCameras == null) return;
		    ApplyHoldToLiveCameras();
		    OrbitFreeLook = false;
	    }

	    /// <summary>Leave shot edit. Further orbit does not change the preset cameras.</summary>
	    public void BeginOrbitFreeLook() {
		    if (!OrbitPresetArmed || _orbitPresetHold == null) return;
		    if (!OrbitFreeLook)
			    WriteLiveIntoHold();
		    OrbitFreeLook = true;
	    }

	    public void ApplyHoldForCapture() {
		    // Free look moves only the camera on screen. Content, depth, and normals
		    // still need every preset shot, so put those poses back for the capture.
		    if (!OrbitFreeLook || _orbitPresetHold == null || _viewCameras == null) return;
		    if (_orbitCaptureDepth == 0) {
			    _orbitLiveDuringCapture = new List<OrbitPoseHold>(_viewCameras.Count);
			    for (int i = 0; i < _viewCameras.Count; i++)
				    _orbitLiveDuringCapture.Add(ReadLiveOrbitPose(i));
			    ApplyHoldToLiveCameras();
			    RefreshTightPlanesAfterPose();
		    }
		    _orbitCaptureDepth++;
	    }

	    public void RestoreLiveAfterCapture() {
		    if (_orbitCaptureDepth <= 0) return;
		    _orbitCaptureDepth--;
		    if (_orbitCaptureDepth > 0 || _orbitLiveDuringCapture == null || _viewCameras == null) return;
		    for (int i = 0; i < _viewCameras.Count && i < _orbitLiveDuringCapture.Count; i++)
			    WriteOrbitPose(i, _orbitLiveDuringCapture[i]);
		    _orbitLiveDuringCapture = null;
		    RefreshTightPlanesAfterPose();
	    }

	    /// <summary>
	    /// Contrast depth uses <c>tightNearPlane</c>, which was measured on the live camera.
	    /// After a free-look zoom that plane is the zoomed distance. Recompute it once the
	    /// preset poses are on the cameras, and again after the free-look pose returns.
	    /// </summary>
	    void RefreshTightPlanesAfterPose() {
		    if (_viewCameras == null) return;
		    for (int i = 0; i < _viewCameras.Count; i++) {
			    var vc = _viewCameras[i];
			    if (vc == null) continue;
			    vc.OnUpdateParams();
			    if (vc.depthCam != null) vc.depthCam.OnUpdateParams();
			    if (vc.contentCam != null) vc.contentCam.OnUpdateParams();
		    }
	    }

	    OrbitPoseHold ReadLiveOrbitPose(int i) {
		    var vc = _viewCameras[i];
		    var pose = new OrbitPoseHold();
		    if (vc == null) return pose;
		    pose.pos = vc.transform.position;
		    pose.rot = vc.transform.rotation;
		    pose.fov = vc.fovMgr != null ? vc.fovMgr._trueCameraFov : 60f;
		    pose.center = vc._projectionMat_center;
		    return pose;
	    }

	    void WriteOrbitPose(int i, OrbitPoseHold pose) {
		    var vc = _viewCameras[i];
		    if (vc == null) return;
		    vc.transform.SetPositionAndRotation(pose.pos, pose.rot);
		    if (vc.fovMgr != null)
			    vc.fovMgr.SetFieldOfView(pose.fov, compensateByDistanceOffset: false);
		    vc.Set_ProjMat_center(pose.center);
	    }

	    void ApplyHoldToLiveCameras() {
		    for (int i = 0; i < _viewCameras.Count && i < _orbitPresetHold.Count; i++)
			    WriteOrbitPose(i, _orbitPresetHold[i]);
	    }

	    void ApplyHoldIndex(int index) {
		    if (index < 0 || index >= _orbitPresetHold.Count) return;
		    WriteOrbitPose(index, _orbitPresetHold[index]);
	    }

	    void WriteLiveIntoHold() {
		    for (int i = 0; i < _viewCameras.Count && i < _orbitPresetHold.Count; i++)
			    _orbitPresetHold[i] = ReadLiveOrbitPose(i);
	    }

	    /// <summary>
	    /// Families that read mesh depth at the Stable Diffusion width and height.
	    /// The capture uses each camera's perspective-center pin, the same value the
	    /// projector stores, so the result lands on the mesh. SDXL already worked
	    /// that way. Forcing 0.5 on Krea / Flux / Anima / Klein slid the image off.
	    /// </summary>
	    public static bool CheckpointWantsIndependentSdDepth(string checkpointName){
		    return SD_OptionsPacket.CheckpointLooksInstantXControlNetHost(checkpointName)
		        || SD_OptionsPacket.CheckpointLooksFlux2Dev(checkpointName)
		        || SD_OptionsPacket.CheckpointLooksAnima(checkpointName)
		        || SD_OptionsPacket.CheckpointNeedsKleinModules(checkpointName)
		        || SD_OptionsPacket.CheckpointLooksKrea2(checkpointName);
	    }

	    /// <summary>
	    /// Editor view cameras auto-render when enabled. While the orbit is quiet, only the
	    /// current camera stays enabled so the other angles do not draw columns on screen.
	    /// </summary>
	    public void SyncOrbitCaptureCameraEnabled() {
		    for (int i = 0; i < _viewCameras.Count; i++) {
			    var vc = _viewCameras[i];
			    if (vc == null || vc.myCamera == null) { continue; }
			    bool show = !OrbitCaptureHidesExtraViews || vc == _curr_viewCamera;
#if UNITY_EDITOR
			    vc.myCamera.enabled = show && vc.gameObject.activeInHierarchy;
#else
			    vc.myCamera.enabled = false;
#endif
		    }
		    ParkHiddenOrbitCamerasLikeEditMode();
	    }

	    /// <summary>
	    /// Multi View Z leaves enabled cameras on the live root so content and depth
	    /// still composite every preset shot. The viewport skips the extras.
	    /// Blend Cams still parks under the disabled root; this only releases an orbit park.
	    /// </summary>
	    void ParkHiddenOrbitCamerasLikeEditMode() {
		    if (_viewCameras == null || _editMode_disabledGO == null || _noEditMode_enabledGO == null) return;
		    if (CryptomatteCapture.IsHoldingViewCameras || CryptomatteCapture.IsArmed) return;
		    if (_orbitParked == null || _orbitParked.Length != _viewCameras.Count)
			    _orbitParked = new bool[_viewCameras.Count];
		    for (int i = 0; i < _viewCameras.Count; i++) {
			    var vc = _viewCameras[i];
			    if (vc == null) continue;
			    bool release = _orbitParked[i]
			        || (OrbitCaptureHidesExtraViews
			            && vc.gameObject.activeSelf
			            && vc.transform.parent == _editMode_disabledGO);
			    if (!release) continue;
			    if (vc.transform.parent == _editMode_disabledGO)
				    vc.transform.SetParent(_noEditMode_enabledGO, worldPositionStays: true);
			    _orbitParked[i] = false;
		    }
	    }

	    /// <summary>Drop orbit's edit-mode park marks without moving cameras something else just parented.</summary>
	    public void ForgetOrbitParkMarks() {
		    if (_orbitParked == null) return;
		    for (int i = 0; i < _orbitParked.Length; i++)
			    _orbitParked[i] = false;
	    }
	    public int ix_specificViewCam(View_UserCamera cam) => _viewCameras.IndexOf(cam);
	    
	    // For add-on system: get camera by index
	    public View_UserCamera GetViewCamera(int index) {
	        if (index < 0 || index >= _viewCameras.Count) return null;
	        return _viewCameras[index];
	    }
	    
	    public int GetViewCameraCount() => _viewCameras.Count;

	    /// <summary>UV preview warp in [0,1]; when &gt; 0 the view pipeline uses single composite.</summary>
	    public float UvWarpIntoUv01 => _uv_warp_helper != null ? _uv_warp_helper.warp_into_uv01 : 0f;

	    public Vector4 GetInspectUvNavigate() =>
		    _uv_navigate_helper != null ? _uv_navigate_helper.vec4_InspectUV_Navigate : new Vector4(0f, 0f, 1f, 1f);

	    public static Action<int,bool> _Act_OnTogledViewCamera { get; set; } = null;//ix, isOn.
	    public static Action<int> _Act_OnViewCamera_BecameCurrent { get; set; }
	    public static Action<GenData2D> _Act_OnRestoreCameraPlacements { get; set; } = null;
	    public static Action<float> _Act_OnFovChanged { get; set; } = null;
	    public static Action<bool> _Act_WillRender_viewCamDepth_ids { get; set; } = null;//Allows certain decoration elements to hide. true:began, false:done.


	    Vector3 _selectedObj_center_beforeEditMode;
	    List<CameraPovInfo> _camPovInfos_beforeEditingMode = new List<CameraPovInfo>();

	    Material _normals_mat;
	    Material _uv_preview_bg_mat_cpy;

	    //passing ix=-1 will toggle any first camera that's not equal to 'isOn'.
	    public void ToggleViewCamera(int ix, bool isOn, bool doCallback=true){
	        if (_viewCameras == null) return;
	        if (ix == -1){//from 0 onwards:
	            ix = _viewCameras.FindIndex(vc => vc != null && vc.gameObject.activeSelf != isOn);
	        }
	        if (ix < 0 || ix >= _viewCameras.Count || _viewCameras[ix] == null) {
		        return;
	        }
	        if(_viewCameras[ix].gameObject.activeSelf==isOn){ return; }
	        _viewCameras[ix].gameObject.SetActive(isOn);//entire gameObject, which also affects its move/focus components.
	        if(!isOn  &&  _viewCameras[ix] == _curr_viewCamera){
	            int next = _viewCameras.FindIndex(c => c != null && c.gameObject.activeInHierarchy);
	            if (next >= 0) {
		            SetCurrViewCamera(next);
	            } else {
		            _curr_viewCamera = null;
	            }
	        }
	        if(doCallback){ _Act_OnTogledViewCamera?.Invoke(ix,isOn); }
	    }

	    public void DisableAll_but_CurrViewCam(bool doCallbacks=true){
		    if (_viewCameras == null) return;
		    int skipIx = ix_currentViewCam;
		    if (skipIx < 0) {
			    skipIx = _viewCameras.FindIndex(c => c != null && c.gameObject.activeInHierarchy);
		    }
	        for (int i = 0; i < _viewCameras.Count; ++i) {
	            if (i == skipIx) { continue; }
	            ToggleViewCamera(i, false, doCallbacks);
	        }
	    }

	    public void EnableExactly_N_ViewCameras(int num){
	        TryEnableExactlyActiveViewCameras(num);
	    }

	    /// <summary>
	    /// Enable the first <paramref name="num"/> view cameras (indices <c>0 .. num-1</c>), disable the rest.
	    /// Caps at installed camera count. Ensures the current camera stays active when possible.
	    /// </summary>
	    public bool TryEnableExactlyActiveViewCameras(int num) {
		    if (num < 0) {
			    return false;
		    }
		    int cap = Mathf.Min(num, _viewCameras.Count);
		    for (int i = 0; i < _viewCameras.Count; i++) {
			    ToggleViewCamera(i, i < cap);
		    }
		    if (_curr_viewCamera == null || !_curr_viewCamera.gameObject.activeInHierarchy) {
			    int first = _viewCameras.FindIndex(c => c != null && c.gameObject.activeInHierarchy);
			    if (first >= 0) {
				    SetCurrViewCamera(first);
			    }
		    }
		    return true;
	    }

	    /// <summary>Enable only one view camera slot; disables all others and sets it current.</summary>
	    public bool TryIsolateViewCamera(int index) {
		    if (index < 0 || index >= _viewCameras.Count || _viewCameras[index] == null) {
			    return false;
		    }
		    for (int i = 0; i < _viewCameras.Count; i++) {
			    ToggleViewCamera(i, i == index);
		    }
		    SetCurrViewCamera(index);
		    return true;
	    }

	    /// <summary>Turn a single view camera on or off (add-on / automation). Bounds-checked.</summary>
	    public bool TrySetViewCameraActive(int index, bool active) {
		    if (index < 0 || index >= _viewCameras.Count || _viewCameras[index] == null) {
			    return false;
		    }
		    ToggleViewCamera(index, active);
		    return true;
	    }

	    /// <summary>
	    /// Blend Cams: show one POV on the live camera and park the others under the edit-mode parent.
	    /// Does not change the camera-count slider.
	    /// </summary>
	    public bool PresentEditModeCamera(int index) {
		    if (_editMode_disabledGO == null || _noEditMode_enabledGO == null) { return false; }
		    if (index < 0 || index >= _viewCameras.Count) { return false; }
		    var cam = _viewCameras[index];
		    if (cam == null) { return false; }
		    for (int i = 0; i < _viewCameras.Count; i++) {
			    var vc = _viewCameras[i];
			    if (vc == null) { continue; }
			    bool show = i == index;
			    if (vc.gameObject.activeSelf != show)
				    ToggleViewCamera(i, show, doCallback: false);
			    Transform parent = show ? _noEditMode_enabledGO : _editMode_disabledGO;
			    if (vc.transform.parent != parent)
				    vc.transform.SetParent(parent, worldPositionStays: true);
		    }
		    _navLockedCameraIx = -1;
		    _navLockOwner = null;
		    if (ix_currentViewCam != index)
			    SetCurrViewCamera(index);
		    else
			    _curr_viewCamera = cam;
		    if (OrbitCaptureHidesExtraViews) {
			    OrbitCaptureHidesExtraViews = false;
			    CamerasMGR_PinsZone_UI.instance?.SetOrbitPinsHidden(false);
		    }
		    // This method just parented the shot. Do not let the orbit park
		    // pull those cameras back to the live root.
		    ForgetOrbitParkMarks();
		    SyncOrbitCaptureCameraEnabled();
		    return cam.gameObject.activeInHierarchy;
	    }

	    /// <summary>
	    /// Make a view-camera slot current without isolating the others.
	    /// Does not require the slot to already be in the live hierarchy (cryptomatte may reparent first).
	    /// </summary>
	    public bool TrySetCurrentViewCameraIndex(int index) {
		    if (_viewCameras == null || index < 0 || index >= _viewCameras.Count)
			    return false;
		    var cam = _viewCameras[index];
		    if (cam == null) return false;
		    if (!cam.gameObject.activeInHierarchy && cam.gameObject.activeSelf)
			    EnsureEnabledViewCamerasInLiveHierarchy();
		    _navLockedCameraIx = -1;
		    _navLockOwner = null;
		    SetCurrViewCamera(index);
		    SyncOrbitCaptureCameraEnabled();
		    return true;
	    }

	    //even though multile ViewCameras might be on, only 1 is "Current".
	    void SetCurrViewCamera(int ix){
		    if (_viewCameras == null || _viewCameras.Count == 0) {
			    return;
		    }
	        if (ix < 0) { ix = 0; }
		    if (ix >= _viewCameras.Count) { ix = _viewCameras.Count - 1; }
		    if (_viewCameras[ix] == null) {
			    return;
		    }
	        if(ix == ix_currentViewCam){ return; }
	        _curr_viewCamera = _viewCameras[ix];
	        _Act_OnViewCamera_BecameCurrent?.Invoke(ix);
	    }

    
	    public void FocusViewCamera(int ix)
	        => _viewCameras[ix].cameraFocus.Focus_Selection_maybe(forceTheFocus:true);
	    // While MMB/RMB/Alt+LMB navigation is held, keep routing to the camera that owned the press
	    // so a drifting cursor (or offset POV digit) cannot steal the drag mid-gesture.
	    // Owner-scoped: only the locker may clear (Orbit/Dolly stop must not wipe Move/Pan locks).
	    int _navLockedCameraIx = -1;
	    object _navLockOwner;

	    /// <summary>
	    /// Lock navigation ownership to <paramref name="cameraIndex"/> until
	    /// <see cref="ClearNavigationCameraLock"/> with the same <paramref name="owner"/>.
	    /// By default does not steal a lock held by another owner (Orbit must not wipe Move/Pan).
	    /// Pin drag may pass <paramref name="stealIfHeldByOther"/> so column ownership follows the pin.
	    /// </summary>
	    public void LockNavigationCamera(int cameraIndex, object owner, bool stealIfHeldByOther = false) {
		    if (owner == null) { return; }
		    if (cameraIndex < 0 || cameraIndex >= _viewCameras.Count) { return; }
		    if (_viewCameras[cameraIndex] == null || !_viewCameras[cameraIndex].gameObject.activeInHierarchy) { return; }
		    if (!stealIfHeldByOther && _navLockOwner != null && !ReferenceEquals(_navLockOwner, owner)) {
			    return;
		    }
		    _navLockedCameraIx = cameraIndex;
		    _navLockOwner = owner;
		    // Orbit / pan / pin drag on a multiview column should promote that column to "current" so corner
		    // chrome (viewport axis gizmo) and pin highlight keep reflecting the view the user just steered.
		    SetCurrViewCamera(cameraIndex);
	    }

	    /// <summary>Clears the sticky nav lock only if <paramref name="owner"/> is the current locker.</summary>
	    public void ClearNavigationCameraLock(object owner) {
		    if (owner == null || _navLockOwner != owner) { return; }
		    _navLockedCameraIx = -1;
		    _navLockOwner = null;
	    }

	public bool HasNavigationCameraLock => _navLockedCameraIx >= 0;

	/// <summary>
	/// Capture the sticky nav lock so a temporary camera switch (e.g. the depth preview) can put it back.
	/// Switching the current camera clears the lock; pair with <see cref="RestoreNavigationCameraLock"/>.
	/// </summary>
	public void SnapshotNavigationCameraLock(out int lockIx, out object lockOwner) {
		lockIx = _navLockedCameraIx;
		lockOwner = _navLockOwner;
	}

	public void RestoreNavigationCameraLock(int lockIx, object lockOwner) {
		_navLockedCameraIx = lockIx;
		_navLockOwner = lockOwner;
	}

	    /// <summary>
	    /// Camera sticky-locked for the current orbit/pan/move/pin gesture, or null when no lock is held.
	    /// Corner chrome (viewport axis gizmo) uses this instead of <see cref="NearestToCursor"/> so a click on
	    /// the top-right widget does not Voronoi to the rightmost multiview column.
	    /// </summary>
	    public View_UserCamera TryGetNavigationLockedCamera() {
		    if (_navLockedCameraIx < 0 || _viewCameras == null || _navLockedCameraIx >= _viewCameras.Count) {
			    return null;
		    }
		    var locked = _viewCameras[_navLockedCameraIx];
		    if (locked != null && locked.gameObject.activeInHierarchy) {
			    return locked;
		    }
		    return null;
	    }

    /// <summary>
    /// Route navigation to the multi-view column under the cursor.
    /// Prefer the mesh under the cursor (ID + pin-lock / owning-cam ray) so MMB on figure 4
    /// drives camera 4 even when digit 4 sits at the feet and Voronoi would pick a neighbor.
    /// Falls back to perspective-center Voronoi, then pin screen distance (OG).
    /// While a nav lock is held, returns that camera so drag/move cannot jump to a neighbor.
    /// </summary>
	    public View_UserCamera NearestToCursor(){
		    if (_viewCameras == null || _viewCameras.Count == 0) {
			    return _curr_viewCamera;
		    }
		    // The number pad locked this camera. Cursor columns must not switch it.
		    if (OrbitCaptureHidesExtraViews && _curr_viewCamera != null)
			    return _curr_viewCamera;
		    if (_navLockedCameraIx >= 0 && _navLockedCameraIx < _viewCameras.Count) {
			    var locked = _viewCameras[_navLockedCameraIx];
			    if (locked != null && locked.gameObject.activeInHierarchy) {
				    return locked;
			    }
			    // Drop both ix and owner: leaving a stale owner makes LockNavigationCamera
			    // refuse-steal forever (Orbit/Move/Pan can no longer sticky-lock columns).
			    _navLockedCameraIx = -1;
			    _navLockOwner = null;
		    } else if (_navLockedCameraIx >= 0) {
			    _navLockedCameraIx = -1;
			    _navLockOwner = null;
		    }

		    var pins = CamerasMGR_PinsZone_UI.instance;
		    int nearestIx = -1;
		    if (numActiveViewCameras() > 1 && pins != null) {
			    nearestIx = pins.FindViewCameraIndex_UnderCursorMesh();
		    }
		    if (nearestIx < 0) {
			    nearestIx = FindNearestViewCameraIndex_ByPerspectiveCenters();
		    }
		    if (nearestIx < 0) {
			    nearestIx = pins != null ? pins.FindNearestPin() : -1;
		    }
		    if (nearestIx < 0 || nearestIx >= _viewCameras.Count) {
			    return _curr_viewCamera;
		    }
		    var nearestCam = _viewCameras[nearestIx];
		    if (nearestCam != null && nearestCam.gameObject.activeInHierarchy) {
			    return nearestCam;
		    }
		    return _curr_viewCamera;
    }

	    /// <summary>
	    /// Active camera whose <c>perspectiveCenter01</c> is nearest the cursor in inner-viewport [0,1]
	    /// (pin / projection-matrix space). -1 if unavailable.
	    /// </summary>
	    public int FindNearestViewCameraIndex_ByPerspectiveCenters() {
		    if (MainViewport_UI.instance == null || _viewCameras == null) { return -1; }
		    int n = _viewCameras.Count;
		    var centers = new Vector2[n];
		    var active = new bool[n];
		    bool any = false;
		    for (int i = 0; i < n; ++i) {
			    var vc = _viewCameras[i];
			    active[i] = vc != null && vc.gameObject.activeInHierarchy;
			    if (!active[i]) { continue; }
			    centers[i] = vc._projectionMat_center;
			    any = true;
		    }
		    if (!any) { return -1; }
		    // Perspective centers / pins live in inner-viewport space (CamerasMGR_PinsZone resized to inner).
		    Vector2 cursor01 = MainViewport_UI.instance.cursorInnerViewportPos01;
		    return MultiviewPinLayoutRules.FindNearestPerspectiveCenterIndex(cursor01, centers, active);
	    }

	    /// <summary>World position on the surface under the main-viewport cursor from the linear depth buffer; false if sky/invalid.</summary>
	    public bool TryGetWorldPoint_UnderMainViewportCursorDepth(View_UserCamera vCam, out Vector3 worldPos) {
		    worldPos = default;
		    if (vCam == null || _camTextures == null || MainViewport_UI.instance == null) {
			    return false;
		    }
		    if (vCam.myCamera == null) return false;
		    var depthTex = _camTextures._viewCamDepthLast_linear_ref;
		    if (depthTex == null || depthTex.width < 1 || depthTex.height < 1) { return false; }
		    Vector2 uv = MainViewport_UI.instance.cursorMainViewportPos01;
		    var tex = new Texture2D(1, 1, TextureFormat.RFloat, false);
		    RenderTexture prev = RenderTexture.active;
		    try {
			    RenderTexture.active = depthTex;
			    float px = Mathf.Clamp(uv.x * depthTex.width, 0f, depthTex.width - 1f);
			    float py = Mathf.Clamp(uv.y * depthTex.height, 0f, depthTex.height - 1f);
			    tex.ReadPixels(new Rect(px, py, 1, 1), 0, 0);
			    tex.Apply();
			    float depth = tex.GetPixel(0, 0).r;
			    if (depth >= 0.9995f) return false;
			    float z = Mathf.Lerp(0, vCam.myCamera.farClipPlane, depth);
			    worldPos = vCam.ViewportToWorldPoint(new Vector3(uv.x, uv.y, z));
			    return true;
		    } catch (Exception) {
			    return false;
		    } finally {
			    RenderTexture.active = prev;
			    if (tex != null) Destroy(tex);
		    }
	    }


	    // For perspective-shifting of a given camera.
	    // Traditionally, the perspective-center is in the middle of screen (viewport) for any camera.
	    // But this allows you to shift it around the viewport.
	    // That's important because we want each camera to focus on specific area of viewport.
	    public void Set_ProjMatrixCenter_ofCamera(int cameraIx, Vector2 viewportCoord01){
	        if (_viewCameras == null || cameraIx < 0 || cameraIx >= _viewCameras.Count) return;
	        var cam = _viewCameras[cameraIx];
	        if (cam == null) return;
	        cam.Set_ProjMat_center(viewportCoord01);
	    }

	    // Gives you information about all view-cameras (even if they are inactive).
	    // maxOneActive: if there are several cameras active, we only record first
	    // of them as 'active', rest are recorded as 'inactive'.
	    public List<CameraPovInfo> get_viewCams_PovInfos(bool maxOneActive=false){
	        var infosList = new List<CameraPovInfo>();
	        if (_viewCameras == null){ return infosList; }
	        bool atLeastOneWasActive = false;
	        for(int i=0; i<_viewCameras.Count; ++i){
	            View_UserCamera vcam = _viewCameras[i];
	            if (vcam == null || vcam.fovMgr == null) {
		            continue;
	            }
	            bool isActive  =  (maxOneActive && atLeastOneWasActive)?  false : vcam.gameObject.activeInHierarchy;
	            Vector3 pos = vcam.transform.position;
	            Quaternion rot = vcam.transform.rotation;
	            float fov = vcam.fovMgr._trueCameraFov;
	            Vector2 center = vcam._projectionMat_center;
	            if (OrbitFreeLook && _orbitPresetHold != null && i < _orbitPresetHold.Count) {
		            OrbitPoseHold held = _orbitPresetHold[i];
		            pos = held.pos;
		            rot = held.rot;
		            fov = held.fov;
		            center = held.center;
	            }
	            var camGenInfo =  new CameraPovInfo( isActive, pos, rot, fov, center );
	            infosList.Add(camGenInfo);
	            atLeastOneWasActive |= isActive;
	        }
	        return infosList;
	    }


	    public void Restore_CamerasPlacements( GenData2D genData ){
	        if (genData == null || genData.povInfos == null || genData.povInfos.povs == null) return;
	        List<CameraPovInfo> povs     = genData.povInfos.povs.ToList();//a copy, just in case.
	        Vector3 selectedObjectCenter = genData._selected3dModel_pos;
	        for(int i=0; i<povs.Count; ++i){
	            CameraPovInfo inf = povs[i];
	            if (inf == null) continue;
	            ToggleViewCamera(i, inf.wasEnabled, doCallback:true);
	            if(!inf.wasEnabled){ continue; }
	            if (i < 0 || i >= _viewCameras.Count) { continue; }

	            View_UserCamera vcam = _viewCameras[i];
	            if (vcam == null) { continue; }
	            vcam.cameraFocus.Restore_CameraPlacement(inf, selectedObjectCenter);
	            vcam.fovMgr.Restore_FieldOfView( inf.camera_fov );
	        }
	        _Act_OnRestoreCameraPlacements?.Invoke(genData);
	    }



	    void OnStartEditMode(MultiView_StartEditMode_Args args){
        
	        if (ModelsHandler_3D.instance == null){ return; }//the scenes are still probably loading.

	        _camPovInfos_beforeEditingMode = get_viewCams_PovInfos();
	        _selectedObj_center_beforeEditMode = ModelsHandler_3D.instance.GetTotalBounds_ofSelectedMeshes().center;

	        if (_editMode_disabledGO != null) {
		        for(int i=0; i<_viewCameras.Count; ++i){
		            var vc = _viewCameras[i];
		            if (vc == null || vc == _curr_viewCamera){ continue; }
		            vc.transform.SetParent(_editMode_disabledGO.transform, worldPositionStays:true);
		        }
	        }

	        bool canFocus = args.HasFlag(MultiView_StartEditMode_Args.DontFocusTheCamera) == false;
	        if(canFocus && _curr_viewCamera != null && _curr_viewCamera.cameraFocus != null){
	            _curr_viewCamera.cameraFocus.Focus_Selection_maybe( forceTheFocus:true );
	        }
	    }


	    /// <summary>
	    /// Put every enabled view camera back on the live parent. Edit mode parks the others under a
	    /// disabled object, and <see cref="get_viewCams_PovInfos"/> then skips them. Does not exit edit mode.
	    /// </summary>
	    public void EnsureEnabledViewCamerasInLiveHierarchy() {
		    if (_noEditMode_enabledGO == null) { return; }
		    for (int i = 0; i < _viewCameras.Count; i++) {
			    var vc = _viewCameras[i];
			    if (vc == null || !vc.gameObject.activeSelf || vc.gameObject.activeInHierarchy) { continue; }
			    vc.transform.SetParent(_noEditMode_enabledGO.transform, worldPositionStays: true);
		    }
	    }

	    /// <summary>Turn on a view-camera slot and reparent it live so cryptomatte / depth can draw it.</summary>
	    public bool TryEnsureViewCameraLive(int index) {
		    if (_viewCameras == null || index < 0 || index >= _viewCameras.Count)
			    return false;
		    var vc = _viewCameras[index];
		    if (vc == null) return false;
		    if (!vc.gameObject.activeSelf)
			    ToggleViewCamera(index, true, doCallback: false);
		    if (!vc.gameObject.activeInHierarchy) {
			    if (_noEditMode_enabledGO != null)
				    vc.transform.SetParent(_noEditMode_enabledGO.transform, worldPositionStays: true);
			    if (!vc.gameObject.activeSelf)
				    vc.gameObject.SetActive(true);
		    }
		    return vc.gameObject.activeInHierarchy && vc.depthCam != null;
	    }

	    /// <summary>POVs frozen when Blend Cams parked extras. Not scene Camera components.</summary>
	    public IReadOnlyList<CameraPovInfo> PovInfosBeforeEditMode => _camPovInfos_beforeEditingMode;

	    public bool HasParkedViewCameras() {
		    if (_viewCameras == null) return false;
		    for (int i = 0; i < _viewCameras.Count; i++) {
			    var vc = _viewCameras[i];
			    if (vc != null && vc.gameObject.activeSelf && !vc.gameObject.activeInHierarchy)
				    return true;
		    }
		    return false;
	    }

	    public sealed class CryptomatteViewCaptureRestore {
		    internal bool orbitHide;
		    internal bool[] activeSelf;
		    internal Transform[] parent;
	    }

	    /// <summary>
	    /// Turn on the view-camera slots used for multi-view / Multi View Z capture.
	    /// Parked Blend Cams extras are reparented live; extras stay off-screen when the orbit hide flag is on.
	    /// </summary>
	    public bool TryBeginCryptomatteViewCapture(int[] slots, out CryptomatteViewCaptureRestore restore) {
		    restore = null;
		    if (slots == null || slots.Length == 0 || _viewCameras == null || _viewCameras.Count == 0)
			    return false;
		    restore = new CryptomatteViewCaptureRestore {
			    orbitHide = OrbitCaptureHidesExtraViews,
			    activeSelf = new bool[_viewCameras.Count],
			    parent = new Transform[_viewCameras.Count],
		    };
		    var want = new bool[_viewCameras.Count];
		    for (int s = 0; s < slots.Length; s++) {
			    int ix = slots[s];
			    if (ix < 0 || ix >= want.Length) continue;
			    want[ix] = true;
		    }
		    bool anyWanted = false;
		    for (int i = 0; i < _viewCameras.Count; i++) {
			    var vc = _viewCameras[i];
			    if (vc == null) continue;
			    restore.activeSelf[i] = vc.gameObject.activeSelf;
			    restore.parent[i] = vc.transform.parent;
			    if (!want[i]) continue;
			    anyWanted = true;
		    }
		    if (!anyWanted) return false;
		    for (int i = 0; i < _viewCameras.Count; i++) {
			    if (_viewCameras[i] == null) continue;
			    ToggleViewCamera(i, want[i], doCallback: false);
		    }
		    EnsureEnabledViewCamerasInLiveHierarchy();
		    int liveOk = 0;
		    for (int s = 0; s < slots.Length; s++) {
			    int ix = slots[s];
			    if (ix < 0 || ix >= _viewCameras.Count) continue;
			    var live = _viewCameras[ix];
			    if (live == null) continue;
			    if (!live.gameObject.activeInHierarchy && _noEditMode_enabledGO != null) {
				    live.transform.SetParent(_noEditMode_enabledGO.transform, worldPositionStays: true);
				    if (!live.gameObject.activeSelf)
					    live.gameObject.SetActive(true);
			    }
			    if (!live.gameObject.activeInHierarchy) {
				    ToggleViewCamera(ix, false, doCallback: false);
				    continue;
			    }
			    liveOk++;
		    }
		    SyncOrbitCaptureCameraEnabled();
		    if (liveOk <= 0) {
			    EndCryptomatteViewCapture(restore);
			    restore = null;
			    return false;
		    }
		    return true;
	    }

	    public void EndCryptomatteViewCapture(CryptomatteViewCaptureRestore restore) {
		    if (restore == null || _viewCameras == null) return;
		    OrbitCaptureHidesExtraViews = restore.orbitHide;
		    int n = Mathf.Min(_viewCameras.Count, restore.activeSelf != null ? restore.activeSelf.Length : 0);
		    for (int i = 0; i < n; i++) {
			    var vc = _viewCameras[i];
			    if (vc == null) continue;
			    if (restore.parent != null && i < restore.parent.Length && restore.parent[i] != null)
				    vc.transform.SetParent(restore.parent[i], worldPositionStays: true);
			    ToggleViewCamera(i, restore.activeSelf[i], doCallback: false);
		    }
		    SyncOrbitCaptureCameraEnabled();
	    }

	    void ReparentAllViewCamerasToLiveRoot() {
		    if (_noEditMode_enabledGO == null) { return; }
		    for (int i = 0; i < _viewCameras.Count; ++i) {
			    var vc = _viewCameras[i];
			    if (vc == null) { continue; }
			    vc.transform.SetParent(_noEditMode_enabledGO.transform, worldPositionStays: true);
		    }
	    }

	    void OnStopEditMode( MultiView_StopEdit_Args howToStop ){
	        ReparentAllViewCamerasToLiveRoot();
        
	        if(howToStop.HasFlag(MultiView_StopEdit_Args.RestoreToPriorPositions)){
	            //revert camera placements, to how they were before Editing began:
	            var dummy_genData = new GenData2D( GenerationData_Kind.TemporaryDummyNoPics, use_many_icons:true,
	                                               _selectedObj_center_beforeEditMode,
	                                               _camPovInfos_beforeEditingMode);
	            Restore_CamerasPlacements( dummy_genData );
	            dummy_genData.Dispose_internal();
	        }
	    }



	    public void StartFOV_compensatedAdjustment(){
	        if (_viewCameras == null) return;
	        for (int i = 0; i < _viewCameras.Count; i++) {
	            var vc = _viewCameras[i];
	            if (vc == null || vc.fovMgr == null) continue;
	            vc.fovMgr.Start_offsetCompensated_FOV();
	        }
	    }

	    public void SetFieldOfView_allCameras(float fov){
	        if (_viewCameras == null) return;
	        for (int i = 0; i < _viewCameras.Count; i++) {
	            var vc = _viewCameras[i];
	            if (vc == null || vc.fovMgr == null) continue;
	            vc.fovMgr.SetFieldOfView(fov, compensateByDistanceOffset: true);
	        }
	        _Act_OnFovChanged?.Invoke(fov);
	    }



	#region Update + rendering
	    void OnUpdate_CameraParams(){
	        _viewCameras.ForEach(v => {
		        if (v == null) { return; }
		        v.OnUpdateParams();
		        if (v.depthCam != null) v.depthCam.OnUpdateParams();
		        if (v.contentCam != null) v.contentCam.OnUpdateParams();
		        if (v.vertexColorsCam != null) v.vertexColorsCam.OnUpdateParams();
	        });
	    }


	    void OnUpdate_ViewCams_depth_ids_Render(){//widescreen, Main-viewport camera's depth. So that brushing works.

	        if(ModelsHandler_3D.instance == null) { return; }
	        if(ClickSelect_Meshes_MGR.instance == null) { return; }//scenes are probably still loading.
	        if (_viewCameras == null || _camTextures == null) return;

	        bool isSeeAll = ClickSelect_Meshes_MGR.instance._isSelectMode;
	        IReadOnlyList<SD_3D_Mesh> showThese = isSeeAll ? ModelsHandler_3D.instance.meshes : ModelsHandler_3D.instance.selectedMeshes;
	        ModelsHandler_3D.instance?.DoForIsolatedMeshes(showThese, render);

	        void render(){ 
	            _Act_WillRender_viewCamDepth_ids?.Invoke(true);//true to indicate we began.
	            Vector2 nearFarPlane = Vector2.zero;
	            bool clear = true;//Using this bool because 'i==0' might actually be inactive cam.

	            for (int i=0; i<_viewCameras.Count; ++i){
	            View_UserCamera vcam = _viewCameras[i];
	            if (vcam == null || vcam.myCamera == null || vcam.gameObject.activeInHierarchy==false){ continue; }
	            if (OrbitCaptureHidesExtraViews && vcam != _curr_viewCamera) { continue; }

	            //clear both depth and Color. Because we want to clear the ID view-texture,  and the depth buffer.
	                var flags =  clear? CameraClearFlags.Color : CameraClearFlags.Nothing;

	                // NOTICE: don't ignore non-selected meshes. If they are active, it means we see their wireframe.
	                // In that case we might want to click on one of them, to Show them.  So we do need the id on them.
	                // Don't worry, if a mesh is hidden completely (no wireframe is visible), it will de-activate its Renderer entirely.
	                vcam.RenderImmediate( renderIntoHere:camTextures._viewCam_meshIDs_ref,  ignore_nonSelected_meshes:false,  flags,  
	                                      allowMSAA:false,  dontFrustumCull:false,  replacementShader:_meshIds_and_depth_shader);
	                clear = false;
	                nearFarPlane = new Vector2(vcam.myCamera.nearClipPlane, vcam.myCamera.farClipPlane);
	            }
	            _camTextures.OnUpdated_ViewCameraDepth(nearFarPlane);

	            _Act_WillRender_viewCamDepth_ids?.Invoke(false);//false to indicate we finished
	        }//end render
	    }


	    void OnUpdate_SD_DepthCams_render(){//depth that might be sent to StableDiffusion, if we generate (512x512, etc)
	        RenderTexture r32_linear   = _camTextures._SD_depthCam_RT_R32_linear; 
	        RenderTexture r32_contrast = _camTextures._SD_depthCam_RT_R32_contrast;

	        if (r32_linear == null || r32_contrast == null) {
	            CryptomatteCapture.BeginDepthLoop();
	            CryptomatteCapture.EndDepthLoop();
	            return;
	        }
	        _camTextures.OnUpdate_SD_ContentDepth_Started(); //clears the depth textures, etc.
	        ApplyHoldForCapture();
	        CryptomatteCapture.BeginDepthLoop();
	        _Act_WillRender_viewCamDepth_ids?.Invoke(true);
	        try {
	        bool clear = true;//Using this bool because 'i==0' might actually be inactive cam.
	        int[] cryptoSlots = CryptomatteCapture.IsArmed ? CryptomatteCapture.ArmedViewCameraSlots() : null;
	        if (cryptoSlots != null && cryptoSlots.Length > 0) {
		        for (int s = 0; s < cryptoSlots.Length; s++) {
			        int i = cryptoSlots[s];
			        if (i < 0 || i >= _viewCameras.Count) {
				        CryptomatteCapture.NoteUnreachableSlot(i);
				        continue;
			        }
			        View_UserCamera vcam = _viewCameras[i];
			        if (vcam == null || vcam.depthCam == null || !TryEnsureViewCameraLive(i)) {
				        CryptomatteCapture.NoteUnreachableSlot(i);
				        continue;
			        }
			        var flags = clear ? CameraClearFlags.Depth : CameraClearFlags.Nothing;
			        vcam.depthCam.RenderDepth_of_Objects(r32_linear, r32_contrast, flags, i);
			        clear = false;
		        }
	        } else {
	        for (int i=0; i<_viewCameras.Count; ++i){
	            View_UserCamera vcam = _viewCameras[i];
	            if (vcam == null || vcam.gameObject.activeInHierarchy==false){ continue; }
	            if (vcam.depthCam == null){ continue; }

	            //the camera will only render "Geometry" layer.
	            var flags =  clear? CameraClearFlags.Depth : CameraClearFlags.Nothing;
	            vcam.depthCam.RenderDepth_of_Objects(r32_linear, r32_contrast, flags, i);
	            clear = false;
	        }
	        }
	        } finally {
	        RestoreLiveAfterCapture();
	            _Act_WillRender_viewCamDepth_ids?.Invoke(false);
	            CryptomatteCapture.EndDepthLoop();
	        }
	        _camTextures.OnDepthUpdate_End();
	    }


	    void OnUpdate_cams_render(){
	        Render_ViewCameras();
	        RenderContentCameras(_camTextures._contentCam_RT_ref,  force_noWireframeMat:true,  CameraClearFlags.Skybox);
	        Render_NormalCameras();
	    }


   
	    void Render_ViewCameras(){ //depth, normals, view
	        if (_camTextures == null || _viewCameras == null) return;
	        UserCameras_MGR_CamTextures ct = _camTextures;//for convenience.
	        float warp_into_uv01 = UvWarpIntoUv01;

	        TextureTools_SPZ.ClearRenderTexture(ct._viewCam_RT_ref, Color.black);

	        // see if we should make our preview shaders morph into UV representation.
	        if (_curr_viewCamera == null || _curr_viewCamera.myCamera == null) {
		        return;
	        }
	        bool dontFrustumCull = warp_into_uv01 > 0;
	        Shader.SetGlobalFloat("_GLOBAL_WarpIntoUVSpace01", warp_into_uv01);
	        // A collapsed viewport reports aspect 0 and would push Infinity into the UV-warp shader.
	        float aspect = Mathf.Max(0.0001f, _curr_viewCamera.myCamera.aspect);
	        Shader.SetGlobalFloat("_GLOBAL_inv_cameraAspect01", 1.0f / aspect);
	        Shader.SetGlobalVector("_GLOBAL_InspectUV_Navigate",
		        _uv_navigate_helper != null ? _uv_navigate_helper.vec4_InspectUV_Navigate : new Vector4(0f, 0f, 1f, 1f));

	        //render view and vertex cams:
	        bool clear = true;
	        for (int i=0; i<_viewCameras.Count; ++i){
	            View_UserCamera vcam = _viewCameras[i];
	            if (vcam == null || vcam.gameObject.activeInHierarchy==false){ continue; }
	            if (OrbitCaptureHidesExtraViews && vcam != _curr_viewCamera) { continue; }
            
	            CameraClearFlags flags;
	            flags =  clear? CameraClearFlags.Skybox : CameraClearFlags.Nothing;
	            vcam.RenderImmediate(ct._viewCam_RT_ref, ignore_nonSelected_meshes:false, flags, 
	                                 allowMSAA:true, dontFrustumCull:dontFrustumCull );

	            if (vcam.vertexColorsCam != null)
	                vcam.vertexColorsCam.RenderVertexColors(ct._vertexColorsCam_RT_ref, flags);
	            clear = false;
	        }
        
	        if (warp_into_uv01 > 0){
	            _uv_preview_bg_mat_cpy.SetFloat("_Visibility", Mathf.Pow(warp_into_uv01,3));
	            TextureTools_SPZ.Blit(null, ct._viewCam_RT_ref, _uv_preview_bg_mat_cpy);
	        }
	    }


	    //Render the "Content Camera" (similar to view_camera, shows colors but at Stable-diffusion resolution, for example, 512x512).
	    public void RenderContentCameras( RenderTexture dest_2d, bool force_noWireframeMat, 
	                                      CameraClearFlags flags, bool allowMSSA=false ){//mssa smoothese edges, but will cause dilation to mess up.
	        Debug.Assert(dest_2d.dimension==TextureDimension.Tex2D, $"expected a usual 2d texture in {nameof(RenderContentCameras)}");

	        TextureTools_SPZ.ClearRenderTexture(_camTextures._contentCam_RT_ref, Color.black); //MODIF is this needed? We render into dest_2d
	        ApplyHoldForCapture();
	        bool strippedWire = false;
	        try {

	        if(force_noWireframeMat && Objects_Renderer_MGR.instance != null){
	            Objects_Renderer_MGR.instance.TemporaryPreventWireframe_onSelected(isPreventWireframe: true);
	            strippedWire = true;
	        } // ELSE, KEEP PREVIOUS MATERIALS AS IS.

	        //Using this bool because 'i==0' might actually be inactive camera, so first camera might actually be later:
	        bool clear = true;
	        for(int i=0; i<_viewCameras.Count; ++i){
            
	            View_UserCamera vcam = _viewCameras[i];
	            if (vcam == null || vcam.gameObject.activeInHierarchy==false){ continue; }
            
	            flags =  clear? flags : CameraClearFlags.Nothing;
	            vcam.contentCam.OnUpdateParams();
	            vcam.contentCam.RenderWhatsVisible( dest_2d, flags, allowMSSA:allowMSSA );
	            clear = false;
	        }
	        } finally {
		        if (strippedWire)
			        Objects_Renderer_MGR.instance?.TemporaryPreventWireframe_onSelected(isPreventWireframe: false);
		        RestoreLiveAfterCapture();
	        }
	    }



	    void Render_NormalCameras(){
	        if(UserCameras_Permissions.normalsCam_keepRendering.isLocked() == false){ return; }
	        if (_camTextures == null || _viewCameras == null) return;

	        UserCameras_MGR_CamTextures ct = _camTextures;//for convenience.
	        TextureTools_SPZ.ClearRenderTexture( ct._normalsCam_RT_ref, new Color(0.5f, 0.5f, 1, 1)); //neutral, pointing outwards (in tangent space)

	        RenderTexture objNormals_tex;
	        Texture bgNormals_tex;
	        Get_ViewNormals_textures(out objNormals_tex, out bgNormals_tex);

	        if (ModelsHandler_3D.instance == null || ct == null) return;
	        Equip_NormalsMaterial( objNormals_tex, ModelsHandler_3D.instance._allSelectedUdims );

	        ApplyHoldForCapture();
	        try {
	        //Using this bool because 'i==0' might actually be inactive camera, so first camera might actually be later:
	        bool clear = true;
	        for(int i=0; i<_viewCameras.Count; ++i){

	            View_UserCamera vcam = _viewCameras[i];
	            if (vcam == null || vcam.normalsCam == null || vcam.gameObject.activeInHierarchy==false){ continue; }

	            bool overridden = false;
	            if(clear && SkyboxBackground_MGR.instance != null){
		            SkyboxBackground_MGR.instance?.MomentaryOverride_Texture(bgNormals_tex);
		            overridden = true;
	            }
	            try {
	                var flags =  (clear && bgNormals_tex!=null)?  CameraClearFlags.Skybox : CameraClearFlags.Nothing;
	                vcam.normalsCam.RenderNormals(ct._normalsCam_RT_ref, ignore_nonSelected_meshes:true, flags);
	            } finally {
		            if (overridden && SkyboxBackground_MGR.instance != null)
			            SkyboxBackground_MGR.instance?.EndMomentaryOverride();
	            }

	            clear = false;
	        }
	        } finally {
		        RestoreLiveAfterCapture();
	        }
	    }


	    void Get_ViewNormals_textures(out RenderTexture objNormals_tex_, out Texture bgNormals_tex_){
	        //we'll need to provide UV-texture for normals, to render the normals camera.
	        //Fetch the last one in the generations manager:
	        var archive = GenData2D_Archive.instance;
	        if (archive == null) {
		        objNormals_tex_ = null;
		        bgNormals_tex_ = null;
		        return;
	        }
	        GenData2D gen_normalsTex = archive.Find_GenData_ofKind(GenerationData_Kind.UvNormals_FromFile, search_lastToFirst: true);
        
	        Guid texGuid = gen_normalsTex?.textureGuidsOrdered.FirstOrDefault() ?? default;
	        GenData_TextureRef texRef =  gen_normalsTex?.GetTexture_ref(texGuid);
	        objNormals_tex_ = texRef?.texArray?? null;//textureArray, because it contains several slices (for different UDIMs)

	        gen_normalsTex = archive.Find_GenData_ofKind(GenerationData_Kind.BgNormals_FromFile, search_lastToFirst: true);

	        texGuid = gen_normalsTex?.textureGuidsOrdered.FirstOrDefault() ?? default;
	        texRef = gen_normalsTex?.GetTexture_ref(texGuid);
	        bgNormals_tex_ =  texRef?.tex2D?? null;
	    }

	    void Equip_NormalsMaterial( RenderTexture uv_normalsTex,  IReadOnlyList<UDIM_Sector> udims ){
	        if (_normals_mat == null || Objects_Renderer_MGR.instance == null || ModelsHandler_3D.instance == null) return;
	        if(uv_normalsTex != null){
	            Debug.Assert(uv_normalsTex.dimension == TextureDimension.Tex2DArray,
	                         "expecting a RenderTexture which is a texture-array, so that UDIMs can work.");
	        }
	        _normals_mat.SetTexture("_NormalsTex", uv_normalsTex);
	        RenderUdims.SetNumUdims(udims, _normals_mat);
	        TextureTools_SPZ.SetKeyword_Material(_normals_mat, "NORMALMAP_IS_EMPTY", uv_normalsTex==null);

	        Objects_Renderer_MGR.instance?.EquipMaterial_on_Specific(ModelsHandler_3D.instance.selectedMeshes, _normals_mat);
	    }

	#endregion


	#region save load
	    public void Save(StableProjectorz_SL spz){
	    }

	    public void Load(StableProjectorz_SL spz){

	    }

	    public void OnAfter_AllLoaded(){
	        var archive = GenData2D_Archive.instance;
	        if (archive == null) return;
	        Guid latestGUID   = archive.latestGeneration_GUID;
	        GenData2D genData = archive.GenerationGUID_toData(latestGUID);
	        if(genData != null){ 
	            Restore_CamerasPlacements(genData);
	        }
	    }
	#endregion


	#region init
	    void Awake(){
	        if(instance != null){ DestroyImmediate(this.gameObject); return; }
	        instance = this;
	        if (_viewCameras != null)
	            _viewCameras.ForEach(cam => { if (cam != null) { cam.OnInit(); } });
        
	        MultiView_Ribbon_UI.OnStartEditMode += OnStartEditMode;
	        MultiView_Ribbon_UI.OnStop1_EditMode  += OnStopEditMode;

	        if (_normalsShader != null)
	            _normals_mat = new Material(_normalsShader);
	        if (_uvPreview_bg_mat != null) {
	            _uv_preview_bg_mat_cpy = new Material(_uvPreview_bg_mat);
	            _uvPreview_bg_mat = null;//to avoid modifying the original.
	        }
	    }

	    void Start(){
	        SetCurrViewCamera(0);
	        ToggleViewCamera(0, true);
	        DisableAll_but_CurrViewCam();
	        //these two should always remain Disabled and Enabled. We'll be parenting cameras under them when needed:
	        if (_editMode_disabledGO != null)
	            _editMode_disabledGO.gameObject.SetActive(false);
	        if (_noEditMode_enabledGO != null)
	            _noEditMode_enabledGO.gameObject.SetActive(true);

	        Action<RenderTexture> act =  (RenderTexture dest) => RenderContentCameras(dest, force_noWireframeMat:true, CameraClearFlags.Skybox);
	        if (_camTextures != null)
	            _camTextures.Init( manualRenderNow_contentCamera:act );

	        Update_callbacks_MGR.cameraParams        += OnUpdate_CameraParams;
	        Update_callbacks_MGR.viewCam_depthRender += OnUpdate_ViewCams_depth_ids_Render;
	        Update_callbacks_MGR.content_depthRender += OnUpdate_SD_DepthCams_render;
	        Update_callbacks_MGR.userCams_render     += OnUpdate_cams_render;
	      #if UNITY_EDITOR
	        if (_visualizeLastDepth_shader != null)
	            _showLastDepthMat = new Material(_visualizeLastDepth_shader);
	      #endif
	    }

	    void OnDestroy(){
	        MultiView_Ribbon_UI.OnStartEditMode -= OnStartEditMode;
	        MultiView_Ribbon_UI.OnStop1_EditMode -= OnStopEditMode;
	        if (instance == this) instance = null;
	        Update_callbacks_MGR.cameraParams        -= OnUpdate_CameraParams;
	        Update_callbacks_MGR.viewCam_depthRender -= OnUpdate_ViewCams_depth_ids_Render;
	        Update_callbacks_MGR.content_depthRender -= OnUpdate_SD_DepthCams_render;
	        Update_callbacks_MGR.userCams_render     -= OnUpdate_cams_render;
	        DestroyImmediate(_normals_mat);
	        DestroyImmediate(_uv_preview_bg_mat_cpy);
	      #if UNITY_EDITOR
	        DestroyImmediate(_showLastDepthMat);
	      #endif
	    }
	    #endregion



	 //any script can invoke UserCameras_MGr.showLastDepth_DEBUG()
	 //to render the most recently observed depth.
	 //You can then look at this texture from unity inspector panel.
	 #region debug the depth
	#if UNITY_EDITOR
	    Material _showLastDepthMat;
	    public RenderTexture _lastDepth;
	    float _latestDepthTime = -999;
    
	    public void showLastDepth_DEBUG(int expectedWidth, int expectedHeight){
	        Debug.Assert(_latestDepthTime < Time.unscaledTime, 
	                      $"you should only invoke{nameof(showLastDepth_DEBUG)} once per frame");
	        _latestDepthTime = Time.unscaledTime;

	        bool create  = _lastDepth == null;
	             create |= _lastDepth!=null  &&  (_lastDepth.width!=expectedWidth || _lastDepth.height!=expectedHeight);
	        if (create){
	            if(_lastDepth!=null){ DestroyImmediate(_lastDepth); }  
	            _lastDepth = new RenderTexture(expectedWidth, expectedHeight, 0, GraphicsFormat.R32_SFloat);
	        }
	        //Use the material to copy the 'LastCameraDepthTexture' into this _lastDepth RT:

	        // NOTICE, we need to set the _NearClip and _FarClip, but we don't know the camera that produced this depth.
	        // But because we are not asking for ENSURE_LINEAR_01_DEPTH, we won't use those anyway.

	        Graphics.Blit(null, _lastDepth, _showLastDepthMat);
	    }
	#endif
	#endregion

	}
}//end namespace
