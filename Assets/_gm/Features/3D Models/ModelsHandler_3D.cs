using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using System;
using System.IO;


namespace spz {

	public class ModelsHandler_ImporingInfo{
	    public readonly bool isKeep_Art2D_Icons;//should these exist, or be cleared: projections, uv textures, etc
	    public readonly bool isKeep_ArtBG_Icons;//should these exists or be cleared: background images.
	    public readonly bool isKeep_AO_Icons;//for ambient occlusion
	    public ModelsHandler_ImporingInfo(){}
	    public ModelsHandler_ImporingInfo(bool isKeep_Art2D_Icons, bool isKeep_ArtBG_Icons, bool isKeep_AO_Icons){
	        this.isKeep_Art2D_Icons = isKeep_Art2D_Icons;
	        this.isKeep_ArtBG_Icons = isKeep_ArtBG_Icons;
	        this.isKeep_AO_Icons = isKeep_AO_Icons;
	    }

	    /// <summary>
	    /// Project restore already loaded ART / BG / AO from JSON. Import start is deferred until Assimp
	    /// succeeds, so the default (keep=false) wipe would delete those gens after they were restored.
	    /// </summary>
	    public static ModelsHandler_ImporingInfo KeepAllForProjectRestore() {
		    return new ModelsHandler_ImporingInfo(
			    isKeep_Art2D_Icons: true,
			    isKeep_ArtBG_Icons: true,
			    isKeep_AO_Icons: true);
	    }
	}


	// sits in the scene, contains ONE model: _currModelRootGO.
	// The model consists of several 'SD_3D_Mesh' children, so we track them here.

	// NOTICE: there is also a UI part of this class, called 'ModelsHandler_3D_UI'.
	// That one lives in canvas and controls icons of each 3d mesh, etc.
	public class ModelsHandler_3D : MonoBehaviour{
	    public static ModelsHandler_3D instance { get; private set; } = null;

	    [SerializeField] Objs3D_Container o3d;
	    [SerializeField] UDIMs_Helper _udims_helper;
	    [SerializeField] ModelsHandler3D_ImportHelper _importHelper;

	    // created while we are importing, and destroyed at the end.
	    // Allows us to keep remembering what we care about during the importing process.
	    ModelsHandler_ImporingInfo _importingInfo = null;

	    /// <summary>When several submeshes are selected, this is the one the user is steering (hover ray or last select). Add-ons and tools should use <see cref="GetManipulationTargetMesh"/> for single-mesh transform, not <c>selectedMeshes[0]</c>.</summary>
	    SD_3D_Mesh _manipulationFocusMesh;

	    public bool _isImportingModel => _importHelper != null && _importHelper._isImportingModel;
	    public bool _lastImportSucceeded => _importHelper != null && _importHelper._lastImportSucceeded;
	    public string _path_recentlyExported => _importHelper != null ? _importHelper._path_recentlyExported : null;
	    public void ClearRecentlyExportedPath() {
		    if (_importHelper != null)
			    _importHelper.ClearRecentlyExportedPath();
	    }
	    public static Action<ModelsHandler_ImporingInfo> Act_onWillLoadModel { get; set; } = null;
	    public static Action<GameObject> Act_onImported { get; set; } = null;
	    /// <summary>Fires for every import finish (success or fail). Used by Gen3D to wait before reporting complete.</summary>
	    public static Action<bool, GameObject> Act_onImportComplete { get; set; } = null;


	    static readonly IReadOnlyList<SD_3D_Mesh> EmptyMeshes = Array.Empty<SD_3D_Mesh>();
	    static readonly IReadOnlyList<Renderer> EmptyRenderers = Array.Empty<Renderer>();

	    public bool hasModelRootGO => o3d != null && o3d.currModelRootGO != null;
	    public string currModelRootGO_name() => o3d != null ? o3d.currModelRootGO_name() : "";
	   //into local space of the model. Useful because we rescaled and moved it on import.
	    public Vector3 currModel_InverseTransformPoint(Vector3 worldPos){
	        if (o3d == null || o3d.currModelRootGO == null){ return worldPos; }
	        return o3d.currModelRootGO.transform.InverseTransformPoint(worldPos);
	    }


