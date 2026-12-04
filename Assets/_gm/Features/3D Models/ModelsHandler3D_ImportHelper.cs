using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;
using System;
using SimpleFileBrowser;

namespace spz {

	//assistant-object, which helps our 'ModelsHandler_3D' to bring a 3d model into the project.
	public class ModelsHandler3D_ImportHelper : MonoBehaviour{
	    static bool IsFbxPath(string path){
		    if(string.IsNullOrEmpty(path)){ return false; }
		    string ext = Path.GetExtension(path);
		    return string.Equals(ext, ".fbx", StringComparison.OrdinalIgnoreCase);
	    }


	    [SerializeField] UDIMs_Helper _udims_helper;
	    [SerializeField] Objs3D_Container o3d;
	    [SerializeField] ModelsHandler_SaveFBX_Helper _saveFBX_helper;
	    GameObject _latestSuccessRoot = null;

	    //used when loading the project from a save file.
	    ModelsHandler_3D_SL _modelsHandler_SL = null;

	    // We remember raw bytes structure, if user loads mesh from file.
	    // Later on, if we decide to save project, we'll just dump these bytes into needed location.
	    // without having to convert our unity meshes into the needed format.
	    public byte[] _modelBytesCache { get; private set; } = null;
	    public string _modelBytesCache_filename { get; private set; } = "";
	    byte[] _pendingModelBytes;
	    string _pendingModelBytesName;
	    public bool _isImportingModel { get; private set; } = false;
	    /// <summary>Result of the most recently finished import (false if never imported or last run failed).</summary>
	    public bool _lastImportSucceeded { get; private set; } = false;
	    public string _path_recentlyExported { get; private set; } = "";
	    string _path_recentlyImported = "";
	    string _path_pendingAlbedo = "";
	    /// <summary>
	    /// Handshake PNG captured for the import that is now running. Set at import start from
	    /// <see cref="_path_pendingAlbedo"/>, then the pending field is cleared so a later mesh cannot
	    /// inherit the previous albedo.
	    /// </summary>
	    string _albedoForThisImport = "";

	    /// <summary>
	    /// Blender POST /meshes/import may send a sibling PNG Assimp will not bind. Load it in
	    /// <see cref="CreateImportedTextures"/> as UV albedo.
	    /// </summary>
	    public void SetPendingExchangeAlbedo(string path) {
		    _path_pendingAlbedo = path ?? "";
	    }

	    /// <summary>
	    /// Consume the handshake PNG for this run only. Drop last run's captured path so a stuck
	    /// import or a file-dialog load cannot stamp the previous mesh's albedo onto the new one.
	    /// FastPath must call <see cref="SetPendingExchangeAlbedo"/> immediately before import.
	    /// </summary>
	    void BeginImportTextureState() {
		    _albedoForThisImport = _path_pendingAlbedo ?? "";
		    _path_pendingAlbedo = "";
	    }

	    void ClearImportTextureState() {
		    _path_pendingAlbedo = "";
		    _albedoForThisImport = "";
	    }

	    /// <summary>Clears the last dialog/to-path export path so cancel cannot inherit a prior success.</summary>
	    public void ClearRecentlyExportedPath() {
		    _path_recentlyExported = "";
	    }

	    /// <summary>Restore after internal temp writes (e.g. door_temp.fbx) so GO stamp checks keep the real export path.</summary>
	    public void RestoreRecentlyExportedPath( string path ) {
		    _path_recentlyExported = path ?? "";
	    }

	    public Action _Act_onStartedImporting{ get; set; } = null;// isSuccess,What.
	    public Action<bool, GameObject> _Act_onImportComplete { get; set; } = null;// isSuccess,What.
    

	    public bool CanImportFile(string filepath){
	        if (!File.Exists(filepath)){
	            Viewport_StatusText.instance?.ShowStatusText("3d-model file doesn't exist.", false, 1.5f, false);
	            return false;  
	        }
	        return !_isImportingModel;
	    }


	    /// <param name="applyExportAxisBasis">
	    /// False when SPZ is restoring geometry it already owns (project load, the built-in default
	    /// model). Those read the original mesh bytes back off disk, so applying the current EXPORT
	    /// axis preference would let a UI toggle change the shape of an already-saved project.
	    /// </param>
	    public void ImportModel_via_Filepath( string filepath, bool applyExportAxisBasis = true ){

	        if (_isImportingModel) {
		        Debug.LogWarning("[ModelsHandler3D_ImportHelper] ImportModel_via_Filepath refused — already importing.");
		        return;
	        }
	        if (!File.Exists(filepath)) {
		        OnError("3d-model file doesn't exist: " + filepath);
		        return;
	        }

	        // Clear prior success so deferred RPC cannot treat a failed new import as OK.
	        _lastImportSucceeded = false;
	        _isImportingModel = true;
	        _path_recentlyImported = filepath;
	        BeginImportTextureState();

	        // Read the file BEFORE announcing the start / parking the model: the start callback used
	        // to remove the scene model, and a locked exchange FBX is common. Bytes must be in hand
	        // first; Assimp runs in the coroutine before any destructive replace.
	        // The read itself is off the main thread so a large FBX does not freeze the UI.
	        // Assimp starts only after that read succeeds, so a locked file never parses a
	        // different snapshot than the bytes we keep for export. The cache is published
	        // only after Init accepts the mesh.
	        byte[] readBytes = null;
	        Exception readError = null;
	        string readName = Path.GetFileName(filepath);
	        var readThread = new Thread(() => {
		        try {
			        readBytes = File.ReadAllBytes(filepath);
		        } catch (Exception e) {
			        readError = e;
		        }
	        });
	        readThread.IsBackground = true;
	        readThread.Start();

	        // _isImportingModel is already true. If StartCoroutine refuses because this helper's
	        // GameObject is inactive, no ImportRoutine ever runs to clear it.
	        try {
		        long fileBytes = new FileInfo(filepath).Length;
		        string sizeNote = fileBytes >= 64L * 1024L * 1024
			        ? $" ({fileBytes / (1024L * 1024L)} MB)"
			        : "";
		        Viewport_StatusText.instance?.ShowStatusText(
			        $"Importing {readName}{sizeNote}...", false, fileBytes >= 64L * 1024L * 1024 ? 120f : 15f, true);
		        // Inactive helpers log and return null; they do not throw. Without this, the flag
		        // stays set and every later import is refused until the editor restarts.
		        var importRoutine = StartCoroutine(ImportRoutine(filepath, applyExportAxisBasis, readThread,
			        () => readBytes, () => readError, readName));
		        if (importRoutine == null)
			        OnError("Could not start the import: the import helper is inactive");
	        } catch (Exception e) {
		        OnError("Could not start the import: " + e.Message);
		        return;
	        }
	    }

	    IEnumerator ImportRoutine(string filepath, bool applyExportAxisBasis, Thread readThread,
		    Func<byte[]> readBytes, Func<Exception> readError, string readName)
	    {
	        // Using our custom AssimpLoader wrapper (AssimpNetter)
	        AssimpLoader loader = new AssimpLoader();
	        GameObject loadedGo = null;
	        string error = "";

	        yield return null; // Wait one frame to allow UI to update (show status text)

	        while (readThread.IsAlive) yield return null;
	        readThread.Join();
	        Exception bytesError = readError();
	        if (bytesError != null) {
		        OnError("Could not read file: " + bytesError.Message);
		        yield break;
	        }
	        // Hold the bytes until Init accepts the mesh. A failed import must keep the previous
	        // cache, which still matches the model left in the scene.
	        _pendingModelBytes = readBytes();
	        _pendingModelBytesName = readName;

	        yield return loader.Load(filepath, applyExportAxisBasis, (go, err) => {
		        loadedGo = go;
		        error = err ?? "";
	        });

	        if(loadedGo == null){
	            // Current model was never parked/removed — fail closed with the scene intact.
	            OnError(string.IsNullOrEmpty(error) ? "Assimp returned no mesh root" : error);
	            yield break;
	        }

	        // Announce start only after Assimp succeeded (icon clear / WillLoadModel). Park+Init follows.
	        try {
		        _Act_onStartedImporting?.Invoke();
	        } catch (Exception e) {
		        Destroy(loadedGo);
		        OnError("Could not start the import: " + e.Message);
		        yield break;
	        }

	        OnSuccess_AcceptModel(loadedGo);
	    }


	    void OnError(string errorMsg){
	        string statusMsg = $"Importing failed.\nError: {errorMsg}";
	        Viewport_StatusText.instance?.ShowStatusText(statusMsg, false, 15, true);
	        Resources.UnloadUnusedAssets();
	        _pendingModelBytes = null;
	        // Never leave a deferred project-load SL attached to a failed/aborted import —
	        // the next successful import would otherwise apply the wrong mesh metadata.
	        _modelsHandler_SL = null;
	        _lastImportSucceeded = false;
	        _isImportingModel = false;
	        ClearImportTextureState();
	        _Act_onImportComplete?.Invoke(false, null);
	    }


