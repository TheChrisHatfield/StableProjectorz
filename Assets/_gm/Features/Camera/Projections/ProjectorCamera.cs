using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using System;

namespace spz {

	//one of cameras that belong to ProjectionCameras.
	//Capable of "shining" a texture onto selected 3d objects.
	[RequireComponent(typeof(Camera))]
	public class ProjectorCamera : MonoBehaviour
	{
	    [SerializeField] Camera _projectionCamera;
    
	    //makes textures that show what texels are visibile to the camera
	    //when in some of its point-of-views (POVs).
	    [SerializeField] ProjCam_HelpTextures_Init _init_helper;
    
	    ProjectorCamera_SL _loadedSL; //temporary, only used during Load().
	    List<ushort> _remembered_meshIds = new List<ushort>();//can be used if meshes are destroyed and swapped-out.

	    //those that were 'selected' when Generation was started, and this projector-camera was born.
	    List<SD_3D_Mesh> _myMeshes = new List<SD_3D_Mesh>();
	    List<Renderer> _myRenderers = new List<Renderer>();

	    // Identifier corresponding to a particular stable-diffusion generation request.
	    // Stable diffusion doesn't know about such GUID, it's only used inside unity so we can 
	    // distinguish between different generation requests.
	    public GenData2D _myGenData { get; private set; } = null;
	    public int numPOV => _myGenData?._masking_utils != null ? _myGenData._masking_utils.numPOV : 1;


	    // One of 2d-screen-space images (from a batch, which will be "projected" from camera
	    // onto a surface of objects.  We merely reference it, doesn't belong to us.  MIGHT BE NULL.
	    public IconUI myIconUI { get; private set; } = null;
	    public void Set_IconUI(IconUI myIcon){
	        //unsub from callbacks of previous icon:
	        if(this.myIconUI!=null){ 
	            this.myIconUI.Act_OnSomeBlends_sliders -= OnIcon_Some_Blending_Slider;
	            this.myIconUI.Act_OnHSVC_sliders -= OnIcon_Some_HSVC_Slider; 

	        }
	        this.myIconUI = myIcon;  //subscribe for callbacks of this new icon:
	        this.myIconUI.Act_OnSomeBlends_sliders += OnIcon_Some_Blending_Slider;
	        this.myIconUI.Act_OnHSVC_sliders += OnIcon_Some_HSVC_Slider;
	    }

	    void OnIcon_Some_Blending_Slider(){
	        if (ModelsHandler_3D.instance == null || _myMeshes == null){ return; }
	        ModelsHandler_3D.instance?.DoForIsolatedMeshes(_myMeshes, doSomething:Render_the_Visibilities);
	        Objects_Renderer_MGR.instance?.ReRenderAll_soon();
	    }

	    void OnIcon_Some_HSVC_Slider(HueSatValueContrast hsvc){
	        Objects_Renderer_MGR.instance?.ReRenderAll_soon();
	    }


	    public void Init(GenData2D genData){
	        _myGenData = genData;
	        var mh = ModelsHandler_3D.instance;
	        if (mh == null || mh.selectedMeshes == null || _projectionCamera == null) return;
	        _myMeshes = new List<SD_3D_Mesh>();
	        _myRenderers = new List<Renderer>();
	        for (int i = 0; i < mh.selectedMeshes.Count; i++){
	            SD_3D_Mesh mesh = mh.selectedMeshes[i];
	            if (mesh == null){ continue; }
	            _myMeshes.Add(mesh);
	            if (mesh._meshRenderer != null){ _myRenderers.Add(mesh._meshRenderer); }
	        }

	        _projectionCamera.enabled = false;//Important. Keep disabled.  Render() will work + avoids automatic renders.
	        _projectionCamera.depthTextureMode = DepthTextureMode.Depth;

	        if (myIconUI == null){
		        // Gen can Init projectors before an icon is bound (e.g. empty ArtIconsGroup).
		        // Skip visibility bake rather than NRE on projBends().
		        return;
	        }
	        mh.DoForIsolatedMeshes(_myMeshes, doSomething:Render_the_Visibilities);
	        Objects_Renderer_MGR.instance?.ReRenderAll_soon();
	    }


	    //produces image that tells if POV is visible to the camera, or is obstructed by some depth.
	    void Render_the_Visibilities(){
	        if (myIconUI == null || _myGenData == null || _init_helper == null || _myMeshes == null) return;
	        GenData_Masks utils = _myGenData._masking_utils;
	        if (utils == null || utils._ObjectUV_visibilityR8G8 == null) return;

	        _init_helper.Make_Visibilities_and_Alignments( _myMeshes.ToList(),  myIconUI.projBends(),  OnWillRenderPOV );

	        RenderUdims OnWillRenderPOV(int povIx){
	            if (povIx < 0 || povIx >= utils._ObjectUV_visibilityR8G8.Count){ return null; }
	            return utils._ObjectUV_visibilityR8G8[povIx];
	        }
	    }

