using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using SimpleFileBrowser; 
using System.Collections;

namespace spz {

	//panel that contains icons of subMeshes, for 3d-models that we've imported.
	public class ModelsHandler_3D_UI : MonoBehaviour {
	    public static ModelsHandler_3D_UI instance { get; private set; }

	    [SerializeField] Button _loadModel_button;
	    [Space(10)]
	    [SerializeField] SlideOut_Widget_UI _import_slideOut;
	    [SerializeField] Button _import_button;
	    [SerializeField] Button _import_andKeepIcons_button;

	    [SerializeField] RectTransform _contentParent; //will be parenting icons for submeshes here
	    [Space(10)]
	    [SerializeField] SD_subMesh_IconUI _subMesh_uiElem_PREFAB;
	    [SerializeField] Button _selectAll_button;
	    [SerializeField] Button _deleteAllNonSelected_button;
	    [SerializeField] ButtonToggle_UI _showVertexColors_toggle;

	    // Icons of all submeshes in our imported 3d-models.
	    // NOTICE: all submeshes, from ALL 3d models are dumped into this list.
	    // But, you can obtain all submeshes given a 3D model, see  allSubmeshes_of_3dModel().
	    List<SD_subMesh_IconUI> _icons = new List<SD_subMesh_IconUI>();

	    //for example, if we are adding/removing the icons in a loop.
	    //We can keep this as false, and then do ResizeGroup at the end, not to waste performance.
	    bool _invoke_resizeGroupEvent = true;
    
	    public bool _useWireframe_onSelected => LeftRibbon_UI.instance != null
	        && LeftRibbon_UI.instance.isShowWireframe_onSelected;
	    public bool _showVertexColors_on3d => _showVertexColors_toggle != null && _showVertexColors_toggle.isPressed;

	    bool _is_importAndKeepIcons = false;//can be manually temporarily set to true while importing a model.


	    public void OnDragAndDrop_3D_File(string file){
	        if (string.IsNullOrEmpty(file)) return;
	        if (ConfirmPopup_UI.instance == null || ModelsHandler_3D.instance == null) return;
	        ConfirmPopup_UI.instance.Show("Import the 3D object?  Make sure to save\nyour work, there is no <b>ctrl+z</b>.", onYes, onNo:null);
	        void onYes() => ModelsHandler_3D.instance.ImportModel_via_Filepath(file);
	    }

    
	    void OnImportModel_button(){
	        _is_importAndKeepIcons = false;
        
	        FileBrowser.SetFilters(true, new FileBrowser.Filter("Models", "obj", "fbx", "glb"));
	        FileBrowser.SetDefaultFilter("obj");
        
	        FileBrowser.ShowLoadDialog( (paths) => {
	            OnImportModel_FileConfirmed(paths);
	        },
	        null, // Cancel callback
	        FileBrowser.PickMode.Files, false, null, null, "Open 3D Model", "Load");
	    }


	    void OnImportModel_andKeepIcons_button(){
	        _is_importAndKeepIcons = true;
        
	        FileBrowser.SetFilters(true, new FileBrowser.Filter("Models", "obj", "fbx", "glb"));
	        FileBrowser.SetDefaultFilter("obj");
        
	        FileBrowser.ShowLoadDialog( (paths) => {
	            OnImportModel_FileConfirmed(paths);
	        },
	        null, // Cancel callback
	        FileBrowser.PickMode.Files, false, null, null, "Open 3D Model", "Load");
	    }


	    void OnImportModel_FileConfirmed(string[] files){
	        invokeOnMainThread();

	        void invokeOnMainThread(){
	            if(files == null || files.Length == 0 || string.IsNullOrEmpty(files[0])){ return; }
	            if (ModelsHandler_3D.instance == null) return;
	            // files[0] gives the path string directly
	            ModelsHandler_3D.instance?.ImportModel_via_Filepath( files[0],  keep_art_icons:_is_importAndKeepIcons);
	        }
	    }