	    void OnSuccess_AcceptModel( GameObject loadedRoot ){
        
	        Resources.UnloadUnusedAssets();
	        if(loadedRoot == null){
		        _modelsHandler_SL = null;
		        _lastImportSucceeded = false;
		        _isImportingModel = false;
		        ClearImportTextureState();
		        _Act_onImportComplete?.Invoke(false, null);
		        return;
	        }

	        //set to true again even if was already true (method might have been called separately)
	        _isImportingModel = true;
	        _latestSuccessRoot = loadedRoot;

	        var mh = ModelsHandler_3D.instance;
	        mh?.ParkCurrentModelForImportReplace();

	        bool success;
	        try {
		        success = o3d.Init(loadedRoot);
	        } catch (Exception ex) {
		        Debug.LogError("[ModelsHandler3D_ImportHelper] Init failed: " + ex.Message);
		        mh?.RestoreParkedModelAfterFailedImport();
		        Destroy(loadedRoot);
		        OnError("Model Init failed: " + ex.Message);
		        return;
	        }
	        if(!success){
		        _pendingModelBytes = null;
		        mh?.RestoreParkedModelAfterFailedImport();
		        Destroy(loadedRoot);
		        _modelsHandler_SL = null;
		        _lastImportSucceeded = false;
		        _isImportingModel = false;
		        ClearImportTextureState();
		        _Act_onImportComplete?.Invoke(false, null);
		        Viewport_StatusText.instance?.ShowStatusText("Importing failed.\nError: Model Init returned false", false, 15, true);
		        return;
	        }

	        if (_pendingModelBytes != null) {
		        _modelBytesCache = _pendingModelBytes;
		        _modelBytesCache_filename = _pendingModelBytesName ?? "";
		        _pendingModelBytes = null;
	        }

	        mh?.CommitParkedModelDiscard();

	        // Bind per-part albedos and, when several 0–1 maps would overlap, park them on
	        // separate UDIM tiles *before* the UV scan so accumulation slices match.
	        try {
		        if (_modelsHandler_SL == null)
			        BindExchangeAlbedosBeforeUdimScan(loadedRoot);
	        } catch (Exception ex) {
		        Debug.LogError("[ModelsHandler3D_ImportHelper] albedo/UDIM layout failed: " + ex.Message);
	        }

	        try {
		        _udims_helper.Init_FindAll_UDIMs( o3d.meshes, (pcnt01)=>OnUDIMsProgress01(pcnt01, loadedRoot) );
	        } catch (Exception ex) {
		        Debug.LogError("[ModelsHandler3D_ImportHelper] UDIM scan failed: " + ex.Message);
		        // The mesh is already committed. OnError would tell listeners the import failed
		        // and leave the new model in the scene with the lock cleared as a failure.
		        try {
			        OnUDIMsProgress01(1f, loadedRoot);
		        } catch (Exception ex2) {
			        Debug.LogException(ex2);
			        if (_isImportingModel)
				        OnImportComplete();
			        ClearImportTextureState();
		        }
	        }
	    }


	    void OnUDIMsProgress01(float progress01, GameObject rootObj ){
	        Viewport_StatusText.instance?.ShowStatusText($"Scanning UVs. Progress: {progress01}", false, 2.5f, false);
	        if(progress01<1.0){ return; }

	        // Capture before OnImportComplete() nulls _modelsHandler_SL. Project restore already has
	        // ART/UV/AO gens from JSON; pulling Assimp material maps would add a white albedo overlay
	        // and/or duplicate icons.
	        bool isProjectRestore = _modelsHandler_SL != null;
	        try {
		        if (o3d != null && o3d.meshes != null) {
			        for (int i = 0; i < o3d.meshes.Count; i++) {
				        var sm = o3d.meshes[i];
				        if (sm != null)
					        sm.TryChange_SelectionStatus(true, out bool isSuccess);
			        }
		        }
		        OnImportComplete();
		        if (!isProjectRestore)
			        CreateImportedTextures(rootObj); //AFTER the onComplete callbacks
	        } catch (Exception ex) {
		        Debug.LogError("[ModelsHandler3D_ImportHelper] import finish failed: " + ex.Message);
		        _isImportingModel = false;
	        } finally {
		        ClearImportTextureState();
	        }
	    }


	    void OnImportComplete(){
	        if(_modelsHandler_SL!=null){  ModelLoaded_complete_ProjectLoad(); }

	        string msg  = "Model loaded successfuly. Press 'F' to focus on it.";
	        float dur = 3f;
	        if (o3d.scaleWasTooLarge_duringImport){
	            msg += " <b>\nBut its scale/units are massive ..or you have distant objects/polygons," +
	                   " inside the FBX.\nIf any camera/rendering issues, or Depth is white" +
	                   " - resize in your 3d software before exporting</b>";
	            dur = 16;
	        }

	        int numUdims = UDIMs_Helper._allKnownUdims.Count;
	        if (numUdims > 1){
	            msg += $"\nUV outside [0,1] range, so using them as {numUdims} UDIMs." +
	                   $"\n<b>Careful:  {numUdims} udims = {numUdims} projectors every Gen Art.  (more VRAM, lower FPS)</b>";
	            dur = 9;
	        }

	        Viewport_StatusText.instance?.ShowStatusText(msg, false, dur, false);
	        _lastImportSucceeded = true;
	        _isImportingModel = false;
	        _Act_onImportComplete?.Invoke(true, _latestSuccessRoot);
	    }


	    void BindExchangeAlbedosBeforeUdimScan(GameObject rootObj) {
		    if (rootObj == null) return;
		    var diffuse = new List<Texture2D>();
		    var scanned = new HashSet<Texture>();
		    CollectRendererAlbedos(rootObj, diffuse, scanned, null);
	    // Always scan both the handshake PNG folder and the FBX folder. Stopping after Assimp
	    // found one map skipped `{stem}__Object.png` / `.fbm` files and left every part on 0–1.
	    var loadedPaths = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
	    TryLoadAllSiblingExchangeAlbedos(_albedoForThisImport, diffuse, scanned, loadedPaths);
	    TryLoadAllSiblingExchangeAlbedos(_path_recentlyImported, diffuse, scanned, loadedPaths);
		    ApplyMatchedAlbedosToImportedRenderers(rootObj, diffuse);
		    LayoutEachImportObjectOntoOwnUdimTiles();
	    }

	    void CreateImportedTextures(GameObject rootObj){
	        var diffuse = new List<Texture2D>();
	        var normal = new List<Texture2D>();
	        var scannedTextures = new HashSet<Texture>();
	        if (rootObj == null) return;

	        CollectRendererAlbedos(rootObj, diffuse, scannedTextures, normal);

        var loadedPaths = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        TryLoadAllSiblingExchangeAlbedos(_albedoForThisImport, diffuse, scannedTextures, loadedPaths);
        TryLoadAllSiblingExchangeAlbedos(_path_recentlyImported, diffuse, scannedTextures, loadedPaths);
	        for (int i = diffuse.Count - 1; i >= 0; --i) {
		        if (IsPlaceholderAssimpTexture(diffuse[i]))
			        diffuse.RemoveAt(i);
	        }
	        if (diffuse.Count == 0)
		        Debug.LogWarning("[ModelsHandler3D_ImportHelper] import had no albedo (pending='"
		                         + _albedoForThisImport + "' mesh='" + _path_recentlyImported + "')");

	        ApplyMatchedAlbedosToImportedRenderers(rootObj, diffuse);

	        List<Texture2D> genAlbedos;
	        List<UDIM_Sector> genUdims;
	        BuildGenDataAlbedosFromMeshes(diffuse, out genAlbedos, out genUdims);
	        if (genAlbedos != null && genAlbedos.Count > 0) {
	            var made = GenData2D_Maker.make_ImportedCustomImages(
		            GenerationData_Kind.UvTextures_FromFile, genAlbedos, genUdims);
	            if (made == null)
		            Debug.LogWarning("[ModelsHandler3D_ImportHelper] UV albedo loaded but GenData was not created");
	        }
	        // Normals use the same tile-aligned, per-object claim as albedo. The old positional list
	        // (renderer scan order, no UDIM sectors) shifted every later normal one slot when a
	        // part had no normal, and landed them on the wrong tile for multi-object imports.
	        for (int i = normal.Count - 1; i >= 0; --i) {
		        if (IsPlaceholderAssimpTexture(normal[i])) normal.RemoveAt(i);
	        }
	        if (normal.Count > 0) {
	            BuildGenDataNormalsFromMeshes(normal, out List<Texture2D> genNormals, out List<UDIM_Sector> genNormalUdims);
	            if (genNormals != null && genNormals.Count > 0)
		            GenData2D_Maker.make_ImportedCustomImages(GenerationData_Kind.UvNormals_FromFile, genNormals, genNormalUdims);
	        }
	    }

	    /// <summary>
	    /// Per-object normal slices. Each mesh claims its own <c>_BumpMap</c> at its occupied tile
	    /// (same rule as albedo); leftover normals fill remaining known tiles in scan order.
	    /// </summary>
	    void BuildGenDataNormalsFromMeshes(List<Texture2D> fallback, out List<Texture2D> textures,
		    out List<UDIM_Sector> udims) {
		    var meshClaims = new List<KeyValuePair<int, Texture2D>>();
		    if (o3d != null && o3d.meshes != null) {
			    for (int i = 0; i < o3d.meshes.Count; i++) {
				    var sm = o3d.meshes[i];
				    if (sm == null) continue;
				    Texture2D tex = BumpTexture2D(sm._meshRenderer);
				    if (tex == null) continue;
				    meshClaims.Add(new KeyValuePair<int, Texture2D>(MariTileForImportedMesh(sm), tex));
			    }
		    }
		    BuildTileAlignedNormalSlices(UDIMs_Helper._allKnownUdims, meshClaims, fallback, out textures, out udims);
	    }

	    /// <summary>
	    /// Tile-aligned normal slices. Placeholder for untextured tiles is a flat tangent-space
	    /// normal (0.5, 0.5, 1), not transparent black, so an empty tile doesn't bend light.
	    /// </summary>
	    public static void BuildTileAlignedNormalSlices(
		    IReadOnlyList<UDIM_Sector> known,
		    IReadOnlyList<KeyValuePair<int, Texture2D>> meshClaims,
		    IReadOnlyList<Texture2D> fallback,
		    out List<Texture2D> textures, out List<UDIM_Sector> udims) {
		    BuildTileAlignedAlbedoSlices(known, meshClaims, fallback, MakeFlatNormalPlaceholder,
			    out textures, out udims);
	    }