	    public IReadOnlyList<UDIM_Sector> _allKnownUdims{
	        get { 
	            var list = UDIMs_Helper._allKnownUdims;
	            if (list == null || list.Count == 0){ list = new List<UDIM_Sector>(){ new UDIM_Sector(0,0) }; }
	            return list;
	        }
	    }
	    public IReadOnlyList<UDIM_Sector> _allSelectedUdims => UDIMs_Helper._allSelectedUdims;


	    public IReadOnlyList<SD_3D_Mesh> meshes => o3d != null && o3d.meshes != null ? o3d.meshes : EmptyMeshes;
	    public IReadOnlyList<SD_3D_Mesh> selectedMeshes => o3d != null && o3d.selectedMeshes != null ? o3d.selectedMeshes : EmptyMeshes;
	    public IReadOnlyList<SD_3D_Mesh> nonSelectedMeshes => o3d != null && o3d.nonSelectedMeshes != null ? o3d.nonSelectedMeshes : EmptyMeshes;


	    public IReadOnlyList<Renderer> renderers => o3d != null && o3d.renderers != null ? o3d.renderers : EmptyRenderers;
	    public IReadOnlyList<Renderer> selectedRenderers => o3d != null && o3d.selectedRenderers != null ? o3d.selectedRenderers : EmptyRenderers;


	    //only valid inside the scope of our DoForIsolatedMeshes(). Cleared outside of it.
	    public IReadOnlyList<SD_3D_Mesh> isolatedMeshes => o3d != null && o3d.isolatedMeshes != null ? o3d.isolatedMeshes : EmptyMeshes;
	    public IReadOnlyList<Renderer> isolatedRenderers => o3d != null && o3d.isolatedRenderers != null ? o3d.isolatedRenderers : EmptyRenderers;


	    // Each mesh has an 16-bit integer that it generates during its Awake(). We can find all neeeded meshes, given their ids.
	    public List<SD_3D_Mesh> getMeshes_by_uniqueIDs(List<ushort> unique_ids){
	        if (o3d == null){ return new List<SD_3D_Mesh>(); }
	        return o3d.getMeshes_by_uniqueIDs(unique_ids);
	    }
    
	    public SD_3D_Mesh getMesh_byUniqueID(ushort unique_id){//returns null if not found
	        if (o3d == null || o3d.meshID_to_mesh == null){ return null; }
	        SD_3D_Mesh m = null;
	        o3d.meshID_to_mesh.TryGetValue(unique_id, out m);
	        return m;
	    }


	    // While this function is working, the 'isolatedMeshes' and 'isolatedRenderers' list become active.
	    // And are allowed to be can be accessed by anyone
	    public void DoForIsolatedMeshes( IReadOnlyList<SD_3D_Mesh> isolateAndEnable, Action doSomething ){
	        if (o3d == null){ return; }
	        o3d.DoForIsolatedMeshes(isolateAndEnable, doSomething);
	    }

	    public void DoForAllMeshes_EvenIfHidden( Action doSomething ){
	        if (o3d == null){ return; }
	        o3d.DoForAllMeshes_EvenIfHidden(doSomething);
	    }


	    //box that encapsulates all mesh renderers.
	    public Bounds GetTotalBounds_ofSelectedMeshes() => o3d != null ? o3d.GetTotalBounds_ofSelectedMeshes() : new Bounds();

	    /// <summary>Bounds of every loaded mesh (whole scene) — used to frame the full model, not just the selection.</summary>
	    public Bounds GetTotalBounds_ofAllMeshes() => o3d != null ? o3d.GetTotalBounds_ofAllMeshes() : new Bounds();