	    void OnModelsHandler_ImportDone(GameObject go){
	        _invoke_resizeGroupEvent = false;
	            var handler = ModelsHandler_3D.instance;
	            IReadOnlyList<SD_3D_Mesh> meshes = handler != null ? handler.meshes : null;
	            if (meshes != null) {
	                for (int i = 0; i < meshes.Count; i++) {
	                    if (meshes[i] != null)
	                        AddMeshesIcon(meshes[i]);
	                }
	            }
	        _invoke_resizeGroupEvent = true;
	        if (_contentParent != null)
	            LayoutRebuilder.ForceRebuildLayoutImmediate(_contentParent);

	        _is_importAndKeepIcons = false;
	    }


	    void OnWillDestroy_Icon(SD_subMesh_IconUI which){
	        _icons.Remove(which);
	        if(_invoke_resizeGroupEvent){  LayoutRebuilder.ForceRebuildLayoutImmediate(_contentParent);  }
	    }

	    void OnWillDestroyMesh( SD_3D_Mesh mesh ){
	        int ix = _icons.FindIndex( i=>i.myMesh==mesh );
	        if (ix < 0){ return; }
	        _icons.RemoveAt(ix);
	    }



	    void OnSelectAll_button(){
	        var handler = ModelsHandler_3D.instance;
	        IReadOnlyList<SD_3D_Mesh> meshes = handler != null ? handler.meshes : null;
	        if (meshes == null) return;
	        for (int i = 0; i < meshes.Count; i++) {
	            var mesh = meshes[i];
	            if (mesh == null) continue;
	            mesh.TryChange_SelectionStatus(isSELECT:true, out _, isDeselectOthers:false);
	        }
	    }


	    void OnDeleteAllNonSelected_button(){
	        if (ConfirmPopup_UI.instance == null) return;
	        ConfirmPopup_UI.instance.Show("Remove <b>All Non-Selected</b>?\nThere is no CTRL+Z yet.", onYes, null);
	        void onYes(){
	            var handler = ModelsHandler_3D.instance;
	            if (handler == null) return;
	            if (handler._isImportingModel){
	                Viewport_StatusText.instance?.ShowStatusText("Can't delete the 3D mesh - we are still importing another 3d model from file.", false, 4, false);
	                return;
	            }

	            _invoke_resizeGroupEvent = false;
	                List<SD_subMesh_IconUI> iconsToRemove =  new List<SD_subMesh_IconUI>();
	                //in reverse order, to avoid list mem reallocations:
	                for(int i=_icons.Count-1; i>=0; --i){
	                    SD_subMesh_IconUI icon = _icons[i];
	                    if (icon == null || icon.myMesh == null || icon.myMesh._isSelected){ continue; }
	                    iconsToRemove.Add(icon);
	                    //_icons.RemoveAt(i);
	                    icon.DestroySelf();
	                }
	            _invoke_resizeGroupEvent = true;
	            if (_contentParent != null)
	                LayoutRebuilder.ForceRebuildLayoutImmediate(_contentParent);
	        }
	    }


	    void AddMeshesIcon(SD_3D_Mesh mesh){
	        SD_subMesh_IconUI icon =  GameObject.Instantiate(_subMesh_uiElem_PREFAB, _contentParent);
	        icon.Init(mesh);
	        _icons.Add(icon);
	        if(_invoke_resizeGroupEvent){  LayoutRebuilder.ForceRebuildLayoutImmediate(_contentParent);  }
	    }

	    void OnImportButtonHover(bool isStoppedHover){
	        if(isStoppedHover){ return; }
	        _import_slideOut.Toggle_if_Different(true);
	    }

