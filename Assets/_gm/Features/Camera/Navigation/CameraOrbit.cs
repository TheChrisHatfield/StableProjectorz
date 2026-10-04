using UnityEngine;


namespace spz {

	//allows to fly in circles around the nearest selected 3D mesh.
	public class CameraOrbit : MonoBehaviour{

	    [SerializeField] View_UserCamera _myViewCam;
	    [SerializeField] float _orbitSpeed = 300;
	    [SerializeField] AnimationCurve _recenterOnPivot_speedCurve;
	    [SerializeField] float _pivotRecenterSpeed = 1;

	    Transform _tempPivot;
	    public bool _isOrbiting => _theCurrentlyOrbiting == this;

	    public static CameraOrbit _theCurrentlyOrbiting { get; private set; } = null;//there can be several cameras (with our script).
	    float _clickStartTime;
	    /// <summary>Captured at the first Alt+LMB rotate frame; used for the entire orbit drag so a moving cursor cannot re-pick another character mid-rotation.</summary>
	    Vector3 _lockedPivotWorld;
	    bool _havePivotLock;


	    void OnApplicationFocus(bool focus){
	        //important! Feb 2024 user told that after opening File window they couldn't
	        //manipulate camera anymore, even after focusing the stable projectorz
	        // Only clear sticky orbit on focus *loss* — clearing on focus-gain aborted a fresh Alt+LMB drag.
	        if (!focus)
	            StopOrbit_ifWas();
	    }


	    void OnUpdate(){
	        if (!isActiveAndEnabled) { return; }
	        if (UserCameras_MGR.instance == null) return;
	        View_UserCamera nearestCam = UserCameras_MGR.instance.NearestToCursor();
        
	        if(nearestCam==_myViewCam){  StartOrbit_maybe(); }

	        if(_theCurrentlyOrbiting==this){  Orbit_Selection_maybe(); }
	    }


	    void StartOrbit_maybe(){
	        bool pressedThisFrame  =  KeyMousePenInput.isLMBpressedThisFrame();
	        bool hovering_mainView =  (MainViewport_UI.instance?.isCursorHoveringMe() ?? false);
	        if (DimensionMode_MGR.instance == null) return;
	        bool navAllowed = DimensionMode_MGR.instance.is_3d_navigation_allowed;

	        if(!pressedThisFrame || !hovering_mainView || !navAllowed) { return; }
	        _theCurrentlyOrbiting = this;
	        _clickStartTime = Time.time;
	        // Do not LockNavigationCamera here: LMB alone (paint / click) also enters this path.
	        // Lock when Alt+orbit actually begins (see Orbit_Selection_maybe).
	    }

    
	    void Orbit_Selection_maybe(){
	        // Must stop (not bare-return): StartOrbit_maybe sets _theCurrentlyOrbiting on any LMB.
	        // A null ModelsHandler during load left orbit sticky until focus loss.
	        if(ModelsHandler_3D.instance == null) {
		        ClearPivotLock();
		        StopOrbit_ifWas();
		        return;
	        }

	        bool hasALT   = KeyMousePenInput.isKey_alt_pressed();
	        bool hasCtrl  = KeyMousePenInput.isKey_CtrlOrCommand_pressed();

	        bool stopNow  =  _theCurrentlyOrbiting!=this || !hasALT|| !KeyMousePenInput.isLMBpressed();
	             stopNow |=  KeyMousePenInput.isMMBpressed() || KeyMousePenInput.isRMBpressed();
       
	        if(stopNow){ ClearPivotLock(); StopOrbit_ifWas(); return; }

	        // First Alt+LMB frame: pick the character under the cursor and LOCK the pivot for the whole drag.
	        // Without this, the cursor moving during the drag re-picks a different character every frame
	        // (depth / mesh-ID / focus list fallback), which feels like "rotation snaps to character 1".
	        //
	        // Multi-view: prefer mesh-ID composite (camera-independent) for picking which mesh to focus on.
	        // The previous physics-raycast-only path could only hit meshes inside _myViewCam's frustum, so
	        // a mesh that's only visible through a different sub-view stayed unselectable -> orbit kept
	        // snapping back to the first character.
	        // ROLLBACK NOTE: the prior single-path call was just TryRaycastSelectedMeshUnderMainViewport(...)
	        // (still kept below as the precise-hit-point fallback when the camera ray *does* hit the
	        // picked mesh's collider).
	        if (hasALT && !_havePivotLock) {
		        if (UserCameras_MGR.instance != null) {
			        UserCameras_MGR.instance?.LockNavigationCamera(UserCameras_MGR.instance.ix_specificViewCam(_myViewCam), this);
		        }
		        if (ModelsHandler_3D.instance != null
		            && ClickSelect_Meshes_MGR.TryPickSelectedMeshAndPoint(_myViewCam, out var smHit, out var hitPt) && smHit != null) {
			        ModelsHandler_3D.instance?.SetManipulationFocusMesh(smHit);
			        _lockedPivotWorld = hitPt;
		        } else if (ModelsHandler_3D.instance != null
		                   && ModelsHandler_3D.instance.TryGetNavigationReferenceWorldPoint(_myViewCam, out var navRefStart)) {
			        _lockedPivotWorld = navRefStart;
		        } else {
			        _lockedPivotWorld = ModelsHandler_3D.instance.GetTotalBounds_ofSelectedMeshes().center;
		        }
		        _havePivotLock = true;
	        }

	        Bounds bounds = ModelsHandler_3D.instance.GetTotalBounds_ofSelectedMeshes();

	        if (hasCtrl){
	            SnapCameraDirection(ref bounds);
	        } else {
	            UsualOrbit(ref bounds);
	        }
	    }