    /// <summary>
    /// Orbit/pan/zoom reference world point under the cursor.
    /// Priority:
    ///   1) <paramref name="vCam"/>'s ray hits a *selected* mesh's collider -> precise hit point.
    ///   2) Single-view only: any-active-camera ray (degenerates to one cam). Skipped in multi-view —
    ///      other columns' rays through the same UV hit a different asset and make MMB pan feel offset.
    ///   3) Mesh-ID composite -> surface point via owning camera only (not other cams / bounds steal).
    ///   4) Depth buffer + vCam unproject. ONLY in single-view (multi-view depth may be from another cam).
    ///   5) Focused mesh (from <see cref="GetManipulationTargetMesh"/>) bounds center.
    ///   6) Total selected bounds center.
    /// </summary>
	    public bool TryGetNavigationReferenceWorldPoint(View_UserCamera vCam, out Vector3 worldRef) {
		    worldRef = default;
		    if (MainViewport_UI.instance == null) { return false; }
		    bool isMultiView = UserCameras_MGR.instance != null
		                       && UserCameras_MGR.instance.numActiveViewCameras() > 1;

		    if (ClickSelect_Meshes_MGR.TryRaycastSelectedMeshUnderMainViewport(vCam, out var raySel, out var hitPt) && raySel != null) {
			    worldRef = hitPt;
			    return true;
		    }
		    // Multi-view: never borrow another column's ray — same UV + different pin shift lands on
		    // a different asset (MMB pan/dolly pivot offset "per character").
		    if (!isMultiView
		        && ClickSelect_Meshes_MGR.TryRaycastSelectedMeshUnder_AnyActiveViewCamera(out var rayAny, out var hitAny) && rayAny != null) {
			    worldRef = hitAny;
			    return true;
		    }
		    Vector2 vp = MainViewport_UI.instance.cursorMainViewportPos01;
		    ushort id = ClickSelect_Meshes_MGR.SampleMeshIdAtViewport01_static(vp);
		    if (id != 0) {
			    var m = getMesh_byUniqueID(id);
			    if (m != null) {
				    if (ClickSelect_Meshes_MGR.TryResolveWorldPointOnMeshUnderCursor(m, vCam, out worldRef, owningCameraOnly: isMultiView)) {
					    return true;
				    }
				    worldRef = m.bounds.center;
				    return true;
			    }
		    }
		    if (!isMultiView
		        && UserCameras_MGR.instance != null
		        && UserCameras_MGR.instance.TryGetWorldPoint_UnderMainViewportCursorDepth(vCam, out var depthPt)) {
			    worldRef = depthPt;
			    return true;
		    }
		    // Several characters selected but pointer not on a surface / id miss: frame the focused mesh, not the union blob.
		    var sel = selectedMeshes;
		    if (sel != null && sel.Count > 1) {
			    var focus = GetManipulationTargetMesh();
			    if (focus != null) {
				    worldRef = focus.bounds.center;
				    return true;
			    }
		    }
		    Bounds b = GetTotalBounds_ofSelectedMeshes();
		    if (b.size.sqrMagnitude < 1e-12f) { return false; }
		    worldRef = b.center;
		    return true;
	    }

	    /// <summary>Prefer this over <c>selectedMeshes[0]</c> when you need a single transform target and multiple submeshes may be selected.</summary>
	    public SD_3D_Mesh GetManipulationTargetMesh() {
		    var sel = selectedMeshes;
		    if (sel == null || sel.Count == 0) {
			    return null;
		    }
		    if (sel.Count == 1) {
			    return sel[0];
		    }
		    if (_manipulationFocusMesh != null && sel.Contains(_manipulationFocusMesh)) {
			    return _manipulationFocusMesh;
		    }
		    for (int i = 0; i < sel.Count; i++) {
			    if (sel[i] != null) return sel[i];
		    }
		    return null;
	    }

	    /// <summary>Sets the mesh that receives one-at-a-time transform when several are selected; no-op if <paramref name="m"/> is not in the current selection.</summary>
	    public void SetManipulationFocusMesh(SD_3D_Mesh m) {
		    if (m == null) {
			    _manipulationFocusMesh = null;
			    return;
		    }
	        if (o3d == null || o3d.selectedMeshes == null) return;
	        if (o3d.selectedMeshes.Contains(m)) {
			    _manipulationFocusMesh = m;
		    }
	    }



	    //keep_art_icons: preserve projections, textures etc. Useful if user wants to merely update the mesh.
	    public void ImportModel_via_Filepath( string filepath,  bool keep_art_icons=false, bool applyExportAxisBasis=true ){
	        if(!_importHelper.CanImportFile(filepath)){ return; }

	        {// NOTICE: we are doing it REGARDLESS of whether we keep the icons or whether we import distructively:
	         // this will help us if we swap out models.
	            ushort smallest_id = o3d.meshes.Count==0? (ushort)1 : o3d.meshes.Min(m=>m.unique_id);
	            SD_3D_Mesh_UniqueIDMaker.Reset_toExactNextID(smallest_id);
	        }
        
	        _importingInfo = new ModelsHandler_ImporingInfo(isKeep_Art2D_Icons: keep_art_icons, 
	                                                        isKeep_ArtBG_Icons: keep_art_icons, 
	                                                        isKeep_AO_Icons: keep_art_icons);
	        _importHelper.ImportModel_via_Filepath(filepath, applyExportAxisBasis);
	    }