	    static Texture2D MakeFlatNormalPlaceholder(Texture2D exemplar) {
		    int w = exemplar != null ? Mathf.Max(1, exemplar.width) : 4;
		    int h = exemplar != null ? Mathf.Max(1, exemplar.height) : 4;
		    var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
		    var px = new Color32[w * h];
		    var flat = new Color32(128, 128, 255, 255);
		    for (int i = 0; i < px.Length; i++) px[i] = flat;
		    tex.SetPixels32(px);
		    tex.Apply(false, false);
		    tex.name = "spz_udim_flat_normal";
		    return tex;
	    }

	    static Texture2D BumpTexture2D(Renderer r) {
		    if (r == null) return null;
		    var mats = r.sharedMaterials;
		    if (mats == null) return null;
		    for (int i = 0; i < mats.Length; i++) {
			    var mat = mats[i];
			    if (mat == null || !mat.HasProperty("_BumpMap")) continue;
			    if (mat.GetTexture("_BumpMap") is Texture2D t2d && !IsPlaceholderAssimpTexture(t2d))
				    return t2d;
		    }
		    return null;
	    }

	    void CollectRendererAlbedos(GameObject rootObj, List<Texture2D> diffuse, HashSet<Texture> scanned,
		    List<Texture2D> normal) {
		    Renderer[] renderers = rootObj.GetComponentsInChildren<Renderer>(true);
		    foreach (var r in renderers) {
			    if (r == null) continue;
			    foreach (var mat in r.sharedMaterials) {
				    if (mat == null) continue;
				    Texture albedoTex = null;
				    if (mat.HasProperty("_MainTex"))
					    albedoTex = mat.mainTexture;
				    if (albedoTex == null && mat.HasProperty("_BaseMap"))
					    albedoTex = mat.GetTexture("_BaseMap");
				    if (albedoTex is Texture2D albedo2d && !scanned.Contains(albedoTex)
				        && !IsPlaceholderAssimpTexture(albedo2d)) {
					    diffuse.Add(albedo2d);
					    scanned.Add(albedoTex);
				    }
				    if (normal != null && mat.HasProperty("_BumpMap")) {
					    Texture bumpTex = mat.GetTexture("_BumpMap");
					    if (bumpTex is Texture2D bump2d && !scanned.Contains(bumpTex)) {
						    normal.Add(bump2d);
						    scanned.Add(bumpTex);
					    }
				    }
			    }
		    }
	    }

    void BuildGenDataAlbedosFromMeshes(List<Texture2D> fallback, out List<Texture2D> textures,
	    out List<UDIM_Sector> udims) {
	    var meshClaims = new List<KeyValuePair<int, Texture2D>>();
	    if (o3d != null && o3d.meshes != null) {
		    for (int i = 0; i < o3d.meshes.Count; i++) {
			    var sm = o3d.meshes[i];
			    if (sm == null) continue;
		    // Named sidecars win over a shared handshake already on the material —
		    // otherwise every tile stores the first object's map.
		    Texture2D tex = MatchAlbedoForRenderer(sm._meshRenderer, fallback);
		    if (tex == null)
			    tex = AlbedoTexture2D(sm._meshRenderer);
			    if (tex == null) continue;
			    meshClaims.Add(new KeyValuePair<int, Texture2D>(MariTileForImportedMesh(sm), tex));
		    }
	    }
	    BuildTileAlignedAlbedoSlices(UDIMs_Helper._allKnownUdims, meshClaims, fallback,
		    MakeTransparentAlbedoPlaceholder, out textures, out udims);
    }

    /// <summary>
    /// Order imported albedos into exactly one slice per KNOWN UDIM tile, in
    /// <see cref="UDIMs_Helper._allKnownUdims"/> order. The viewport blit
    /// (Objects_Renderer_MGR.ApplyUvTexture) is positional — source slice i lands on known
    /// tile i — so a compacted list, or a numbered map dealt by scan order, shows the right
    /// texture on 1001 but a shifted/misaligned one on every later UDIM island.
    /// Tile claims, strongest first: an explicit UDIM number in the file name ("tex.1002"),
    /// then each mesh's own bound/matched map at its lowest occupied tile, then leftover
    /// files in scan order. Untextured known tiles get a transparent placeholder so the
    /// slice count still matches the accumulation array instead of pulling later maps over.
    /// </summary>
    public static void BuildTileAlignedAlbedoSlices(
	    IReadOnlyList<UDIM_Sector> known,
	    IReadOnlyList<KeyValuePair<int, Texture2D>> meshClaims,
	    IReadOnlyList<Texture2D> fallback,
	    Func<Texture2D, Texture2D> makePlaceholderFrom,
	    out List<Texture2D> textures, out List<UDIM_Sector> udims) {
	    textures = new List<Texture2D>();
	    udims = null;
	    var byTile = new SortedDictionary<int, Texture2D>();
	    var used = new HashSet<Texture>();

	    // 1) Explicit tile number in the filename wins: "tex.1002"/"tex_1002" must land on
	    //    1002 wherever the folder scan happened to place it. Only honor tiles the mesh
	    //    actually occupies, so resolution stamps like "albedo_1024x1024" can't claim one.
	    if (fallback != null) {
		    for (int i = 0; i < fallback.Count; i++) {
			    Texture2D tex = fallback[i];
			    if (tex == null || used.Contains(tex)) continue;
			    if (!UDIMs_Helper.TryExtract_UDIM_fromName(tex.name, out UDIM_Sector named)) continue;
			    int mari = named.ToInt();
			    if (!IsKnownMariTile(known, mari) || byTile.ContainsKey(mari)) continue;
			    byTile.Add(mari, tex);
			    used.Add(tex);
		    }
	    }
	    // 2) Each mesh's own albedo claims its lowest occupied tile. A shared material map may
	    //    legitimately serve several parked objects, so reuse across tiles stays allowed here.
	    if (meshClaims != null) {
		    for (int i = 0; i < meshClaims.Count; i++) {
			    Texture2D tex = meshClaims[i].Value;
			    int mari = meshClaims[i].Key;
			    if (tex == null || byTile.ContainsKey(mari)) continue;
			    byTile.Add(mari, tex);
			    used.Add(tex);
		    }
	    }
	    // 3) Leftover files fill the remaining known tiles in scan order.
	    if (fallback != null && known != null) {
		    int next = 0;
		    for (int t = 0; t < known.Count; t++) {
			    int mari = known[t].isNonDefault ? known[t].ToInt() : 1001;
			    if (byTile.ContainsKey(mari)) continue;
			    while (next < fallback.Count && (fallback[next] == null || used.Contains(fallback[next])))
				    next++;
			    if (next >= fallback.Count) break;
			    byTile[mari] = fallback[next];
			    used.Add(fallback[next]);
			    next++;
		    }
	    }
	    if (byTile.Count == 0) {
		    if (fallback != null && fallback.Count > 0 && fallback[0] != null)
			    textures.Add(fallback[0]);
		    return;
	    }
	    bool singleTile = known == null || known.Count <= 1;
	    if (singleTile) {
		    foreach (var kvp in byTile) textures.Add(kvp.Value);
		    return; // udims stays null — one slice on the default tile, as before.
	    }
	    // 4) One slice per KNOWN tile, in known order — never a compacted list. A missing tile
	    //    must not pull every later map one slice over on the positional blit.
	    udims = new List<UDIM_Sector>();
	    Texture2D blank = null;
	    for (int t = 0; t < known.Count; t++) {
		    UDIM_Sector sector = known[t];
		    int mari = sector.isNonDefault ? sector.ToInt() : 1001;
		    Texture2D tex;
		    if (!byTile.TryGetValue(mari, out tex) || tex == null) {
			    if (blank == null) {
				    Texture2D exemplar = null;
				    foreach (var kvp in byTile) {
					    if (kvp.Value != null) { exemplar = kvp.Value; break; }
				    }
				    blank = makePlaceholderFrom != null ? makePlaceholderFrom(exemplar) : exemplar;
			    }
			    tex = blank;
		    }
		    textures.Add(tex);
		    udims.Add(sector);
	    }
    }

    public static bool IsKnownMariTile(IReadOnlyList<UDIM_Sector> known, int mari) {
	    if (known == null) return false;
	    for (int i = 0; i < known.Count; i++) {
		    int t = known[i].isNonDefault ? known[i].ToInt() : 1001;
		    if (t == mari) return true;
	    }
	    return false;
    }

    /// <summary>
    /// Fully transparent stand-in for a known UDIM tile that no imported image claimed.
    /// Alpha 0 contributes nothing in the masked blit, so the tile stays unpainted while
    /// later tiles keep their correct slice. Sized like the real maps: the list's first
    /// entry sets the texture-array dimensions, so a tiny placeholder there would shrink
    /// every tile's import resolution.
    /// </summary>
    static Texture2D MakeTransparentAlbedoPlaceholder(Texture2D exemplar) {
	    int w = exemplar != null ? Mathf.Max(1, exemplar.width) : 4;
	    int h = exemplar != null ? Mathf.Max(1, exemplar.height) : 4;
	    var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
	    var px = new Color32[w * h];
	    tex.SetPixels32(px); // default Color32 is (0,0,0,0) — fully transparent
	    tex.Apply(false, false);
	    tex.name = "spz_udim_empty_tile";
	    return tex;
    }