	#region init
	    void Awake(){
	        if(instance != null){ DestroyImmediate(this.gameObject); return; }
	        instance = this;

	        var entries = _contentParent.GetComponentsInChildren<SD_subMesh_IconUI>(includeInactive: true).ToList();
	        for(int i=0; i<entries.Count; ++i){ 
	            entries[i].DestroySelf(sendEvents:false); 
	        }
	        SD_subMesh_IconUI.Act_OnWillDestroy_Icon += OnWillDestroy_Icon;
	        ModelsHandler_3D.Act_onImported += OnModelsHandler_ImportDone;
	        SD_3D_Mesh.Act_OnWillDestroyMesh += OnWillDestroyMesh;

	        if (_loadModel_button != null) _loadModel_button.onClick.AddListener( OnImportModel_button );
	        if (_import_button != null) _import_button.onClick.AddListener( OnImportModel_button );
	        if (_import_andKeepIcons_button != null) _import_andKeepIcons_button.onClick.AddListener( OnImportModel_andKeepIcons_button );

	        if (_selectAll_button != null) _selectAll_button.onClick.AddListener( OnSelectAll_button );
	        if (_deleteAllNonSelected_button != null) _deleteAllNonSelected_button.onClick.AddListener( OnDeleteAllNonSelected_button );

	        if (_loadModel_button != null) {
	            var importHover = _loadModel_button.GetComponent<MouseHoverSensor_UI>();
	            if (importHover != null) {
	                importHover.onSurfaceEnter += (cursor)=>OnImportButtonHover(isStoppedHover:false);
	                importHover.onSurfaceExit  += (cursor)=>OnImportButtonHover(isStoppedHover:true);
	            }
	        }

	        SpzUiThemeOps.ThemeChanged += ApplyMeshListChromeThemeTokens;
	        ApplyMeshListChromeThemeTokens();
	    }

	    void OnEnable() {
	        ApplyMeshListChromeThemeTokens();
	    }

	    /// <summary>Themes mesh-panel chrome (header buttons / scroll parent) — not per-submesh selection colors.</summary>
	    void ApplyMeshListChromeThemeTokens() {
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            SpzUiThemeOps.RestoreBoundChromeUnder(transform);
	            // Import/select chrome may sit on slide-out / sibling roots — leave each themed control.
	            RestoreChromeButton(_loadModel_button);
	            RestoreChromeButton(_import_button);
	            RestoreChromeButton(_import_andKeepIcons_button);
	            RestoreChromeButton(_selectAll_button);
	            RestoreChromeButton(_deleteAllNonSelected_button);
	            if (_showVertexColors_toggle != null)
	                SpzUiThemeOps.RestoreBoundChromeUnder(_showVertexColors_toggle.transform);
	            if (_contentParent != null)
	                SpzUiThemeOps.RestoreBoundChromeUnder(_contentParent);
	            foreach (var g in GetComponentsInChildren<Graphic>(true)) {
	                if (g.GetComponentInParent<SD_subMesh_IconUI>() != null) continue;
	                SpzUiThemeOps.RestoreAuthoredGraphic(g);
	            }
	            SpzUiThemeOps.RefreshScaledLayoutGroupsUnder(transform);
	            return;
	        }
	        var t = SpzUiThemeOps.Active;
	        ThemeChromeButton(_loadModel_button, t);
	        ThemeChromeButton(_import_button, t);
	        ThemeChromeButton(_import_andKeepIcons_button, t);
	        ThemeChromeButton(_selectAll_button, t);
	        ThemeChromeButton(_deleteAllNonSelected_button, t);
	        if (_showVertexColors_toggle != null) {
	            ThemeVertexColorsToggle(t);
	            var btn = _showVertexColors_toggle.GetComponent<Button>();
	            if (btn != null) {
	                btn.onClick.RemoveListener(OnVertexColorsChromeChanged);
	                btn.onClick.AddListener(OnVertexColorsChromeChanged);
	            }
	        }
	        if (_contentParent != null) {
	            var img = _contentParent.GetComponent<Image>();
	            if (img != null)
	                SpzUiThemeOps.ApplyBoundChromeGraphic(img, t.panelBg);
	            foreach (var lg in _contentParent.GetComponentsInChildren<LayoutGroup>(true)) {
	                if (lg.GetComponentInParent<SD_subMesh_IconUI>() != null) continue;
	                SpzUiThemeOps.ApplyScaledLayoutGroup(lg);
	            }
	        }
	        // Outer panelBg owned by CommandRibbon_UI — skip dual root tint (Art list litmus).
	    }