	    void OnStartedImporting(){
	        // Project Load() sets KeepAllForProjectRestore() before TryLoad. User mesh import sets
	        // keep flags from keep_art_icons. Default (all false) is only for unexpected start.
	        _importingInfo = _importingInfo??new ModelsHandler_ImporingInfo();
	        Act_onWillLoadModel?.Invoke(_importingInfo);
	        // Do NOT Remove_CurrentModel here. Assimp / Init can still fail; wiping the scene first left
	        // users with an empty viewport and only an error toast. The import helper parks the live
	        // model, Init's the new root, then commits (destroys) or restores the park.
	    }

	    void OnImportModel_Done(bool isSuccess, GameObject loadedRoot){
	        _importingInfo = null;
	        Act_onImportComplete?.Invoke(isSuccess, loadedRoot);
	        if(!isSuccess){ return; }
         
	        for (int i = 0; i < o3d.meshes.Count; i++) {
	            var sm = o3d.meshes[i];
	            if (sm != null)
	                sm.TryChange_SelectionStatus(true, out bool isSuccessOut, isDeselectOthers:false);
	        }

	        Act_onImported?.Invoke(o3d.currModelRootGO);
	    }

	    GameObject _parkedModelRoot;
	    List<SD_3D_Mesh> _parkedMeshes;
	    List<Renderer> _parkedRenderers;

	    /// <summary>
	    /// Hide and unregister the live model without destroying it, so a failed Init can put it back.
	    /// </summary>
	    public void ParkCurrentModelForImportReplace() {
		    DiscardParkedModelForImportReplace();
		    if (o3d.currModelRootGO == null && o3d.meshes.Count == 0) return;

		    _parkedModelRoot = o3d.currModelRootGO;
		    _parkedMeshes = o3d.meshes.ToList();
		    _parkedRenderers = o3d.renderers.ToList();

		    o3d.meshes.Clear();
		    o3d.meshID_to_mesh.Clear();
		    o3d.renderers.Clear();
		    o3d.selectedMeshes.Clear();
		    o3d.nonSelectedMeshes.Clear();
		    o3d.selectedRenderers.Clear();
		    o3d.currModelRootGO = null;
		    _manipulationFocusMesh = null;
		    _udims_helper.Recalc_selected_UDIMS();

		    if (_parkedModelRoot != null)
			    _parkedModelRoot.SetActive(false);
	    }

	    /// <summary>Destroy the parked prior model after the replacement Init succeeded.</summary>
	    public void CommitParkedModelDiscard() {
		    DiscardParkedModelForImportReplace();
	    }

	    /// <summary>Put the parked model back after Assimp succeeded but Init failed.</summary>
	    public void RestoreParkedModelAfterFailedImport() {
		    if (_parkedModelRoot == null && (_parkedMeshes == null || _parkedMeshes.Count == 0))
			    return;

		    // Drop any partial new root Init may have attached before failing.
		    if (o3d.currModelRootGO != null && !ReferenceEquals(o3d.currModelRootGO, _parkedModelRoot)) {
			    var partialMeshes = o3d.meshes.ToList();
			    o3d.meshes.Clear();
			    o3d.meshID_to_mesh.Clear();
			    o3d.renderers.Clear();
			    o3d.selectedMeshes.Clear();
			    o3d.nonSelectedMeshes.Clear();
			    o3d.selectedRenderers.Clear();
			    foreach (SD_3D_Mesh m in partialMeshes) { m?.DestroySelf(); }
			    Destroy(o3d.currModelRootGO);
			    o3d.currModelRootGO = null;
		    }

		    o3d.currModelRootGO = _parkedModelRoot;
		    if (_parkedModelRoot != null)
			    _parkedModelRoot.SetActive(true);

		    o3d.meshes.Clear();
		    o3d.meshID_to_mesh.Clear();
		    o3d.renderers.Clear();
		    o3d.selectedMeshes.Clear();
		    o3d.nonSelectedMeshes.Clear();
		    o3d.selectedRenderers.Clear();

		    if (_parkedMeshes != null) {
			    foreach (SD_3D_Mesh m in _parkedMeshes) {
				    if (m == null) continue;
				    o3d.meshes.Add(m);
				    o3d.meshID_to_mesh[m.unique_id] = m;
				    o3d.nonSelectedMeshes.Add(m);
			    }
		    }
		    if (_parkedRenderers != null) {
			    foreach (Renderer r in _parkedRenderers) {
				    if (r != null) o3d.renderers.Add(r);
			    }
		    }

		    _parkedModelRoot = null;
		    _parkedMeshes = null;
		    _parkedRenderers = null;
		    _manipulationFocusMesh = null;
		    _udims_helper.Recalc_selected_UDIMS();
	    }