	    /// <summary>
	    /// Tile this mesh actually occupies after UV layout + UDIM scan — not the unshifted
	    /// handshake offset, which left every sidecar on 1001.
	    /// </summary>
	    public static int MariTileForImportedMesh(SD_3D_Mesh sm) {
		    if (sm == null) return 1001;
		    var sectors = sm._udimSectors;
		    if (sectors != null && sectors.Count > 0) {
			    int min = int.MaxValue;
			    for (int i = 0; i < sectors.Count; i++) {
				    int v = sectors[i].isNonDefault ? sectors[i].ToInt() : 1001;
				    if (v < min) min = v;
			    }
			    if (min != int.MaxValue) return min;
		    }
		    var occ = new HashSet<int>();
		    CollectOccupiedMariTiles(sm._sharedMesh, occ);
		    if (occ.Count > 0) {
			    int min = int.MaxValue;
			    foreach (int t in occ)
				    if (t < min) min = t;
			    return min;
		    }
		    Vector2 tile = sm.exchangeUvTileOffset;
		    return 1001 + Mathf.RoundToInt(tile.x) + 10 * Mathf.RoundToInt(tile.y);
	    }

	    /// <summary>
	    /// One GO/FBX import: each mesh (Assimp submesh / UDIM island) gets its own Mari tile
	    /// before <see cref="UDIMs_Helper"/> scans UV0. Grain is the mesh, not the Blender object —
	    /// one object with three 0–1 materials used to collapse into a single group and skip
	    /// every island after 1001.
	    /// </summary>
	    void LayoutEachImportObjectOntoOwnUdimTiles() {
		    if (o3d == null || o3d.meshes == null) return;
		    Transform root = o3d.currModelRootGO != null ? o3d.currModelRootGO.transform : null;
		    LayoutEachImportObjectOntoOwnUdimTiles(o3d.meshes, root);
	    }

	    public static void LayoutEachImportObjectOntoOwnUdimTiles(IList<SD_3D_Mesh> meshes, Transform importRoot) {
		    if (meshes == null || meshes.Count == 0) return;

		    var occupied = new List<HashSet<int>>(meshes.Count);
		    for (int i = 0; i < meshes.Count; i++) {
			    var set = new HashSet<int>();
			    Mesh mesh = meshes[i] != null ? meshes[i]._sharedMesh : null;
			    CollectOccupiedMariTiles(mesh, set);
			    occupied.Add(set);
		    }

		    int[] assigned = AssignMariTilesForObjectOccupancy(occupied, UDIMs_Helper.MAX_NUM_UDIMS);
		    if (assigned == null || assigned.Length != meshes.Count) return;

		    // Tiles already claimed by any object: native islands plus every assignment so far.
		    var used = new HashSet<int>();
		    for (int i = 0; i < occupied.Count; i++) {
			    foreach (int t in occupied[i]) used.Add(t);
			    if (assigned[i] >= 1001) used.Add(assigned[i]);
		    }
		    // Mixed mesh (0–1 islands AND native 1002+ islands): the 0–1 part needs its own free
		    // tile. AssignMari would park it on min(occupied)=1001, leaving it on the default tile.
		    for (int i = 0; i < occupied.Count; i++) {
			    if (!IsMixedDefaultAndNative(occupied[i])) continue;
			    int target = NextFreeMariUdim(used, 1001, UDIMs_Helper.MAX_NUM_UDIMS);
			    assigned[i] = target;
			    used.Add(target);
		    }

	    var groups = GroupMeshesByImportObject(meshes, importRoot);
		    for (int i = 0; i < meshes.Count; i++) {
			    var sm = meshes[i];
			    if (sm == null) continue;
			    int mari = assigned[i] < 1001 ? 1001 : assigned[i];
			    var sector = new UDIM_Sector(mari);
			    var offset = new Vector2(sector.x, sector.y);
			    // Per-island: only islands on tile 0 (0–1) take the tile origin. Islands already on a
			    // UDIM square carry their origin in UV0 and are only origin-parked, never re-added.
			    bool didShift = mari != 1001 && MeshHasDefaultTileIslands(sm._sharedMesh);
			    sm.exchangeUvTileOffset = didShift ? offset : Vector2.zero;
			    if (didShift) {
				    EnsureUniqueMeshForUvOffset(sm, GroupContaining(groups, sm), meshes);
				    OffsetDefaultTileIslands(sm._sharedMesh, offset);
			    }
		    ParkNativeIslandsOntoOccupiedTiles(sm._sharedMesh);
	    }
    }

	    /// <summary>True when an object occupies tile 1001 and also at least one native tile above it.</summary>
	    public static bool IsMixedDefaultAndNative(HashSet<int> occupied) {
		    if (occupied == null || !occupied.Contains(1001)) return false;
		    foreach (int t in occupied)
			    if (t > 1001) return true;
		    return false;
	    }

	    /// <summary>True when at least one UV sits on tile 0 (0–1).</summary>
	    public static bool MeshHasDefaultTileIslands(Mesh mesh) {
		    if (mesh == null) return false;
		    var uvs = mesh.uv;
		    if (uvs == null) return false;
		    for (int i = 0; i < uvs.Length; i++)
			    if (UvToUdimAxis(uvs[i].x) == 0 && UvToUdimAxis(uvs[i].y) == 0)
				    return true;
		    return false;
	    }

	    /// <summary>
	    /// Adds the tile origin to every UV on tile 0 only, then applies the origin park. UVs
	    /// already on another tile are left untouched.
	    /// </summary>
	    public static void OffsetDefaultTileIslands(Mesh mesh, Vector2 offset) {
		    if (mesh == null || offset == Vector2.zero) return;
		    try {
			    var uvs = mesh.uv;
			    if (uvs == null || uvs.Length == 0) return;
			    for (int i = 0; i < uvs.Length; i++) {
				    Vector2 uv = uvs[i];
				    if (UvToUdimAxis(uv.x) != 0 || UvToUdimAxis(uv.y) != 0) continue;
				    uvs[i] = ParkUvOntoTileOrigin(uv + offset, offset);
			    }
			    mesh.uv = uvs;
		    } catch (Exception ex) {
			    Debug.LogWarning("[ModelsHandler3D_ImportHelper] OffsetDefaultTileIslands skipped: " + ex.Message);
		    }
	    }

		static List<SD_3D_Mesh> GroupContaining(List<List<SD_3D_Mesh>> groups, SD_3D_Mesh sm) {
		    if (groups == null || sm == null) return null;
		    for (int g = 0; g < groups.Count; g++) {
			    if (groups[g] != null && groups[g].Contains(sm))
				    return groups[g];
		    }
		    return null;
	    }

	    /// <summary>
	    /// Assimp parents each converted mesh under the FBX node that owned it (the Blender object).
	    /// Submeshes of that node share a tile. Do not walk up to the file root — FBX almost always
	    /// inserts a dummy RootNode, which would collapse every object into one group.
	    /// </summary>
	    public static List<List<SD_3D_Mesh>> GroupMeshesByImportObject(IList<SD_3D_Mesh> meshes, Transform importRoot) {
		    var groups = new List<List<SD_3D_Mesh>>();
		    var roots = new List<Transform>();
		    if (meshes == null) return groups;
		    for (int i = 0; i < meshes.Count; i++) {
			    var sm = meshes[i];
			    if (sm == null) continue;
			    Transform obj = ImportObjectRoot(sm.transform, importRoot);
			    int gi = -1;
			    for (int r = 0; r < roots.Count; r++) {
				    if (roots[r] == obj) { gi = r; break; }
			    }
			    if (gi < 0) {
				    roots.Add(obj);
				    groups.Add(new List<SD_3D_Mesh> { sm });
			    } else {
				    groups[gi].Add(sm);
			    }
		    }
		    return groups;
	    }

	    public static Transform ImportObjectRoot(Transform meshTransform, Transform importRoot) {
		    if (meshTransform == null) return null;
		    Transform parent = meshTransform.parent;
		    if (parent == null || parent == importRoot)
			    return meshTransform;
		    return parent;
	    }

	    public static HashSet<int> CollectOccupiedMariTiles(IList<SD_3D_Mesh> members) {
		    var set = new HashSet<int>();
		    if (members == null) return set;
		    for (int i = 0; i < members.Count; i++) {
			    Mesh mesh = members[i] != null ? members[i]._sharedMesh : null;
			    CollectOccupiedMariTiles(mesh, set);
		    }
		    return set;
	    }

	    public static void CollectOccupiedMariTiles(Mesh mesh, HashSet<int> into) {
		    if (mesh == null || into == null) return;
		    var uvs = mesh.uv;
		    if (uvs == null || uvs.Length == 0) return;
		    for (int i = 0; i < uvs.Length; i++) {
			    int x = UvToUdimAxis(uvs[i].x);
			    int y = UvToUdimAxis(uvs[i].y);
			    into.Add(1001 + x + 10 * y);
		    }
	    }

	    /// <summary>
	    /// Origin Mari index per object. Native UDIM layouts keep their tiles; 0–1 islands take the
	    /// next free index so two selected objects never share a tile.
	    /// </summary>
	    public static int[] AssignMariTilesForObjectOccupancy(IReadOnlyList<HashSet<int>> occupiedPerObject, int maxTiles) {
		    int n = occupiedPerObject != null ? occupiedPerObject.Count : 0;
		    var assigned = new int[n];
		    if (n == 0) return assigned;
		    if (maxTiles < 1) maxTiles = 1;
		    var used = new HashSet<int>();
		    for (int i = 0; i < n; i++) {
			    assigned[i] = 0;
			    var occ = occupiedPerObject[i];
			    if (occ == null || occ.Count == 0) continue;
			    bool onlyDefault = occ.Count == 1 && occ.Contains(1001);
			    if (onlyDefault) continue;
			    int min = int.MaxValue;
			    foreach (int t in occ) {
				    used.Add(t);
				    if (t < min) min = t;
			    }
			    assigned[i] = min;
		    }
		    for (int i = 0; i < n; i++) {
			    if (assigned[i] != 0) continue;
			    int tile = NextFreeMariUdim(used, 1001, maxTiles);
			    if (used.Contains(tile)) {
				    assigned[i] = 1001;
				    continue;
			    }
			    assigned[i] = tile;
			    used.Add(tile);
		    }
		    return assigned;
	    }