	    void StopOrbit_ifWas(){
	        if (_theCurrentlyOrbiting == this) {
		        ClearPivotLock();
		        if (UserCameras_MGR.instance != null) {
			        UserCameras_MGR.instance?.ClearNavigationCameraLock(this);
		        }
	        }
	        _theCurrentlyOrbiting =  _theCurrentlyOrbiting==this?  null : _theCurrentlyOrbiting;
	    }

	    /// <summary>
	    /// Viewport gizmo LMB steal: Alt+LMB on the same view must not keep applying turntable
	    /// after the gizmo takes the nav lock.
	    /// </summary>
	    public static void StopCurrentOrbitIfAny() {
		    _theCurrentlyOrbiting?.StopOrbit_ifWas();
	    }

	    void ClearPivotLock(){ _havePivotLock = false; }
    

	    //allows to face the camera towards the 6 sides of the world. 
	    void SnapCameraDirection(ref Bounds bounds){
	        if (_tempPivot == null) { return; }
	        Vector3 closestDirection = nearest45DegreeDir(transform.forward);
	        //see if we picked vertical axis
	        bool isUp =  Mathf.Approximately(closestDirection.y,1);
	        bool isDown =  Mathf.Approximately(closestDirection.y,-1);
	        Vector3 localUp = Vector3.up;
	        if(isUp || isDown){ localUp = nearest45DegreeDir(transform.up); }

	        _tempPivot.SetParent(transform.parent, worldPositionStays:true);
	        _tempPivot.position = _havePivotLock ? _lockedPivotWorld : ResolveOrbitPivotWorld(bounds);
	        _tempPivot.LookAt(transform.position, transform.up);

	        transform.SetParent(_tempPivot, worldPositionStays:true);
	        _tempPivot.LookAt(_tempPivot.position-closestDirection, localUp);

	        transform.SetParent(_tempPivot.parent, worldPositionStays: true);
	    }


	    void UsualOrbit(ref Bounds bounds){
	        Vector2 inputDelta = KeyMousePenInput.delta_while_LMBpressed(normalizeByScreenDiagonal: true);
	        Vector3 coord = _havePivotLock ? _lockedPivotWorld : ResolveOrbitPivotWorld(bounds);
	        ApplyTurntableDeltaNormalized(transform, coord, inputDelta, _orbitSpeed);
	    }

