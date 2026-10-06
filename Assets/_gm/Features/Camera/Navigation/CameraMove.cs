using UnityEngine.InputSystem;
using UnityEngine;

namespace spz {

	//lets user use WASD and look around.
	public class CameraMove : MonoBehaviour{

	    [SerializeField] View_UserCamera _cam;
	    [SerializeField] float _cameraSpeed = 4.0f;
	    [SerializeField] float _rotationSpeed = 10.0f;
	    [SerializeField] AnimationCurve _rotationSpeed_byFov;
	    public float rotationSpeed => _rotationSpeed;

	    static CameraMove _currentMover;

	    private void OnApplicationFocus(bool focus){
	        //important! Feb 2024 user told that after opening File window they couldn't
	        //manipulate camera anymore, even after focusing the stable projectorz
	        // Only clear sticky nav on focus *loss* — clearing on focus-gain aborted a fresh RMB fly.
	        // Do not skip this in the Editor: file dialogs are the usual way the lock gets stuck here.
	        if (!focus)
	            StopMoveRotate();
	    }


	    void OnUpdate(){
	        if (!isActiveAndEnabled) { return; }
	        if (UserCameras_MGR.instance == null) return;
	        View_UserCamera nearestCam = UserCameras_MGR.instance.NearestToCursor();
	        if(nearestCam==_cam){  StartMoveRotate_ifCan(); }
	        if(_currentMover==this){  MoveRotate(); }
	    }


	    void StartMoveRotate_ifCan(){
	        if(_currentMover != null){ return; }
	        if (MainViewport_UI.instance == null || DimensionMode_MGR.instance == null) return;
	        bool pressedThisFrame  = KeyMousePenInput.isRMBpressedThisFrame();
	        bool hovering   =  (MainViewport_UI.instance?.isCursorHoveringMe() ?? false);
	        bool navAllowed =  DimensionMode_MGR.instance.is_3d_navigation_allowed;
	        if(pressedThisFrame && hovering && navAllowed){
	            _currentMover = this;
	            if (UserCameras_MGR.instance != null) {
		            UserCameras_MGR.instance?.LockNavigationCamera(UserCameras_MGR.instance.ix_specificViewCam(_cam), this);
	            }
	        }
	    }

	    void StopMoveRotate(){
	        if (_currentMover == this && UserCameras_MGR.instance != null) {
		        UserCameras_MGR.instance?.ClearNavigationCameraLock(this);
	        }
	        _currentMover =  _currentMover==this?  null : _currentMover;
	    }

	    /// <summary>Viewport gizmo LMB steal: RMB fly must not keep moving after the gizmo takes the lock.</summary>
	    public static void StopCurrentMoveIfAny() {
		    _currentMover?.StopMoveRotate();
	    }


	    void MoveRotate(){ 
	        // RMB release must win over modifier early-outs: otherwise releasing RMB while Alt/Ctrl/Shift
	        // is still held left _currentMover + sticky nav lock stuck until the modifier was released.
	        if(!KeyMousePenInput.isRMBpressed()){
	            StopMoveRotate();
	            return; 
	        }
	        if(KeyMousePenInput.isKey_alt_pressed()){ return; }//probably already doing Dolly zoom.
	        if(KeyMousePenInput.isKey_Shift_pressed()){ return; }//possibly resizing the paint-brush via Shift+RightMouseButton
	        if(KeyMousePenInput.isKey_CtrlOrCommand_pressed()){ return; }

	        Move();
	        Rotate();
	        if (CameraOrbit_ClickPivot.instance != null)
	            CameraOrbit_ClickPivot.instance?.ForceInFrontOfCamera(_cam);
	    }


	    void Rotate(){
	        if (_cam == null || _cam.contentCam == null || _cam.contentCam.myCamera == null) return;
	        Vector2 rotationInput = KeyMousePenInput.delta_while_RMBpressed(normalizeByScreenDiagonal: true);

	        float fov = _cam.contentCam.myCamera.fieldOfView;
	        float fovScale01 = _rotationSpeed_byFov != null ? _rotationSpeed_byFov.Evaluate(fov) : 1f;

	        float h = rotationInput.x * _rotationSpeed * fovScale01;
	        float v = rotationInput.y * _rotationSpeed * fovScale01;

	        transform.Rotate(0, h, 0, Space.World); // Rotate around the world's y-axis
	        transform.Rotate(-v, 0, 0); // Rotate around the local x-axis

	        var angles = transform.eulerAngles;
	        angles.z = 0;
	        transform.eulerAngles = angles;
	    }


	    void Move(){
	        if (Keyboard.current == null) return;
	        if (_cam == null || _cam.contentCam == null || _cam.contentCam.myCamera == null) return;
	        // Reading values from Keyboard or another device if needed
	        Vector3 moveInput = new Vector3(
	            Keyboard.current.aKey.isPressed ? -1.0f : Keyboard.current.dKey.isPressed ? 1.0f : 0.0f,
	            Keyboard.current.eKey.isPressed ? 0.8f : Keyboard.current.qKey.isPressed ? -0.8f : 0.0f, // 0.8 because 1 feels too much for up down
	            Keyboard.current.wKey.isPressed ? 1.0f : Keyboard.current.sKey.isPressed ? -1.0f : 0.0f
	        );

	        float fov = Mathf.Max(0.01f, _cam.contentCam.myCamera.fieldOfView);
	        float fovRatio = 90f / fov; // Ratio of 90 degrees to current FOV
	        float speedScale = Mathf.Pow(fovRatio, 0.75f); // Cubic root scaling factor

	        Vector3 scale    = _cameraSpeed*Time.deltaTime*Vector3.one;
	                scale.z *= speedScale;

	        moveInput =  new Vector3(moveInput.x*scale.x,  moveInput.y*scale.y,  moveInput.z*scale.z);

	        transform.Translate(moveInput, Space.Self);
	    }

	    void Start(){
	        Update_callbacks_MGR.navigation += OnUpdate;
	    }

	    void OnDestroy(){
	        StopMoveRotate();
	        Update_callbacks_MGR.navigation -= OnUpdate;
	    }

	    void OnDisable(){
	        // Multi-view cam count can deactivate this GO mid-RMB-fly. Navigation callbacks still
	        // fire (custom delegate), and a leftover _currentMover blocked every other column.
	        StopMoveRotate();
	    }

	}
}//end namespace