	    public static int NextFreeMariUdim(HashSet<int> used, int start, int maxTiles) {
		    int tile = start < 1001 ? 1001 : start;
		    int cap = 1001 + Math.Max(1, maxTiles) - 1;
		    while (used != null && used.Contains(tile) && tile <= cap)
			    tile++;
		    if (tile > cap)
			    return cap;
		    return tile;
	    }

	    static void EnsureUniqueMeshForUvOffset(SD_3D_Mesh sm, List<SD_3D_Mesh> sameGroup, IList<SD_3D_Mesh> allMeshes) {
		    if (sm == null || sm._sharedMesh == null || allMeshes == null) return;
		    Mesh mesh = sm._sharedMesh;
		    for (int i = 0; i < allMeshes.Count; i++) {
			    var other = allMeshes[i];
			    if (other == null || other == sm) continue;
			    if (!ReferenceEquals(other._sharedMesh, mesh)) continue;
			    bool sameGroupMember = sameGroup != null && sameGroup.Contains(other);
			    if (sameGroupMember) continue;
			    var clone = UnityEngine.Object.Instantiate(mesh);
			    clone.name = mesh.name;
			    sm.ReplaceSharedMesh(clone);
			    return;
		    }
	    }

	    /// <summary>
	    /// True when the mesh still lives on UDIM 1001. Uses the same Ceil-then-minus-one rule as
	    /// <see cref="UDIMs_Helper"/> but treats a sliver past 1.0 as float bleed, not tile 1002 —
	    /// otherwise extra objects never got moved off the shared 0–1 island.
	    /// </summary>
	    public static bool MeshOccupiesOnlyDefaultUvTile(Mesh mesh) {
		    if (mesh == null) return false;
		    var uvs = mesh.uv;
		    if (uvs == null || uvs.Length == 0) return false;
		    for (int i = 0; i < uvs.Length; i++) {
			    if (UvToUdimAxis(uvs[i].x) != 0 || UvToUdimAxis(uvs[i].y) != 0)
				    return false;
		    }
		    return true;
	    }

	    static int UvToUdimAxis(float t) {
		    // SPZ: Ceil(uv)-1 so (0,1] is tile 0. Clamp a tiny overshoot so 1.0002 stays 1001.
		    if (t < -0.02f) return 0;
		    if (t <= 1f + UdimSeamEps) return 0;
		    return Mathf.Max(0, Mathf.CeilToInt(t) - 1);
	    }

	const float UdimOntoTileEps = 1e-4f;
	/// <summary>Tolerance past a tile's far edge still counted as that tile (float bleed only).</summary>
	const float UdimSeamEps = 1e-2f;

	    /// <summary>
	    /// The 1001 park: after adding the tile origin, anything still on that origin is the
	    /// previous tile's far edge (Ceil(uv)-1). Nudge it onto this tile. Origin (0,0) is a
	    /// no-op — that is why 1001 looked aligned while 1002+ did not.
	    /// </summary>
	    public static Vector2 ParkUvOntoTileOrigin(Vector2 uv, Vector2 origin) {
		    if (origin.x != 0f && uv.x <= origin.x)
			    uv.x = origin.x + UdimOntoTileEps;
		    if (origin.y != 0f && uv.y <= origin.y)
			    uv.y = origin.y + UdimOntoTileEps;
		    return uv;
	    }

	    /// <summary>
	    /// Park a 0–1 island on the assigned Mari tile. SPZ occupancy is Ceil(uv)-1, so UV 1.0
	    /// is still 1001 — a raw +1 leaves the old origin on the previous tile and UV Edit / GenData
	    /// then bind the extra object's map to 1001.
	    /// </summary>
	    public static void OffsetMeshUv0(Mesh mesh, Vector2 offset) {
		    if (mesh == null || offset == Vector2.zero) return;
		    try {
			    var uvs = mesh.uv;
			    if (uvs == null || uvs.Length == 0) return;
			    for (int i = 0; i < uvs.Length; i++)
				    uvs[i] = ParkUvOntoTileOrigin(uvs[i] + offset, offset);
			    mesh.uv = uvs;
		    } catch (Exception ex) {
			    Debug.LogWarning("[ModelsHandler3D_ImportHelper] OffsetMeshUv0 skipped: " + ex.Message);
		    }
	    }

	    /// <summary>
	    /// Native UDIM islands already include the tile origin in UV0. Do not add it again
	    /// (that would slide 1002 onto 1003). Apply only the same origin-park OffsetMeshUv0
	    /// uses after the add, once per occupied tile other than 1001.
	    /// </summary>
	    public static void ParkNativeIslandsOntoOccupiedTiles(Mesh mesh) {
		    if (mesh == null) return;
		    try {
			    var uvs = mesh.uv;
			    if (uvs == null || uvs.Length == 0) return;
			    var occupied = new HashSet<int>();
			    CollectOccupiedMariTiles(mesh, occupied);
			    if (occupied.Count == 0) return;
			    bool changed = false;
			    for (int i = 0; i < uvs.Length; i++) {
				    Vector2 uv = uvs[i];
				    Vector2 next = uv;
				    foreach (int mari in occupied) {
					    if (mari <= 1001) continue;
					    var sector = new UDIM_Sector(mari);
					    var origin = new Vector2(sector.x, sector.y);
				    // Only UVs at or just past this tile's origin edge. Never pull UVs from the
				    // previous tile across the seam (x=0.97 on 1002 must stay put).
				    bool inX = origin.x == 0f || (uv.x >= origin.x && uv.x <= origin.x + UdimSeamEps);
				    bool inY = origin.y == 0f || (uv.y >= origin.y && uv.y <= origin.y + UdimSeamEps);
				    if (!inX || !inY) continue;
					    next = ParkUvOntoTileOrigin(next, origin);
				    }
				    if (next != uv) {
					    uvs[i] = next;
					    changed = true;
				    }
			    }
			    if (changed) mesh.uv = uvs;
		    } catch (Exception ex) {
			    Debug.LogWarning("[ModelsHandler3D_ImportHelper] ParkNativeIslandsOntoOccupiedTiles skipped: " + ex.Message);
		    }
	    }

	    static Texture AlbedoTexture(Renderer r) {
		    if (r == null) return null;
		    var mats = r.sharedMaterials;
		    if (mats == null) return null;
		    for (int i = 0; i < mats.Length; i++) {
			    var mat = mats[i];
			    if (mat == null) continue;
			    Texture tex = null;
			    if (mat.HasProperty("_MainTex")) tex = mat.GetTexture("_MainTex");
			    if (tex == null && mat.HasProperty("_BaseMap")) tex = mat.GetTexture("_BaseMap");
			    if (tex is Texture2D t2d && !IsPlaceholderAssimpTexture(t2d))
				    return tex;
		    }
		    return null;
	    }

	    static Texture2D AlbedoTexture2D(Renderer r) => AlbedoTexture(r) as Texture2D;

    /// <summary>
    /// Fill materials that have no usable albedo with the chosen import albedo (Blender handshake /
    /// sibling PNG case). Materials Assimp already bound a real texture to are LEFT ALONE — stamping
    /// every renderer with the first scanned texture made multi-material models show one texture
    /// everywhere (textures looking misaligned on multi-part imports).
    /// </summary>
    public static void ApplyAlbedoToImportedRenderers(GameObject rootObj, Texture2D albedo) {
	    if (rootObj == null || albedo == null) return;
	    ApplyAlbedoToRendererMaterials(rootObj.GetComponentsInChildren<Renderer>(true), albedo, onlyEmpty: true);
    }

    /// <summary>
    /// Multi-object image import (same idea as <see cref="UDIMs_Helper.Determine_UDIMs"/> for
    /// several UV files): each renderer gets its own map. A name-matched sidecar always wins,
    /// even when Assimp already stamped the shared handshake PNG onto every part — that stamp is
    /// why extra objects sampled the first object's image. Unmatched parts then take leftover
    /// files in order (1001, 1002, …).
    /// </summary>
    public static void ApplyMatchedAlbedosToImportedRenderers(GameObject rootObj, IReadOnlyList<Texture2D> albedos) {
	    if (rootObj == null || albedos == null || albedos.Count == 0) return;
	    var renderers = rootObj.GetComponentsInChildren<Renderer>(true);
	    if (albedos.Count == 1) {
		    ApplyAlbedoToRendererMaterials(renderers, albedos[0], onlyEmpty: true);
		    return;
	    }
	    var used = new HashSet<Texture>();
	    foreach (var r in renderers) {
		    if (r == null) continue;
		    Texture2D matched = MatchAlbedoForRenderer(r, albedos);
		    if (matched == null) continue;
		    ApplyAlbedoToRendererMaterials(new[] { r }, matched, onlyEmpty: false);
		    used.Add(matched);
	    }
	    int next = 0;
	    foreach (var r in renderers) {
		    if (r == null) continue;
		    if (MatchAlbedoForRenderer(r, albedos) != null) continue;
		    Texture2D current = AlbedoTexture2D(r);
		    if (current != null && !IsPlaceholderAssimpTexture(current)
		        && CountRendererUsersOfTexture(renderers, current) <= 1)
			    continue;
		    while (next < albedos.Count && (albedos[next] == null || used.Contains(albedos[next])))
			    next++;
		    if (next >= albedos.Count) break;
		    ApplyAlbedoToRendererMaterials(new[] { r }, albedos[next], onlyEmpty: false);
		    used.Add(albedos[next]);
		    next++;
	    }
    }