	    void DiscardParkedModelForImportReplace() {
		    if (_parkedMeshes != null) {
			    foreach (SD_3D_Mesh m in _parkedMeshes) { m?.DestroySelf(); }
			    _parkedMeshes = null;
		    }
		    if (_parkedModelRoot != null) {
			    Destroy(_parkedModelRoot);
			    _parkedModelRoot = null;
		    }
		    _parkedRenderers = null;
	    }

	    void Remove_CurrentModel(){ //the model along with all of its meshes.
	        DiscardParkedModelForImportReplace();
	        if (o3d == null || o3d.currModelRootGO == null){ return; }

	        var meshesCopy = o3d.meshes != null ? o3d.meshes.ToList() : new List<SD_3D_Mesh>();
	        o3d.meshes?.Clear();
	        o3d.meshID_to_mesh?.Clear();
	        o3d.renderers?.Clear();
	        o3d.selectedMeshes?.Clear();
	        o3d.nonSelectedMeshes?.Clear();
	        o3d.selectedRenderers?.Clear();
	        _manipulationFocusMesh = null;
	        _udims_helper?.Recalc_selected_UDIMS();

	        foreach (SD_3D_Mesh m in meshesCopy){  m?.DestroySelf();  }
	        Destroy(o3d.currModelRootGO); //not DestroyImmediate()
	        o3d.currModelRootGO = null;
	    }

	    void OnSelected_Mesh( SD_3D_Mesh mesh ){
	        if (mesh == null || o3d == null || o3d.selectedMeshes == null || o3d.selectedRenderers == null) return;
	        if(o3d.selectedMeshes.Contains(mesh)){ return; }
	        o3d.selectedMeshes.Add(mesh);
	        o3d.selectedRenderers.Add(mesh._meshRenderer);
	        o3d.nonSelectedMeshes?.Remove(mesh);
	        _udims_helper?.Add_to_selected_UDIMS(mesh);
	        _manipulationFocusMesh = mesh;
	    }

	    void OnDeselected_Mesh(SD_3D_Mesh mesh){
	        if (mesh == null || o3d == null || o3d.selectedMeshes == null) return;
	        o3d.selectedMeshes.Remove(mesh);
	        o3d.selectedRenderers?.Remove(mesh._meshRenderer);
	        if(o3d.nonSelectedMeshes != null && o3d.nonSelectedMeshes.Contains(mesh)==false){
	            o3d.nonSelectedMeshes.Add(mesh);
	        }//to avoid duplicates (sometimes there are duplicate invocations)
	        _udims_helper?.Recalc_selected_UDIMS();
	        if (_manipulationFocusMesh == mesh) {
		        _manipulationFocusMesh = o3d.selectedMeshes.Count > 0 ? o3d.selectedMeshes[0] : null;
	        }
	    }


	    //a mesh of the model. Other meshes will keep existing.
	    void OnWillDestroy_Mesh(SD_3D_Mesh mesh){
	        o3d.meshes.Remove(mesh);
	        o3d.meshID_to_mesh.Remove(mesh.unique_id);
	        o3d.renderers.Remove(mesh._meshRenderer);
	        bool wasFocus = (_manipulationFocusMesh == mesh);
	        o3d.selectedMeshes.Remove(mesh);
	        o3d.nonSelectedMeshes.Remove(mesh);
	        o3d.selectedRenderers.Remove(mesh._meshRenderer);
	        if (wasFocus) {
		        _manipulationFocusMesh = o3d.selectedMeshes.Count > 0 ? o3d.selectedMeshes[0] : null;
	        }
	        if(o3d.meshes.Count==0){ Remove_CurrentModel(); }
	        _udims_helper.Recalc_selected_UDIMS(); //MODIF already happens in OnDeselected_Mesh()?
	    }