	    void OnVertexColorsChromeChanged() => ThemeVertexColorsToggle(SpzUiThemeOps.Active);

	    void ThemeVertexColorsToggle(SpzUiThemeOps.ThemeTokens t) {
	        if (_showVertexColors_toggle == null) return;
	        var btn = _showVertexColors_toggle.GetComponent<Button>();
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            if (btn != null)
	                SpzUiThemeOps.RestoreBoundChromeUnder(btn.transform);
	            else
	                SpzUiThemeOps.RestoreBoundChromeUnder(_showVertexColors_toggle.transform);
	            return;
	        }
	        Color fill = _showVertexColors_toggle.isPressed
	            ? Color.Lerp(t.controlBg, t.accent, 0.14f)
	            : t.controlBg;
	        if (btn != null) {
	            SpzUiThemeOps.EnsureSelectableHitFace(btn);
	            SpzUiThemeOps.ApplyBoundChromeSelectable(btn, fill, t.accent);
	        }
	        var label = _showVertexColors_toggle.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
	        if (label != null)
	            // Compact Truncate+UpperCase clipped "Show Vertex Colors" under Nomad.
	            SpzUiThemeOps.ApplyBoundChromeReadableBodyTmp(label, t.textPrimary, 11f);
	        if (btn != null)
	            SpzUiThemeOps.ClearNonFaceRaycastsForTheme(btn);
	    }

	    static void ThemeChromeButton(Button btn, SpzUiThemeOps.ThemeTokens t) {
	        if (btn == null) return;
	        SpzUiThemeOps.EnsureSelectableHitFace(btn);
	        // Import/load glyphs often ARE the face — SolidSquare blanks mesh-list chrome under Nomad.
	        if (SpzUiThemeOps.IsAuthoredIconFace(btn.targetGraphic)) {
	            if (btn.targetGraphic is Image face)
	                SpzUiThemeOps.ApplyBoundChromeIconTint(face, t.iconTint);
	        } else {
	            SpzUiThemeOps.ApplyBoundChromeSelectable(btn, t.controlBg, t.accent);
	        }
	        var label = btn.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
	        if (label != null)
	            SpzUiThemeOps.ApplyBoundChromeReadableBodyTmp(label, t.textPrimary, 11f);
	        SpzUiThemeOps.ClearNonFaceRaycastsForTheme(btn);
	    }

	    static void RestoreChromeButton(Button btn) {
	        if (btn != null)
	            SpzUiThemeOps.RestoreBoundChromeUnder(btn.transform);
	    }


	    void OnDestroy(){
	        SpzUiThemeOps.ThemeChanged -= ApplyMeshListChromeThemeTokens;
	        SD_subMesh_IconUI.Act_OnWillDestroy_Icon -= OnWillDestroy_Icon;
	        ModelsHandler_3D.Act_onImported -= OnModelsHandler_ImportDone;
	        SD_3D_Mesh.Act_OnWillDestroyMesh -= OnWillDestroyMesh;
	    }

	    public void Save(StableProjectorz_SL spz){
	        spz.modelsHandler3D_UI = new ModelsHandler_3D_UI_SL();
	        spz.modelsHandler3D_UI.is_show_VertexColors = _showVertexColors_on3d;
	    }

	    public void Load(StableProjectorz_SL spz){
	        if(spz.modelsHandler3D_UI == null){ return; }
	        _showVertexColors_toggle.ForceSameValueAs( spz.modelsHandler3D_UI.is_show_VertexColors );
	    }

	#endregion
	}
}//end namespace