    static int CountRendererUsersOfTexture(Renderer[] renderers, Texture tex) {
	    if (renderers == null || tex == null) return 0;
	    int n = 0;
	    for (int i = 0; i < renderers.Length; i++) {
		    if (ReferenceEquals(AlbedoTexture(renderers[i]), tex))
			    n++;
	    }
	    return n;
    }

    /// <summary>
    /// Nearer nodes carry the Blender OBJECT name; the import root carries the FILE name.
    /// Without the ancestor-distance penalty, the shared handshake "{stem}.png" scores 80 on the
    /// root — exactly like a real "{stem}__{object}.png" sidecar on the object node — and the
    /// strictly-greater tie-break then keeps whichever was scanned first, dealing the first
    /// object's map to every part (multi-object imports aligned on 1001 only).
    /// </summary>
    public static Texture2D MatchAlbedoForRenderer(Renderer r, IReadOnlyList<Texture2D> albedos) {
	    if (r == null || albedos == null || albedos.Count == 0) return null;
	    Texture2D best = null;
	    int bestScore = 0;
	    for (int i = 0; i < albedos.Count; i++) {
		    var tex = albedos[i];
		    if (tex == null) continue;
		    int score = 0;
		    Transform t = r.transform;
		    for (int up = 0; up < 5 && t != null; up++) {
			    int s = ScoreAlbedoNameMatch(t.name, tex.name);
			    if (s > 0) s -= up;
			    if (s > score) score = s;
			    t = t.parent;
		    }
		    if (score > bestScore) {
			    bestScore = score;
			    best = tex;
		    }
	    }
	    return bestScore > 0 ? best : null;
    }

    public static int ScoreAlbedoNameMatch(string objectName, string textureName) {
	    string obj = NormalizeExchangeToken(objectName);
	    string tex = NormalizeExchangeToken(textureName);
	    if (string.IsNullOrEmpty(obj) || string.IsNullOrEmpty(tex)) return 0;
	    int a = ScoreAlbedoToken(obj, tex);
	    string objBase = StripTrailingBlenderIndex(obj);
	    if (objBase != obj) {
		    int b = ScoreAlbedoToken(objBase, tex);
		    if (b > a) a = b;
	    }
	    return a;
    }

    static int ScoreAlbedoToken(string obj, string tex) {
	    if (string.IsNullOrEmpty(obj) || string.IsNullOrEmpty(tex)) return 0;
	    if (tex.Contains("__" + obj) || tex.EndsWith("_" + obj) || tex.StartsWith(obj + "_") || tex == obj)
		    return 80;
	    if (tex.Contains(obj) && obj.Length >= 3)
		    return 40;
	    return 0;
    }

    /// <summary>FBX import often turns "Cube" into "Cube.001" / "Cube_001". Match the base name too.</summary>
    public static string StripTrailingBlenderIndex(string token) {
	    if (string.IsNullOrEmpty(token) || token.Length < 4) return token;
	    int i = token.Length;
	    while (i > 0 && char.IsDigit(token[i - 1])) i--;
	    if (i == token.Length || i < 3) return token;
	    if (token[i - 1] == '_') i--;
	    if (i < 3) return token;
	    return token.Substring(0, i);
    }

    public static string SanitizeExchangeObjectName(string name) {
	    if (string.IsNullOrEmpty(name)) return "mesh";
	    var chars = new char[name.Length];
	    int n = 0;
	    for (int i = 0; i < name.Length; i++) {
		    char c = name[i];
		    if (char.IsLetterOrDigit(c) || c == '-' || c == '_')
			    chars[n++] = c;
		    else
			    chars[n++] = '_';
	    }
	    string s = new string(chars, 0, n).Trim('_');
	    if (string.IsNullOrEmpty(s)) s = "mesh";
	    return s.Length > 80 ? s.Substring(0, 80) : s;
    }

    public static string NormalizeExchangeToken(string name) {
	    return SanitizeExchangeObjectName(name ?? "").ToLowerInvariant();
    }

    public static string ExchangeObjectAlbedoFileName(string fbxStem, string objectName) {
	    return (fbxStem ?? "mesh") + "__" + SanitizeExchangeObjectName(objectName) + ".png";
    }

    /// <summary>
    /// Copy each UDIM slice to <c>{stem}__{object}.png</c> so Blender can re-bind the right map
    /// after a multi-part GO export (UVs are unshifted back to 0–1 on write).
    /// </summary>
    public static void WritePerMeshExchangeAlbedos(string meshFilePath) {
	    if (string.IsNullOrEmpty(meshFilePath)) return;
	    var mh = ModelsHandler_3D.instance;
	    if (mh == null || mh.meshes == null || mh.meshes.Count == 0) return;
	    string dir;
	    string stem;
	    try {
		    dir = Path.GetDirectoryName(meshFilePath);
		    stem = Path.GetFileNameWithoutExtension(meshFilePath);
	    } catch {
		    return;
	    }
	    if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(stem)) return;
	    for (int i = 0; i < mh.meshes.Count; i++) {
		    var sm = mh.meshes[i];
		    if (sm == null) continue;
		    Vector2 tile = sm.exchangeUvTileOffset;
		    int udim = 1001 + Mathf.RoundToInt(tile.x) + 10 * Mathf.RoundToInt(tile.y);
		    string src = Path.Combine(dir, stem + ".png");
		    if (mh.meshes.Count > 1 || tile != Vector2.zero) {
			    string tiled = Path.Combine(dir, stem + "_" + udim + ".png");
			    if (File.Exists(tiled)) src = tiled;
		    }
		    if (!File.Exists(src)) continue;
		    string dest = Path.Combine(dir, ExchangeObjectAlbedoFileName(stem, sm.gameObject.name));
		    try {
			    if (!string.Equals(Path.GetFullPath(src), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
				    File.Copy(src, dest, true);
		    } catch (Exception ex) {
			    Debug.LogWarning("[ModelsHandler3D_ImportHelper] per-mesh albedo copy: " + ex.Message);
		    }
	    }
    }

    public static bool HasPerObjectExchangeSidecars(string directory, string stem) {
	    if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(stem) || !Directory.Exists(directory))
		    return false;
	    try {
		    foreach (string f in Directory.GetFiles(directory, stem + "__*")) {
			    if (IsExchangeImagePath(f) && new FileInfo(f).Length > 256)
				    return true;
		    }
	    } catch (Exception ex) {
		    Debug.LogWarning("[ModelsHandler3D_ImportHelper] sidecar presence: " + ex.Message);
	    }
	    return false;
    }

    public static string FindNamedExchangeAlbedo(string directory, string stem, string objectOrMaterialName) {
	    if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(stem)) return null;
	    string want = SanitizeExchangeObjectName(objectOrMaterialName);
	    if (string.IsNullOrEmpty(want)) return null;
	    string named = Path.Combine(directory, stem + "__" + want + ".png");
	    if (File.Exists(named)) return named;
	    try {
		    foreach (string f in Directory.GetFiles(directory)) {
			    if (!IsExchangeImagePath(f)) continue;
			    if (ScoreAlbedoNameMatch(objectOrMaterialName, Path.GetFileNameWithoutExtension(f)) >= 80)
				    return f;
		    }
		    string fbm = Path.Combine(directory, stem + ".fbm");
		    if (Directory.Exists(fbm)) {
			    foreach (string f in Directory.GetFiles(fbm)) {
				    if (!IsExchangeImagePath(f)) continue;
				    if (ScoreAlbedoNameMatch(objectOrMaterialName, Path.GetFileNameWithoutExtension(f)) >= 80)
					    return f;
			    }
		    }
	    } catch (Exception ex) {
		    Debug.LogWarning("[ModelsHandler3D_ImportHelper] named albedo scan: " + ex.Message);
	    }
	    return null;
    }