	    public void ExportModel(System.Action<string> afterMeshWritten=null, System.Action onCancelledOrFailed=null){
	        if (_importHelper == null) {
		        onCancelledOrFailed?.Invoke();
		        return;
	        }
	        // Always re-export the live scene for interactive export so in-SPZ transforms/edits
	        // are not replaced by stale cached import bytes (headless .fbx path already does this).
	        if( o3d != null && o3d.currModelRootGO != null ){
		        _importHelper.SaveDefaultDoor_toFile(null, afterMeshWritten, onCancelledOrFailed);
		        return;
	        }
	        if (_importHelper._modelBytesCache != null){ 
	            _importHelper.SaveCachedMesh_toFile(null, afterMeshWritten, onCancelledOrFailed);
	        }else { 
	            _importHelper.SaveDefaultDoor_toFile(null, afterMeshWritten, onCancelledOrFailed);
	        }
	    }

	    public void ExportModelToPath( string absolutePath ){
		    if( _importHelper==null){ return; }
		    _importHelper.ExportModelToPath( absolutePath );
	    }

	    /// <summary>
	    /// Capture the live model at authoring scale and send it to the Blender SPZ GO loopback listener.
	    /// The fit-to-volume transform is restored even when serialization or transport fails.
	    /// </summary>
	    public bool TryStreamCurrentModelToBlender( string host, int port, bool useGzip, out int meshCount, out string error ){
		    meshCount = 0;
		    error = null;
		    if( o3d==null || o3d.currModelRootGO==null ){
			    error = "no current model";
			    return false;
		    }
		    bool undidFit = o3d.TryBeginFbxExportAuthoringScale( out var restoreScale );
		    try {
			    // FBX export pushes the Blender host basis first. The stream snapshots ExportAxisSettings
			    // directly, so without this it reuses whichever host last wrote the shared basis.
			    SpzGoHostPrefs.ApplyExportBasisToShared( SpzGoHosts.BlenderId );
			    if( !SpzGoMeshStream.TryBuildPacket(
				    o3d.currModelRootGO, useGzip, out byte[] packet, out meshCount, out error ) ){
				    return false;
			    }
			    return SpzGoMeshStream.TrySendPacket( host, port, packet, out error );
		    } finally {
			    if( undidFit ){
				    o3d.EndFbxExportAuthoringScale( restoreScale );
			    }
		    }
	    }

	    /// <summary>Import a mesh from a file (same as Load model). Returns false if busy or file invalid.</summary>
	    public bool TryImportModelFromFile( string absolutePath, bool applyExportAxisBasis = true ){
		    if( _importHelper==null || string.IsNullOrEmpty( absolutePath ) ){
			    return false;
		    }
		    if( ! _importHelper.CanImportFile( absolutePath ) ){
			    return false;
		    }
		    // Same keep=false as a user Load-model (wipe prior ART/UV gens). Skipping this left
		    // _importingInfo null and a stuck keep-all from project restore could retain old maps.
		    ImportModel_via_Filepath( absolutePath, keep_art_icons: false, applyExportAxisBasis: applyExportAxisBasis );
		    return true;
	    }

	    /// <summary>Optional sibling albedo for the next GO/DCC import (Assimp often misses .fbm maps).</summary>
	    public void SetPendingExchangeAlbedo( string path ) {
		    _importHelper?.SetPendingExchangeAlbedo( path );
	    }