	    public class RenderProj_arg{
	        public RenderUdims renderIntoHere;//texture contains projections from preceeding cameras.
	        public Material materialOnGeometry = null;
	        public int onlySpecificPov = -1;
	        public CameraClearFlags clearFlags = CameraClearFlags.Nothing;
	        public RenderProj_arg( RenderUdims renderIntoHere ){
	            this.renderIntoHere = renderIntoHere;
	        }
	    }


	    public void RenderProj_into( RenderProj_arg a ){

	        var prevParams = new ParamsBeforeRender(_projectionCamera);

	            Set_POV_vars_into_material_maybe( a );

	            _projectionCamera.clearFlags = a.clearFlags;
	            _projectionCamera.allowMSAA = false;//important to disable, otherwise edges of UV chunks remain blurry and affect dillation.

	            _projectionCamera.targetTexture = a.renderIntoHere.texArray;

	            //_projectionCamera.enabled = true;  COMMENTED OUT, KEPT FOR PRECAUTION.  Keep disabled.  Render() will work + avoids automatic renders.

	            // Other meshes are disabled, enable only those wich our camera was associated with.
	            // This will make projection "land" in uvs described by those meshes.
	            // All other meshes are disabled, therefore won't "direct" the projectionfrom this camera into their uv locations.
	            CommandBufferScope cmd = new CommandBufferScope("RenderProjCamera");
	            cmd.RenderIntoTextureArray( _projectionCamera, _myRenderers, a.materialOnGeometry, 
	                                        useClearingColor:false, clearTheDepth:false, Color.clear, 
	                                        a.renderIntoHere.texArray, -1);
	        prevParams.RestoreCam( _projectionCamera );
	    }



	    // Fills camera-placement variables in your material shader.
	    // This makes it ready to render from all 6 custom sides (POVs) at once, via single camera.Render() invocation.
	    void Set_POV_vars_into_material_maybe( RenderProj_arg a ){
	        Material mat = a.materialOnGeometry;
	        if(mat == null || _myGenData == null || _myGenData.povInfos == null || _projectionCamera == null){ return; }

	        float aspect = _myGenData.camera_aspect();
	        if (aspect > 0f && !float.IsInfinity(aspect))
		        _projectionCamera.aspect = aspect;

	        if(numPOV==1){
	            CameraPovInfo pov = _myGenData.povInfos.get_Nth_active_pov(0);
	            if (pov == null) return;
	            CameraTools.Set_POV_properties_into_mat( mat, _projectionCamera, pov, ixInShader:0, alterTheCamera:true );
	            return;
	        }
	        //if a multi-view (multi-pov) projection. Its masks are additive, not overlay. Ensure sums to 100%:
	        if (_myGenData.povInfos.povs == null) return;
	        if(a.onlySpecificPov != -1){
	            if (a.onlySpecificPov < 0 || a.onlySpecificPov >= _myGenData.povInfos.povs.Count) return;
	            CameraPovInfo pov = _myGenData.povInfos.povs[a.onlySpecificPov];
	            if (pov == null) return;
	            CameraTools.Set_POV_properties_into_mat(mat, _projectionCamera, pov, ixInShader:0, alterTheCamera:true);
	        }else { 
	            CameraTools.Set_POVs_properties_into_mat(mat, _projectionCamera, _myGenData.povInfos.povs, alterTheCamera:true);
	        }
	    }


	#region Save / Load
	    public void Save(ProjectorCamera_SL projCamSL){
	        if (_myGenData == null || projCamSL == null) return;
	        projCamSL.genGUID = _myGenData.total_GUID.ToString();
	        projCamSL.myMeshes_uniqueIds = new List<ushort>();
	        if (_myMeshes != null) {
	            for (int i = 0; i < _myMeshes.Count; i++) {
	                var m = _myMeshes[i];
	                if (m != null)
	                    projCamSL.myMeshes_uniqueIds.Add(m.unique_id);
	            }
	        }
	        // no need to save _myRenderers, those will be recalculated, and are just for convenience.
	    }

	    public void Load(ProjectorCamera_SL projCamSL){
	        _loadedSL = projCamSL;
	    }

	    public void Init_AfterLoadedAll(){
	        if (_projectionCamera == null || _loadedSL == null) return;
	        _projectionCamera.enabled = false;//Important. Keep disabled.  Render() will work + avoids automatic renders.
	        _projectionCamera.depthTextureMode = DepthTextureMode.Depth;
	        var archive = GenData2D_Archive.instance;
	        if (archive == null || string.IsNullOrEmpty(_loadedSL.genGUID)) return;
	        _myGenData = archive.GenerationGUID_toData( new Guid(_loadedSL.genGUID) );
	        if (_myGenData == null) {
	            Debug.LogWarning("[ProjectorCamera] Init_AfterLoadedAll: GenData missing for GUID " + _loadedSL.genGUID);
	            return;
	        }
	        _projectionCamera.aspect = _myGenData.camera_aspect();
	    }