    static void ApplyAlbedoToRendererMaterials(Renderer[] renderers, Texture2D albedo, bool onlyEmpty) {
	    if (renderers == null || albedo == null) return;
	    for (int rix = 0; rix < renderers.Length; rix++) {
		    var r = renderers[rix];
		    if (r == null) continue;
		    var mats = r.sharedMaterials;
		    if (mats == null) continue;
		    bool changed = false;
		    for (int i = 0; i < mats.Length; i++) {
			    var mat = mats[i];
			    if (mat == null) continue;
			    if (onlyEmpty && MaterialHasUsableAlbedo(mat)) continue;
			    if (mat.HasProperty("_MainTex")) { mat.SetTexture("_MainTex", albedo); changed = true; }
			    if (mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", albedo); changed = true; }
		    }
		    if (changed) r.sharedMaterials = mats;
	    }
    }

    /// <summary>True when the material already shows a real albedo (not missing / Assimp 1x1 dummy).</summary>
    public static bool MaterialHasUsableAlbedo(Material mat) {
	    if (mat == null) return false;
	    Texture tex = null;
	    if (mat.HasProperty("_MainTex")) tex = mat.GetTexture("_MainTex");
	    if (tex == null && mat.HasProperty("_BaseMap")) tex = mat.GetTexture("_BaseMap");
	    return tex is Texture2D t2d && !IsPlaceholderAssimpTexture(t2d);
    }

	    /// <summary>
	    /// Blender COPY writes maps under <c>&lt;stem&gt;.fbm</c>; SPZ GO also writes a flat
	    /// <c>&lt;stem&gt;.png</c> beside the FBX. Assimp often leaves materials untextured, so load
	    /// those sibling images as UV albedo when the FBX itself had none.
	    /// </summary>
	    static bool IsPlaceholderAssimpTexture(Texture2D tex) {
		    return tex != null && tex.width <= 2 && tex.height <= 2;
	    }

	    static readonly string[] ExchangeImageExts = { ".png", ".jpg", ".jpeg", ".tga" };

	    static bool IsExchangeImagePath(string path) {
		    if (string.IsNullOrEmpty(path)) return false;
		    string ext = Path.GetExtension(path);
		    foreach (string want in ExchangeImageExts) {
			    if (string.Equals(ext, want, StringComparison.OrdinalIgnoreCase))
				    return true;
		    }
		    return false;
	    }

    static bool TryLoadImageFileAsAlbedo(string path, List<Texture2D> diffuse, HashSet<Texture> scanned,
	    HashSet<string> loadedPaths = null) {
	    if (string.IsNullOrEmpty(path) || !File.Exists(path) || diffuse == null) return false;
	    try {
		    // The handshake PNG and the FBX usually sit in the same folder, so the handshake
		    // scan and the mesh scan see identical files. Dedupe by full path — each call
		    // news its own Texture2D, so the texture set cannot catch these duplicates.
		    if (loadedPaths != null && !loadedPaths.Add(Path.GetFullPath(path))) return false;
		    if (new FileInfo(path).Length <= 256) return false;
			    byte[] bytes = File.ReadAllBytes(path);
			    var tex = new Texture2D(2, 2);
			    if (!tex.LoadImage(bytes)) {
				    UnityEngine.Object.Destroy(tex);
				    return false;
			    }
			    if (IsPlaceholderAssimpTexture(tex)) {
				    UnityEngine.Object.Destroy(tex);
				    return false;
			    }
			    tex.name = Path.GetFileNameWithoutExtension(path);
			    if (scanned != null) scanned.Add(tex);
			    diffuse.Add(tex);
			    return true;
		    } catch (Exception ex) {
			    Debug.LogWarning("[ModelsHandler3D_ImportHelper] sibling albedo load: " + ex.Message);
			    return false;
		    }
	    }

    static void TryLoadAllSiblingExchangeAlbedos(string meshPath, List<Texture2D> diffuse,
	    HashSet<Texture> scanned, HashSet<string> loadedPaths = null) {
	    if (string.IsNullOrEmpty(meshPath) || diffuse == null) return;
	    if (IsExchangeImagePath(meshPath)) {
		    TryLoadImageFileAsAlbedo(meshPath, diffuse, scanned, loadedPaths);
		    string dirOfFile = Path.GetDirectoryName(meshPath);
		    string stemOfFile = Path.GetFileNameWithoutExtension(meshPath);
		    LoadExchangeAlbedosFromFolder(dirOfFile, stemOfFile, diffuse, scanned, loadedPaths);
		    return;
	    }
	    string dir;
	    string stem;
	    try {
		    dir = Path.GetDirectoryName(meshPath);
		    stem = Path.GetFileNameWithoutExtension(meshPath);
	    } catch {
		    return;
	    }
	    LoadExchangeAlbedosFromFolder(dir, stem, diffuse, scanned, loadedPaths);
    }

    static void LoadExchangeAlbedosFromFolder(string dir, string stem, List<Texture2D> diffuse,
	    HashSet<Texture> scanned, HashSet<string> loadedPaths = null) {
		    if (string.IsNullOrEmpty(dir) || diffuse == null) return;
		    var candidates = new List<string>();
		    void consider(string p) {
			    if (!string.IsNullOrEmpty(p) && File.Exists(p) && !candidates.Contains(p))
				    candidates.Add(p);
		    }
		    if (!string.IsNullOrEmpty(stem)) {
			    foreach (string ext in ExchangeImageExts)
				    consider(Path.Combine(dir, stem + ext));
			    for (int u = 1001; u < 1001 + UDIMs_Helper.MAX_NUM_UDIMS; u++) {
				    foreach (string ext in ExchangeImageExts) {
					    consider(Path.Combine(dir, stem + "." + u + ext));
					    consider(Path.Combine(dir, stem + "_" + u + ext));
				    }
			    }
			    try {
				    foreach (string f in Directory.GetFiles(dir, stem + "__*")) {
					    if (IsExchangeImagePath(f)) consider(f);
				    }
			    } catch (Exception ex) {
				    Debug.LogWarning("[ModelsHandler3D_ImportHelper] sidecar scan: " + ex.Message);
			    }
			    string fbm = Path.Combine(dir, stem + ".fbm");
			    if (Directory.Exists(fbm)) {
				    try {
					    foreach (string f in Directory.GetFiles(fbm)) {
						    if (IsExchangeImagePath(f)) consider(f);
					    }
				    } catch (Exception ex) {
					    Debug.LogWarning("[ModelsHandler3D_ImportHelper] .fbm scan: " + ex.Message);
				    }
			    }
		    }
	    for (int i = 0; i < candidates.Count; i++)
		    TryLoadImageFileAsAlbedo(candidates[i], diffuse, scanned, loadedPaths);
    }

	    static void TryLoadSiblingExchangeAlbedo(string meshPath, List<Texture2D> diffuse, HashSet<Texture> scanned) {
		    if (string.IsNullOrEmpty(meshPath) || diffuse == null) return;
		    if (IsExchangeImagePath(meshPath) && TryLoadImageFileAsAlbedo(meshPath, diffuse, scanned))
			    return;
		    string dir;
		    string stem;
		    try {
			    dir = Path.GetDirectoryName(meshPath);
			    stem = Path.GetFileNameWithoutExtension(meshPath);
		    } catch {
			    return;
		    }
		    if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(stem)) return;
		    var candidates = new List<string>();
		    foreach (string ext in ExchangeImageExts) {
			    string p = Path.Combine(dir, stem + ext);
			    if (File.Exists(p) && !candidates.Contains(p)) candidates.Add(p);
		    }
		    string fbm = Path.Combine(dir, stem + ".fbm");
		    if (Directory.Exists(fbm)) {
			    try {
				    foreach (string f in Directory.GetFiles(fbm)) {
					    string ext = Path.GetExtension(f);
					    if (string.IsNullOrEmpty(ext)) continue;
					    foreach (string want in ExchangeImageExts) {
						    if (string.Equals(ext, want, StringComparison.OrdinalIgnoreCase)) {
							    candidates.Add(f);
							    break;
						    }
					    }
				    }
			    } catch (Exception ex) {
				    Debug.LogWarning("[ModelsHandler3D_ImportHelper] .fbm scan: " + ex.Message);
			    }
		    }
		    string best = null;
		    int bestScore = int.MinValue;
		    foreach (string p in candidates) {
			    string low = Path.GetFileName(p).ToLowerInvariant();
			    int score = 0;
			    if (low.StartsWith(stem.ToLowerInvariant())) score += 100;
			    if (low.Contains("albedo") || low.Contains("diffuse") || low.Contains("basecolor") || low.Contains("base_color") || low.Contains("color"))
				    score += 30;
			    if (low.Contains("normal") || low.Contains("rough") || low.Contains("metal") || low.Contains("_ao"))
				    score -= 20;
			    if (score > bestScore) {
				    bestScore = score;
				    best = p;
			    }
		    }
		    if (string.IsNullOrEmpty(best)) return;
		    TryLoadImageFileAsAlbedo(best, diffuse, scanned);
	    }

    
	    void ModelLoaded_complete_ProjectLoad(){

	        SD_3D_Mesh_UniqueIDMaker.OnLoad_ResetIds();
	        o3d.meshID_to_mesh.Clear();
	        o3d.nonSelectedMeshes.Clear();
        
	        for(int i=0; i<o3d.meshes.Count; ++i){
		        if( _modelsHandler_SL.meshes == null || i >= _modelsHandler_SL.meshes.Count ){
			        UnityEngine.Debug.LogWarning("[ModelsHandler3D_ImportHelper] ProjectLoad: mesh SL count mismatch at i=" + i);
			        break;
		        }
	            SD_3D_Mesh mesh = o3d.meshes[i];
	            SD_3D_Mesh_SL sl = _modelsHandler_SL.meshes[i];
	            if (mesh == null || sl == null) continue;
	            mesh.Load( sl );
	            o3d.meshID_to_mesh[sl.unique_id] = mesh;
	        }

	        var savedSelection = _modelsHandler_SL.selectedMeshes;
	        HashSet<ushort> selectedMeshesId = savedSelection != null
	            ? new HashSet<ushort>(savedSelection)
	            : new HashSet<ushort>();
	        for(int i=0; i<o3d.meshes.Count; ++i){
	            SD_3D_Mesh mesh = o3d.meshes[i];
	            if (mesh == null) continue;
	            bool isSelect = selectedMeshesId.Contains( mesh.unique_id );
	            bool success;
	            //invokes callbacks etc:
	            o3d.meshes[i].TryChange_SelectionStatus( isSELECT:isSelect, out success,  
	                                                     isDeselectOthers:false, preventDeselect_ifLast:true);
	            if(!isSelect){ o3d.nonSelectedMeshes.Add(mesh);  }
	        }

	        // Restore model facing. Import/fit left the root at identity; a legacy project (null euler)
	        // gets the old 180° import yaw so it faces as authored, newer saves get their exact rotation.
	        o3d.ApplyLoadedRootRotation( _modelsHandler_SL.currModelRoot_rotationEuler );

	        _modelsHandler_SL = null;
	    }