	    /// <summary>
	    /// Turntable orbit used by Alt+LMB and the viewport axis gizmo. <paramref name="normalizedDelta"/> is
	    /// already divided by the screen diagonal (same units as <see cref="KeyMousePenInput.delta_while_LMBpressed"/>).
	    /// </summary>
	    public static void ApplyTurntableDeltaNormalized(Transform camXf, Vector3 pivot, Vector2 normalizedDelta, float orbitSpeed = 300f) {
		    if (camXf == null) {
			    return;
		    }
		    float speed = 2.5f * orbitSpeed;
		    camXf.RotateAround(pivot, Vector3.up, normalizedDelta.x * speed);
		    camXf.RotateAround(pivot, camXf.right, -normalizedDelta.y * speed);
	    }

	    /// <summary>UI / gizmo path: <paramref name="pixelDelta"/> is EventSystem <c>PointerEventData.delta</c>.</summary>
	    public static void ApplyTurntableDeltaPixels(Transform camXf, Vector3 pivot, Vector2 pixelDelta, float orbitSpeed = 300f) {
		    float diag = Mathf.Sqrt(Screen.width * (float)Screen.width + Screen.height * (float)Screen.height);
		    if (diag < 1f) {
			    diag = 1f;
		    }
		    ApplyTurntableDeltaNormalized(camXf, pivot, pixelDelta / diag, orbitSpeed);
	    }

	    Vector3 ResolveOrbitPivotWorld(Bounds boundsFallback) {
		    if (ModelsHandler_3D.instance != null
		        && ModelsHandler_3D.instance.TryGetNavigationReferenceWorldPoint(_myViewCam, out var navRef)) {
			    return navRef;
		    }
		    return boundsFallback.center;
	    }


	    Vector3 nearest45DegreeDir(Vector3 toThis){
	        //imagine that we need to look towards a center of a cube. Defining directions for:
	        // sides of the cube (6 faces),
	        // looking through 12 segments,
	        // and looking diagonally through 8 vertices.
	        Vector3[] directions = {
	            Vector3.forward, Vector3.back, Vector3.left, Vector3.right,
	            Vector3.up, Vector3.down,
	            (Vector3.forward + Vector3.right).normalized,
	            (Vector3.forward + Vector3.left).normalized,
	            (Vector3.back + Vector3.right).normalized,
	            (Vector3.back + Vector3.left).normalized,
	            (Vector3.up + Vector3.forward).normalized,
	            (Vector3.up + Vector3.back).normalized,
	            (Vector3.up + Vector3.left).normalized,
	            (Vector3.up + Vector3.right).normalized,
	            (Vector3.down + Vector3.forward).normalized,
	            (Vector3.down + Vector3.back).normalized,
	            (Vector3.down + Vector3.left).normalized,
	            (Vector3.down + Vector3.right).normalized,
	            (Vector3.forward + Vector3.right + Vector3.up).normalized,
	            (Vector3.forward + Vector3.left + Vector3.up).normalized,
	            (Vector3.back + Vector3.right + Vector3.up).normalized,
	            (Vector3.back + Vector3.left + Vector3.up).normalized,
	            (Vector3.forward + Vector3.right + Vector3.down).normalized,
	            (Vector3.forward + Vector3.left + Vector3.down).normalized,
	            (Vector3.back + Vector3.right + Vector3.down).normalized,
	            (Vector3.back + Vector3.left + Vector3.down).normalized
	        };
	        float largestDot = float.MinValue;
	        Vector3 closestDirection = Vector3.forward;
	        foreach (Vector3 direction in directions){
	            float dot = Vector3.Dot(toThis, direction);
	            if (dot > largestDot){
	                closestDirection = direction;
	                largestDot = dot;
	            }
	        }
	        return closestDirection;
	    }


	    void Awake(){
	        _tempPivot = new GameObject("CameraOrbit SnappingTempParent").transform;
	    }

	    void Start(){
	        Update_callbacks_MGR.navigation += OnUpdate;
	    }

	    void OnDestroy(){
	        StopOrbit_ifWas();
	        Update_callbacks_MGR.navigation -= OnUpdate;
	        if (_tempPivot != null) {
		        Destroy(_tempPivot.gameObject);
		        _tempPivot = null;
	        }
	    }

	    void OnDisable(){
	        // Multi-view can deactivate this camera mid Alt+LMB orbit; clear sticky orbit + nav lock.
	        StopOrbit_ifWas();
	    }

	}
}//end namespace