	    public void OnWillImport_3dModel(ModelsHandler_ImporingInfo info){
	        if(info.isKeep_Art2D_Icons == false){
	            _remembered_meshIds.Clear();//only clear if NOT keeping the icons. 
	            return;                     //SEE THE COMMENT AT THE END OF OnImported_3dModel()
	        }
	        if (_myMeshes == null) return;
	        for (int i = 0; i < _myMeshes.Count; i++) {
	            var m = _myMeshes[i];
	            if (m != null)
	                _remembered_meshIds.Add(m.unique_id);
	        }
	        _remembered_meshIds = _remembered_meshIds.Distinct().ToList();
	    }


	    // Allows us to complete the Loading. Mesh is loaded from disk asynchronously,
	    // so we complete only when it's ready.
	    public void OnImported_3dModel(GameObject go){
	        if(_loadedSL == null  &&  _remembered_meshIds.Count==0){ return; }
        
	        List<ushort> mesh_ids = _loadedSL?.myMeshes_uniqueIds?? _remembered_meshIds;

	        if (ModelsHandler_3D.instance == null || mesh_ids == null) return;

	        _myMeshes  = ModelsHandler_3D.instance.getMeshes_by_uniqueIDs( mesh_ids);
	        _myRenderers = new List<Renderer>();
	        if (_myMeshes != null) {
	            for (int i = 0; i < _myMeshes.Count; i++) {
	                var m = _myMeshes[i];
	                if (m != null && m._meshRenderer != null)
	                    _myRenderers.Add(m._meshRenderer);
	            }
	        }

	        if (_projectionCamera != null) {
	            _projectionCamera.enabled = false;//Important. Keep disabled.  Render() will work + avoids automatic renders.
	            _projectionCamera.depthTextureMode = DepthTextureMode.Depth;
	        }
	        //Commented out, kept for precation. 
	        //Alignments currently alter the brush masks, so don't do them after the project-file loading:
	        //   Init_AlignmentsTexture();
	        _loadedSL = null;

	        // COMMENTED OUT, KEPT FOR PRECAUTION:  do NOT clear the remembered mesh ids.
	        // Even if user imported non-destructively, user might have imported a wrong model that has fewer meshes.
	        // So maintain these ids in case they decide to import a proper model:
	        //      _remembered_meshIds.Clear();
	    }
	#endregion


	#region init/deinit
	    void Awake(){
	        var cams = UserCameras_MGR.instance;
	        var view = cams != null ? cams._curr_viewCamera : null;
	        var contentCam = view != null && view.contentCam != null ? view.contentCam.myCamera : null;
	        if (_projectionCamera != null && view != null && view.myCamera != null && contentCam != null) {
		        _projectionCamera.nearClipPlane = view.tightNearPlane;//TIGHT, else depth is bad. (Far and Sft sliders give bad result).
		        _projectionCamera.farClipPlane  = view.myCamera.farClipPlane;//NOT TIGHT, so taht all bad float imprecision is kept away.
		        _projectionCamera.fieldOfView = contentCam.fieldOfView;
		        _projectionCamera.aspect = contentCam.aspect;
		        _projectionCamera.orthographic  = contentCam.orthographic;
		        _projectionCamera.orthographicSize = contentCam.orthographicSize;
		        transform.position = contentCam.transform.position;
		        transform.rotation = contentCam.transform.rotation;
		        _projectionCamera.depthTextureMode = DepthTextureMode.Depth;
	        }

	        ModelsHandler_3D.Act_onWillLoadModel += OnWillImport_3dModel;
	        ModelsHandler_3D.Act_onImported += OnImported_3dModel;
	        SD_3D_Mesh.Act_OnWillDestroyMesh += OnWillDestroyMesh;
	    }

	    void OnDestroy(){
	        ModelsHandler_3D.Act_onWillLoadModel -= OnWillImport_3dModel;
	        ModelsHandler_3D.Act_onImported -= OnImported_3dModel;
	        SD_3D_Mesh.Act_OnWillDestroyMesh -= OnWillDestroyMesh;
	        if(myIconUI!=null){  
	            myIconUI.Act_OnSomeBlends_sliders -= OnIcon_Some_Blending_Slider;
	            myIconUI.Act_OnHSVC_sliders -=  OnIcon_Some_HSVC_Slider;
	        }
	    }

	    void OnWillDestroyMesh(SD_3D_Mesh mesh){
	        bool didHave = _myMeshes.Remove(mesh);
	        if(didHave){ _myRenderers.Remove(mesh._meshRenderer); }
	    }
	#endregion

	}
}//end namespace