	    public void SaveCachedMesh_toFile(string pathWithExten=null, Action<string> afterMeshWritten=null, Action onCancelledOrFailed=null){
	        if(_modelBytesCache == null){
		        onCancelledOrFailed?.Invoke();
		        return;
	        }
        
	        // Define local callback to handle saving (replaces previous flow with confirmation popup)
	        void onComplete(string path){
	            if(string.IsNullOrEmpty(path)){
		            onCancelledOrFailed?.Invoke();
		            return;
	            }
	            try {
		            var dir = Path.GetDirectoryName(path);
		            if (!string.IsNullOrEmpty(dir)) {
			            Directory.CreateDirectory( dir );
		            }
		            File.WriteAllBytes(path, _modelBytesCache);
	            } catch (Exception ex) {
		            UnityEngine.Debug.LogWarning("[ModelsHandler3D_ImportHelper] SaveCachedMesh_toFile failed: " + ex.Message);
		            onCancelledOrFailed?.Invoke();
		            return;
	            }
	            // Stamp path only after a successful write — otherwise export _isSaving never clears.
	            _path_recentlyExported = path;
	            Viewport_StatusText.instance?.ShowStatusText("Exported the mesh to\n"+path, false, 5, false);
	            afterMeshWritten?.Invoke(path);
	        }

	        if(string.IsNullOrEmpty(pathWithExten)){//allow user to select directory manually
	            string fname = Path.GetFileNameWithoutExtension(_modelBytesCache_filename);
	            string exten = Path.GetExtension(_modelBytesCache_filename).TrimStart('.'); // SimpleFileBrowser needs "obj", not ".obj"

	            FileBrowser.SetFilters(true, new FileBrowser.Filter("3D Model", exten));
	            FileBrowser.SetDefaultFilter(exten);

	            FileBrowser.ShowSaveDialog((paths) => {
	                if(paths != null && paths.Length > 0) onComplete(paths[0]);
	                else onCancelledOrFailed?.Invoke();
	            }, () => onCancelledOrFailed?.Invoke(), FileBrowser.PickMode.Files, false, null, fname, "Save Mesh", "Save");
	        }
	        else{
	            // Path provided directly (e.g. from script or known location), check existing handled by OS or caller logic mostly
	            // But here we just save directly as requested.
	            onComplete(pathWithExten);
	        }
	    }


	    public void SaveDefaultDoor_toFile(string pathWithExten=null, Action<string> afterMeshWritten=null, Action onCancelledOrFailed=null){
        
	        void PerformSave(string path){
	             path = Path.ChangeExtension(path, "fbx");
	            if (o3d == null || o3d.currModelRootGO == null) {
		            UnityEngine.Debug.LogWarning("[ModelsHandler3D_ImportHelper] SaveDefaultDoor_toFile: no current model root GO; cannot re-export FBX scene.");
		            onCancelledOrFailed?.Invoke();
		            return;
	            }
	            // Undo SPZ fit-to-volume for DCC round-trip (Blender default-cube litmus).
	            // User global scale is preserved; only the import shrink/grow is removed.
	            bool undidFit = o3d.TryBeginFbxExportAuthoringScale( out var restoreScale );
	            bool wrote;
	            try {
		            wrote = _saveFBX_helper.SaveModels(path, o3d.currModelRootGO);
	            } finally {
		            if( undidFit ){
			            o3d.EndFbxExportAuthoringScale( restoreScale );
		            }
	            }
	            if (!wrote) {
		            UnityEngine.Debug.LogWarning("[ModelsHandler3D_ImportHelper] SaveDefaultDoor_toFile: FBX export failed: " + path);
		            onCancelledOrFailed?.Invoke();
		            return;
	            }
	            _path_recentlyExported = path;
	            afterMeshWritten?.Invoke(path);
	        }

	        if(string.IsNullOrEmpty(pathWithExten)){//allow user to select directory manually
	            FileBrowser.SetFilters(true, new FileBrowser.Filter("FBX", "fbx"));
	            FileBrowser.SetDefaultFilter("fbx");
            
	            FileBrowser.ShowSaveDialog((paths) => {
	                if(paths != null && paths.Length > 0) PerformSave(paths[0]);
	                else onCancelledOrFailed?.Invoke();
	            }, () => onCancelledOrFailed?.Invoke(), FileBrowser.PickMode.Files, false, null, "StableProjectorz_door", "Save Door", "Save");
	        }
	        else{
	            PerformSave(pathWithExten);
	        }
	    }


	    /// <summary>Non-interactive export: write the current model to the given full path (cached original format, or FBX of scene root).</summary>
	    public void ExportModelToPath( string absolutePath ){
		    if( string.IsNullOrEmpty(absolutePath) ){
			    return;
		    }
		    // Clear stale path so callers cannot treat a previous export as this request's result.
		    _path_recentlyExported = "";
		    // Blender 4+ rejects ASCII FBX. For any explicit .fbx target, always re-export
		    // from the current scene through the Unity FBX writer helper (binary-preferred),
		    // instead of writing cached imported bytes verbatim.
		    if( IsFbxPath( absolutePath ) ){
			    if( o3d != null && o3d.currModelRootGO != null ){
				    SaveDefaultDoor_toFile( absolutePath );
				    return;
			    }
			    // Fallback: if no live model root exists but cached bytes do, still export those bytes
			    // so automation does not fail hard (may still be ASCII depending on source file).
			    if( _modelBytesCache != null ){
				    UnityEngine.Debug.LogWarning("[ModelsHandler3D_ImportHelper] ExportModelToPath: no live model root; writing cached bytes for .fbx path.");
				    SaveCachedMesh_toFile( absolutePath );
				    return;
			    }
			    UnityEngine.Debug.LogWarning("[ModelsHandler3D_ImportHelper] ExportModelToPath: no live model root and no cached mesh bytes.");
			    return;
		    }
		    if( _modelBytesCache != null ){
			    SaveCachedMesh_toFile( absolutePath );
		    }else{
			    SaveDefaultDoor_toFile( absolutePath );
		    }
	    }


	    public void Save( StableProjectorz_SL spz ){
	        string fp_relativeToDataDir;

	        if (_modelBytesCache != null){
	            fp_relativeToDataDir = _modelBytesCache_filename; 
	            string fp = Path.Combine(spz.filepath_dataDir, fp_relativeToDataDir);
	            bool wrote = false;
	            Exception writeEx = null;
	            SaveCachedMesh_toFile(fp,
		            afterMeshWritten: _ => { wrote = true; },
		            onCancelledOrFailed: () => { writeEx = new InvalidOperationException("cached mesh write failed"); });
	            // Path-provided SaveCachedMesh is synchronous.
	            if (!wrote) {
		            throw writeEx ?? new InvalidOperationException("cached mesh write failed for project save");
	            }
	        }else{
	            if (o3d == null || o3d.currModelRootGO == null) {
		            throw new InvalidOperationException("no model root to write into project _Data");
	            }
	            fp_relativeToDataDir = o3d.currModelRootGO.name + ".fbx";
	            string fp = Path.Combine(spz.filepath_dataDir, fp_relativeToDataDir);
	            // Orientation is restored from the SL on load (ApplyLoadedRootRotation), so do not bake
	            // the root rotation into this FBX too — that would double-apply on reload. Write the
	            // authoring pose (identity) and restore the live rotation afterwards.
	            Transform rootT = o3d.currModelRootGO.transform;
	            Quaternion savedRootRot = rootT.localRotation;
	            rootT.localRotation = Quaternion.identity;
	            bool wrote;
	            try {
		            wrote = _saveFBX_helper.SaveModels(fp, o3d.currModelRootGO);
	            } finally {
		            rootT.localRotation = savedRootRot;
	            }
	            if (!wrote) {
		            throw new InvalidOperationException("FBX mesh write failed for project save: " + fp);
	            }
	        }
	        spz.modelsHandler3D.currModelRootGO = fp_relativeToDataDir;
	    }


	    public void Load(ModelsHandler_3D_SL sl, string dataDir){
	        if (!TryLoad(sl, dataDir, out var error)) {
		        Debug.LogWarning("[ModelsHandler3D_ImportHelper] Project mesh Load refused: " + error);
	        }
	    }

	    /// <summary>
	    /// Attach project mesh SL only when a new import can actually start.
	    /// Otherwise a concurrent import's completion would apply the wrong SL.
	    /// </summary>
	    public bool TryLoad(ModelsHandler_3D_SL sl, string dataDir, out string error){
	        error = null;
	        if (sl == null) {
		        error = "project mesh payload is null";
		        return false;
	        }
	        if (_isImportingModel) {
		        error = "another mesh import is already in flight";
		        return false;
	        }
	        if (string.IsNullOrEmpty(dataDir) || string.IsNullOrEmpty(sl.currModelRootGO)) {
		        error = "project mesh path is missing";
		        return false;
	        }
	        string fp = Path.Combine(dataDir, sl.currModelRootGO);
	        if (!File.Exists(fp)) {
		        error = "3d-model file doesn't exist: " + fp;
		        return false;
	        }
	        _modelsHandler_SL = sl;
	        // Restoring the project's own mesh bytes: never re-interpret them through the current export
	        // axis preference, or reopening a project after changing that preference returns a differently
	        // oriented mesh while the saved paint/UV data still describes the original one.
	        ImportModel_via_Filepath(fp, applyExportAxisBasis: false);
	        if (!_isImportingModel) {
		        // ImportModel_via_Filepath cleared itself via OnError without starting.
		        _modelsHandler_SL = null;
		        error = "mesh import failed to start";
		        return false;
	        }
	        return true;
	    }


	    void Start(){
	        // Check for child objects (default door logic)
	        GameObject root = transform.childCount>0 ? transform.GetChild(0).gameObject : null;
	        if(root != null)
	        {
	            OnSuccess_AcceptModel(root);
	        }
	        // NOTE: Configuration options that were previously here are now handled by AssimpLoader.
        
	        // 1. "Our inpaint-brush shader needs very smooth model, which has no sharp creases.
	        //    It allows it to fade out the brushing near borders. So 180 and generate."
	        //    -> This is now handled inside AssimpLoader using PostProcessSteps.GenerateSmoothNormals.
        
	        // 2. "ImportNormals = true; ImportTangents = true;"
	        //    -> AssimpLoader uses PostProcessSteps.CalculateTangentSpace.

	        // 3. "ImportBlendShapes = false;// Morpher/BlendShapes glitch the importer"
	        //    -> AssimpLoader logic currently ignores BlendShapes, replicating this behavior.
	    }
	}
}//end namespace
