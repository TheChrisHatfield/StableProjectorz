using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace spz {

	//can fly camera towards the nearest selected 3D mesh.
	public class CameraFocus : MonoBehaviour{
	              public float restorationDur => _restorationDur;
	    [SerializeField] float _restorationDur = 0.4f;
	    [SerializeField] View_UserCamera _view_camera_inParent;

	    Transform _tempPivot;
	    Transform _myParent_durStart;
	    Coroutine _lerpFlyCamera_crtn = null;

	    //whatever our Focus-coroutine wants to do. Helps to respect the overal order of execution.
	    //(otherwise FOV of 1 + focus will cause the depth camera to flicker).
	    Action _corotineCode_run_durUpdate;
                                       
	    public static Action<CameraFocus, Vector3> _Act_onFocused { get; set; } = null; //vec3 is center of mesh bounds.



	/// <summary>True while a focus / restore lerp owns this camera (it is reparented onto the temp pivot).</summary>
	public bool isFlyingCamera => _lerpFlyCamera_crtn != null;

	/// <summary>
	/// World up for the selfie-stick <c>LookAt</c>. Horizontal flights keep world up. A vertical stick
	/// (top / bottom axis snap, or framing from directly above) cannot use world up — it is parallel to
	/// the direction and Unity's LookAt returns identity, which drops the camera onto +Z.
	/// </summary>
	public static Vector3 PivotUpForFlight(Vector3 worldDirection) {
		if (worldDirection.sqrMagnitude < 1e-8f) {
			return Vector3.up;
		}
		if (Mathf.Abs(Vector3.Dot(worldDirection.normalized, Vector3.up)) > 0.99f) {
			return Vector3.forward;
		}
		return Vector3.up;
	}

	/// <summary>
	/// Distance used by F / lantern framing. Uses the FOV the user actually has, not a mid-render expanded
	/// fieldOfView, and never divides by tan(0) (which sent the camera to infinity — the default "home" zoom).
	/// </summary>
	public static float FramingDistance(Bounds bounds, float verticalFovDeg, float minDistance = 0.25f) {
		float fov = Mathf.Clamp(verticalFovDeg, 1f, 179f);
		float tan = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
		if (tan < 1e-4f) {
			tan = 1e-4f;
		}
		return Mathf.Max(minDistance, bounds.extents.magnitude / tan);
	}

	// interruptCurrentFly: retarget an in-flight lerp instead of dropping the request. Callers that only
	// restore a saved POV keep the old behaviour; repeatable controls (viewport axis gizmo) opt in so a
	// second click is not silently ignored.
	public bool Restore_CameraPlacement(CameraPovInfo povInfo, Vector3 selectedModel_pos, bool interruptCurrentFly=false){
        
	        if(_lerpFlyCamera_crtn!=null){
	            if(!interruptCurrentFly){ return false; }//avoids initiating it twice, because might already be reparented, etc.
	            StopCurrentLerpAndRestoreParent();
	        }
	        if(Coroutines_MGR.instance == null || _tempPivot == null){ return false; }
        
	        Vector3 destinPos    = povInfo.camera_pos;
	        Quaternion destinRot = povInfo.camera_rot;
	        Vector3 orbitAround  = selectedModel_pos;
	        _lerpFlyCamera_crtn = Coroutines_MGR.instance.StartCoroutine( LerpFlyCamera_crtn(destinPos, orbitAround, destinRot, 
	                                                                                        dur:_restorationDur, skip_and_onlyDoEvent:false) );
	        return true;
	    }


	    //invoked every update, but you can manually invoke it (+specify forceTheFocus)
	    public void Focus_Selection_maybe(bool forceTheFocus=false,  bool dontFly_onlyDoEvent=false){
	        if(_lerpFlyCamera_crtn!=null){
	            // Import/recenter requests should win over an in-flight restore/orbit lerp so newly loaded meshes
	            // can still snap/focus to center (e.g. camera-icon restore + quick generate/import sequence).
	            if(forceTheFocus){
	                StopCurrentLerpAndRestoreParent();
	            }else{
	                return; //avoids initiating it twice during regular input
	            }
	        }

	        // Same as Frame_Bounds_maybe: import / forceTheFocus must not drop because the user is holding
	        // Ctrl/Shift from paint or orbit. Keyboard F still requires the F-key and no modifiers.
	        if(!forceTheFocus){
	            if(Keyboard.current == null || Keyboard.current.fKey.wasPressedThisFrame==false){ return; }
	            if(KeyMousePenInput.isSomeInputFieldActive()){ return; }
	            if(KeyMousePenInput.isKey_CtrlOrCommand_pressed()){ return; }
	            if(KeyMousePenInput.isKey_Shift_pressed()){ return; }
	        }
	        var dimSel = DimensionMode_MGR.instance;
	        if(dimSel != null && dimSel.is_3d_navigation_allowed == false){  return; }
	        if(ModelsHandler_3D.instance == null){ return; }

	        IReadOnlyList<SD_3D_Mesh> selected = ModelsHandler_3D.instance.selectedMeshes;
	        if(selected == null || selected.Count==0){ return; }
	        // Prefer the mesh under the main-viewport cursor (sub-viewport in multiview too), so "F" doesn't
	        // only frame the union of all selected AABBs—which feels like the first/older object after adding another mesh.
	        Bounds totalBounds = default;
	        bool haveBounds = false;
	        if (MainViewport_UI.instance != null) {
	            ushort underCursor = ClickSelect_Meshes_MGR.SampleMeshIdAtViewport01_static(
	                MainViewport_UI.instance.cursorMainViewportPos01);
	            if (underCursor != 0) {
	                SD_3D_Mesh m = ModelsHandler_3D.instance.getMesh_byUniqueID(underCursor);
	                if (m != null) {
	                    totalBounds = m.bounds;
	                    haveBounds = true;
	                }
	            }
	        }
	        if (!haveBounds) {
	            totalBounds = ModelsHandler_3D.instance.GetTotalBounds_ofSelectedMeshes();
	        }
	        FlyToFrameBounds(totalBounds, dontFly_onlyDoEvent);
	    }

	    /// <summary>
	    /// Frame an explicit world-space <paramref name="totalBounds"/> (e.g. the whole scene from the viewport
	    /// gizmo lantern, not just the selection). Same gating and animated selfie-stick lerp as
	    /// <see cref="Focus_Selection_maybe"/>, but the caller supplies the bounds so callers can frame all meshes.
	    /// Returns false when the fly did not start (gates, missing hosts).
	    /// </summary>
	    public bool Frame_Bounds_maybe(Bounds totalBounds, bool forceTheFocus=false,  bool dontFly_onlyDoEvent=false){
	        if(_lerpFlyCamera_crtn!=null){
	            if(forceTheFocus){
	                StopCurrentLerpAndRestoreParent();
	            }else{
	                return false;
	            }
	        }

	        // forceTheFocus is the lantern / import path — do not require F, and do not drop the request
	        // because the user is holding Ctrl/Shift from a paint or orbit modifier.
	        if(!forceTheFocus){
	            if(Keyboard.current == null || Keyboard.current.fKey.wasPressedThisFrame==false){ return false; }
	            if(KeyMousePenInput.isSomeInputFieldActive()){ return false; }
	            if(KeyMousePenInput.isKey_CtrlOrCommand_pressed()){ return false; }
	            if(KeyMousePenInput.isKey_Shift_pressed()){ return false; }
	        }
	        var dim = DimensionMode_MGR.instance;
	        if(dim != null && dim.is_3d_navigation_allowed == false){  return false; }

	        return FlyToFrameBounds(totalBounds, dontFly_onlyDoEvent);
	    }

	    bool FlyToFrameBounds(Bounds totalBounds, bool dontFly_onlyDoEvent){
	        if(Coroutines_MGR.instance == null || _view_camera_inParent == null || _view_camera_inParent.myCamera == null){
	            return false;
	        }
	        if(!dontFly_onlyDoEvent && _tempPivot == null){
	            return false;
	        }
	        Vector3 boundsCenter  = totalBounds.center;

	        float distanceToModel = CalcDistanceToModel(totalBounds);

	        Vector3 pivotToCamera_dir = (transform.position - boundsCenter).normalized;
	        // If the camera sits exactly on the bounds center, the direction collapses to zero (NaN rotation) — back off
	        // along -forward so the frame still produces a valid placement.
	        if (pivotToCamera_dir.sqrMagnitude < 1e-8f) { pivotToCamera_dir = -transform.forward; }
	        Vector3 destinationPosition = boundsCenter + pivotToCamera_dir*distanceToModel;

	        // Same up hint as the selfie-stick LookAt: default LookRotation(world up) is parallel to a
	        // top/bottom frame and collapses toward the authored +Z home view.
	        Quaternion destinRot = Quaternion.LookRotation( -pivotToCamera_dir, PivotUpForFlight(pivotToCamera_dir) );

	        _lerpFlyCamera_crtn = Coroutines_MGR.instance.StartCoroutine(  LerpFlyCamera_crtn( destin:destinationPosition,  boundsCenter:boundsCenter,
	                                                                                           destinRot,  dur:0.35f,  dontFly_onlyDoEvent));
	        return true;
	    }


	    float CalcDistanceToModel(Bounds bounds){
	        // Do not teleport the camera for a formula that never reads its position — that hitch was
	        // visible as a one-frame jump toward the authored +Z home pose. Use the tracked FOV so a
	        // click during content-cam FOV expansion does not recompute a default-looking distance.
	        float fov = 60f;
	        if (_view_camera_inParent != null) {
		        float tracked = _view_camera_inParent.fovMgr != null ? _view_camera_inParent.fovMgr._trueCameraFov : -1f;
		        if (tracked >= 1f && tracked <= 179f) {
			        fov = tracked;
		        } else if (_view_camera_inParent.myCamera != null) {
			        fov = _view_camera_inParent.myCamera.fieldOfView;
		        }
	        }
	        return FramingDistance(bounds, fov);
	    }



	    // destin:  pos where camera should fly towards
	    //
	    // boundsCenter:  the final look-at coord.
	    //
	    // camDestinRotation: where camera will look. Needed, because camera might look
	    // to the side of the model sometimes, not necessarily towards orbitAroundPoint.
	    IEnumerator LerpFlyCamera_crtn( Vector3 destin,  Vector3 boundsCenter,  Quaternion camDestinRotation,  
	                                    float dur,  bool skip_and_onlyDoEvent ){
	        _Act_onFocused?.Invoke(this, boundsCenter);
	        if(skip_and_onlyDoEvent){
	            // yield break still leaves this IEnumerator "started"; clear the handle or isFlyingCamera
	            // stays true forever and Restore_CameraPlacement (no interrupt) / F-key drop on the floor.
	            _lerpFlyCamera_crtn = null;
	            yield break;
	        }
	        if (dur < 0.01f) {
		        dur = 0.01f; // unscaledTime / 0 never reaches elapsed01 >= 1, so the fly never releases.
	        }
        
	        Quaternion pivotFromRot, pivotToRot;//rotation of our parent (like a selfie-stick)
	        Quaternion myFromRot = transform.rotation;//our own rotation (we will be at the end of the stick)
	        Quaternion myToRot = camDestinRotation;
	        {
	            _tempPivot.position = boundsCenter;
	            // Vector3.up is parallel to a top/bottom flight and LookAt collapses to identity, which
	            // parks the camera on +Z (the startup front view) instead of the requested axis.
	            Vector3 fromDir = transform.position - boundsCenter;
	            Vector3 toDir = destin - boundsCenter;
	            _tempPivot.LookAt(transform.position, PivotUpForFlight(fromDir));
	            pivotFromRot = _tempPivot.rotation.normalized;

	            _tempPivot.LookAt(destin, PivotUpForFlight(toDir));
	            pivotToRot = _tempPivot.rotation.normalized;

	            _tempPivot.rotation = pivotFromRot;
	        }

	        _tempPivot.transform.SetParent(transform.parent);//important if Camera_MGR reparented us elsewhere.
	        transform.SetParent(_tempPivot, worldPositionStays:true);

	                float fromDist =  ( transform.position - _tempPivot.position ).magnitude;
	                float targDist =  ( destin - _tempPivot.position ).magnitude;

	        float startTime = Time.unscaledTime;
	        while(true){
	            float elapsed01 = (Time.unscaledTime - startTime) / dur;
            
	            _corotineCode_run_durUpdate =  ()=>{
	                    elapsed01 = Mathf.Clamp01(elapsed01);
	                    float lerpFactor01 =  Mathf.SmoothStep(0, 1, elapsed01);
            
	                    //spin the parent pivot (kinda like a selfie stick)
	                    _tempPivot.rotation = Quaternion.Slerp(pivotFromRot,pivotToRot,lerpFactor01).normalized;

	                    //Now adjust the local position of the camera, by sliding it towards/away from the parent:
	                    float localZ = Mathf.Lerp(fromDist, targDist, lerpFactor01);
	                    transform.localPosition = new Vector3(0, 0, localZ);

	                    {//Now adjust the local rotation of this camera (not of the parent). Try to smothely look towards parent:
	                        transform.rotation = Quaternion.Slerp(myFromRot, myToRot, lerpFactor01).normalized;
	                    }
	            };

	            yield return null;
	            if(elapsed01 >= 1f){ break; }
	        }//end while

	        _corotineCode_run_durUpdate?.Invoke();//make sure that final iter runs fine.
	        _corotineCode_run_durUpdate = null;

	        transform.SetParent(_myParent_durStart, worldPositionStays:true);
	        _lerpFlyCamera_crtn = null;
	    }

	    /// <summary>Abort an in-flight focus/restore lerp so orbit / a retargeted snap can own the transform.</summary>
	    public void InterruptCurrentFly() {
		    StopCurrentLerpAndRestoreParent();
	    }

	    void StopCurrentLerpAndRestoreParent(){
	        if(_lerpFlyCamera_crtn != null){
	            if(Coroutines_MGR.instance != null){
	                Coroutines_MGR.instance?.StopCoroutine(_lerpFlyCamera_crtn);
	            }
	            _lerpFlyCamera_crtn = null;
	        }
	        _corotineCode_run_durUpdate = null;
	        if(transform != null && _myParent_durStart != null){
	            transform.SetParent(_myParent_durStart, worldPositionStays:true);
	        }
	    }



	    void OnUser_loaded3Dmodel(GameObject go){
	        // If the game has just started, keep the default camera placement. 
	        // But still dispatch the event, to give 'CameraOrbit_ClickPivot' etc a chance to init to a default location.
	        Focus_Selection_maybe(forceTheFocus:true, dontFly_onlyDoEvent:Time.time<0.5f);
	    }

     
	    void OnStartEditMode_MultiView(MultiView_StartEditMode_Args args){
	        if (_tempPivot == null) { return; }
	        Transform forcedParent = transform.parent;
	        if(_lerpFlyCamera_crtn != null){  transform.SetParent(_tempPivot, worldPositionStays:true);  } 
	        _tempPivot.SetParent(forcedParent, worldPositionStays: true);
	    }

	    void OnStop2EditMode_MultiView(){
	        if (_tempPivot == null) { return; }
	        Transform forcedParent = transform.parent;
	        if(_lerpFlyCamera_crtn !=null){  transform.SetParent(_tempPivot, worldPositionStays: true);  }
	        _tempPivot.SetParent(forcedParent, worldPositionStays:true);
	    }

    
	    void OnUpdate(){
	        _corotineCode_run_durUpdate?.Invoke();//do whatever our Focus-coroutine wants to do. Needed for order of execution.
	        if (!isActiveAndEnabled) { return; }
	        if (UserCameras_MGR.instance == null) return;
	        View_UserCamera nearestCam = UserCameras_MGR.instance.NearestToCursor();
	        if(nearestCam != _view_camera_inParent){ return; }
	        if((MainViewport_UI.instance?.isCursorHoveringMe() ?? false) == false){ return; }
	        Focus_Selection_maybe();
	    }



	    void Awake(){
	        ModelsHandler_3D.Act_onImported += OnUser_loaded3Dmodel;
	        _myParent_durStart = transform.parent;
	        _tempPivot = new GameObject("camera's temporaryPivot").transform;
	        MultiView_Ribbon_UI.OnStartEditMode += OnStartEditMode_MultiView;
	        MultiView_Ribbon_UI.OnStop2_EditMode += OnStop2EditMode_MultiView;
	    }

	    void Start(){
	        Update_callbacks_MGR.navigation += OnUpdate;
	    }


	    void OnDisable(){
	        // Navigation callbacks are a custom multicast — they still fire while this Behaviour is
	        // disabled. Stop the selfie-stick fly and unparent the camera before MultiView deactivates
	        // the GO, or Destroy(tempPivot) would destroy the camera (it is a child during the lerp).
	        StopCurrentLerpAndRestoreParent();
	    }

	    void OnDestroy(){
	        ModelsHandler_3D.Act_onImported -= OnUser_loaded3Dmodel;
	        MultiView_Ribbon_UI.OnStartEditMode -= OnStartEditMode_MultiView;
	        MultiView_Ribbon_UI.OnStop2_EditMode -= OnStop2EditMode_MultiView;
	        StopCurrentLerpAndRestoreParent();
	        Update_callbacks_MGR.navigation -= OnUpdate;
	        if (_tempPivot != null){
	            Destroy(_tempPivot.gameObject);
	            _tempPivot = null;
	        }
	    }

	}
}//end namespace