	    public byte[] Get_3dModel_asBytes(out string mesh_extension_){
	        mesh_extension_ = null;
	        if (_importHelper == null) return null;
	        if (_importHelper._modelBytesCache != null){
	            mesh_extension_ = Path.GetExtension( _importHelper._modelBytesCache_filename );
	            return _importHelper._modelBytesCache.ToArray();//to make a copy
	        }else {
	            //dump our default door into file, and read the bytes from there:
	            string path = Directory.GetParent(Application.dataPath).FullName;
	                   path = Path.Combine(path, "door_temp.fbx");
	            // This temp write must not pollute _path_recentlyExported — GO export stamp
	            // verification prefers that path and would look beside door_temp.fbx.
	            string keepRecentlyExported = _importHelper._path_recentlyExported;
	            try {
		            _importHelper.SaveDefaultDoor_toFile(path);
	            } finally {
		            _importHelper.RestoreRecentlyExportedPath(keepRecentlyExported);
	            }
	            mesh_extension_ = "fbx";
	            if( !File.Exists( path ) ){
		            UnityEngine.Debug.LogWarning("[ModelsHandler_3D] Get_3dModel_asBytes: FBX was not written: " + path);
		            return null;
	            }
	            try { return File.ReadAllBytes(path); }
	            catch (Exception ex) {
	                UnityEngine.Debug.LogWarning("[ModelsHandler_3D] Get_3dModel_asBytes: " + ex.Message);
	                return null;
	            }
	        }
	    }


	    public void Save( StableProjectorz_SL spz ){
	        if (spz == null) return;
	        spz.modelsHandler3D = new ModelsHandler_3D_SL();
	        if (o3d == null) {
	            _importHelper?.Save(spz);
	            return;
	        }
        
	        spz.modelsHandler3D.currModelRoot_scaleAfterImport = o3d.currModelRoot_scaleAfterImport;

	        // Persist model orientation so load does not depend on the current import convention.
	        // (mesh files carry no Unity rotation; leaving this null marks a legacy project.)
	        if( o3d.currModelRootGO != null ){
		        Vector3 e = o3d.currModelRootGO.transform.localEulerAngles;
		        spz.modelsHandler3D.currModelRoot_rotationEuler = new float[]{ e.x, e.y, e.z };
	        }

	        spz.modelsHandler3D.selectedMeshes = new List<ushort>();
	        if (o3d.selectedMeshes != null)
	        foreach (SD_3D_Mesh m in o3d.selectedMeshes){
	            if (m == null) continue;
	            spz.modelsHandler3D.selectedMeshes.Add( m.unique_id );
	        }
	        spz.modelsHandler3D.meshes = new List<SD_3D_Mesh_SL>();
	        if (o3d.meshes != null)
	        for(int i=0; i<o3d.meshes.Count; ++i){
	            if (o3d.meshes[i] == null) continue;
	            var meshSL = new SD_3D_Mesh_SL();
	            o3d.meshes[i].Save( meshSL );
	            spz.modelsHandler3D.meshes.Add(meshSL);
	        }
	        _importHelper.Save(spz);
	    }


	    public bool Load( StableProjectorz_SL sl ){
	        if (sl.modelsHandler3D == null) return true;
	        // Must be set before TryLoad: Assimp start is a later frame, after GenData + ART icons
	        // have already been restored. Keep=false would dispose them (empty ART tab, white mesh).
	        _importingInfo = ModelsHandler_ImporingInfo.KeepAllForProjectRestore();
	        return _importHelper.TryLoad(sl.modelsHandler3D, sl.filepath_dataDir, out _);
	    }


	    void Awake(){
	        if(instance != null){ DestroyImmediate(this.gameObject); return; }
	        instance = this;
	        SD_3D_Mesh.Act_OnWillDestroyMesh += OnWillDestroy_Mesh;
	        SD_3D_Mesh.Act_OnMeshSelected   += OnSelected_Mesh;
	        SD_3D_Mesh.Act_OnMeshDeselected += OnDeselected_Mesh;
	        _importHelper._Act_onStartedImporting += OnStartedImporting;
	        _importHelper._Act_onImportComplete += OnImportModel_Done;
	    }


	    void OnDestroy(){
	        Remove_CurrentModel();
	        SD_3D_Mesh.Act_OnWillDestroyMesh -= OnWillDestroy_Mesh;
	        SD_3D_Mesh.Act_OnMeshSelected   -= OnSelected_Mesh;
	        SD_3D_Mesh.Act_OnMeshDeselected -= OnDeselected_Mesh;

	        if(_importHelper != null){ 
	            _importHelper._Act_onStartedImporting -= OnStartedImporting;
	            _importHelper._Act_onImportComplete -= OnImportModel_Done;
	        }
	    }

	}
}//end namespace
