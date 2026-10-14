using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SimpleFileBrowser; // CHANGED: Replaced Crosstales.FB
using System.IO;
using UnityEngine.Experimental.Rendering;

namespace spz {

	public class Texture2D_withOwners : IDisposable{
	    public Texture2D tex = null;
	    LocksHashset_OBJ owners = null;
	    public Texture2D_withOwners(ref Texture2D texTakeOwnership, object initialOwner){
	        tex = texTakeOwnership;
	        texTakeOwnership = null;
	        owners = new LocksHashset_OBJ();
	        AddOwner(initialOwner);
	        Update_callbacks_MGR.general_UI += OnUpdate;
	        Debug.Log("created");
	    }
	    public void AddOwner(object owner) => owners.Lock(owner);
	    public void RmvOwner(object owner) => owners.Unlock(owner);

	    void OnUpdate(){
	        if(owners.isLocked()){ return; }
	        Dispose();
	    }

	    public void Dispose(){
	        Debug.Log("disposed");
	        if(tex!=null){ Texture2D.Destroy(tex); }
	        tex = null;
	        Update_callbacks_MGR.general_UI -= OnUpdate;
	    }
	}


	public enum WhatImageToSend_CTRLNET { None, Depth, Normals, VertexColors, ContentCam, CustomFile, Cryptomatte, };
	public enum HowToResizeImg_CTRLNET { Stretch, ScaleToFit_InnerFit, Envelope_OutterFit, };//https://github.com/Mikubill/sd-webui-controlnet/wiki/API#controlnetunitrequest-json-object


	//helper class of ControlNetUnit, helps it to deal with the images,
	//and with the choices such as stretch, inner-envelope etc.
	public class ControlNetUnit_ImagesDisplay : MonoBehaviour{
	    [Space(10)]
	    [SerializeField] RawImage_with_aspect _rawImage;
	    [Space(10)]
	    [SerializeField] GameObject _contextMenu_gameObj;
	    [SerializeField] GameObject _contextMenu_resize_ifCustom_go;//if custom-image is selected, we'll enable this gameObj.
	    [SerializeField] MouseClickSensor_UI _wholeGraphic_button;
	    [SerializeField] Toggle _imgToSend_none_toggle;
	    [SerializeField] Toggle _imgToSend_depth_toggle;
	    [SerializeField] Toggle _imgToSend_normals_toggle;
	    [SerializeField] Toggle _imgToSend_vertexColors_toggle;
	    [SerializeField] Toggle _imgToSend_contentCam_toggle;
	    [SerializeField] Toggle _imgToSend_customFile_toggle;
	    [SerializeField] Toggle _imgToSend_cryptomatte_toggle;
	    [SerializeField] Texture2D _withoutImage_texture; //placeholder, shown if we won't send any texture.
	    string _cryptoPreviewPath;
	    Texture2D _cryptoPreviewTex;
	    long _cryptoPreviewWriteTicks;
	    [Space(10)]
	    [SerializeField] Toggle _customImg_scale_toggle; //how to resize when custom image is used.
	    [SerializeField] Toggle _customImg_innerFit_toggle;
	    [SerializeField] Toggle _customImg_envelope_toggle;
	    [Space(10)]
	    [SerializeField] ControlNetUnit_ThreshSliders _threshSliders;

	    bool _sendToggles_neverAltered = true;
	    Texture2D_withOwners _myCustomImg_from_sysFile = null;//loaded from filepath

	    static Action<ControlNetUnit_ImagesDisplay, int> OnSome_CTRLNet_graphicClicked = null;//NOTICE: private static.


	    public void CopyFromAnother(ControlNetUnit_ImagesDisplay other){
	        if (other == null) return;
	        EnsureCryptomatteSendToggle();
	        if (other != null) other.EnsureCryptomatteSendToggle();

	        OnWhatToSendToggle(true, other._whatImageToSend, allowOpenFileNow:false);
	        CopyToggleSilent(_imgToSend_none_toggle, other._imgToSend_none_toggle);
	        CopyToggleSilent(_imgToSend_depth_toggle, other._imgToSend_depth_toggle);
	        CopyToggleSilent(_imgToSend_normals_toggle, other._imgToSend_normals_toggle);
	        CopyToggleSilent(_imgToSend_vertexColors_toggle, other._imgToSend_vertexColors_toggle);
	        CopyToggleSilent(_imgToSend_contentCam_toggle, other._imgToSend_contentCam_toggle);
	        CopyToggleSilent(_imgToSend_customFile_toggle, other._imgToSend_customFile_toggle);
	        EnsureCryptomatteSendToggle();
	        if (_imgToSend_cryptomatte_toggle != null && other._imgToSend_cryptomatte_toggle != null)
	            _imgToSend_cryptomatte_toggle.SetIsOnWithoutNotify(other._imgToSend_cryptomatte_toggle.isOn);

	        OnCustomImage_HowResize(true, _customImg_howResize);
	        CopyToggleSilent(_customImg_scale_toggle, other._customImg_scale_toggle);
	        CopyToggleSilent(_customImg_innerFit_toggle, other._customImg_innerFit_toggle);
	        CopyToggleSilent(_customImg_envelope_toggle, other._customImg_envelope_toggle);

	        _threshSliders?.CopyFromAnother(other._threshSliders);

	        //forget the old custom image (don't dispose it in case someone else uses and points to it)
	        _myCustomImg_from_sysFile?.RmvOwner(this);
	        _myCustomImg_from_sysFile = null;
	        //reference the custom image, if it exists:
	        _myCustomImg_from_sysFile = other._myCustomImg_from_sysFile;
	        _myCustomImg_from_sysFile?.AddOwner(this);
	    }

	    static void CopyToggleSilent(UnityEngine.UI.Toggle dst, UnityEngine.UI.Toggle src) {
	        if (dst == null || src == null) return;
	        dst.SetIsOnWithoutNotify(src.isOn);
	    }


	    public WhatImageToSend_CTRLNET _whatImageToSend { get; private set; } = WhatImageToSend_CTRLNET.Depth;
	    public HowToResizeImg_CTRLNET _customImg_howResize { get; private set; } = HowToResizeImg_CTRLNET.ScaleToFit_InnerFit;
	    public static string HowToResizeImg_tostr(HowToResizeImg_CTRLNET how){
	        switch (how){//Automatic1111 needs exact string, with spaces (no longer accepts integers, from May2024).
	            case HowToResizeImg_CTRLNET.Stretch:  return "Just Resize";       //so, using this method to convert to str.
	            case HowToResizeImg_CTRLNET.ScaleToFit_InnerFit: return "Crop and Resize";
	            case HowToResizeImg_CTRLNET.Envelope_OutterFit: return "Resize and Fill";  //inside 'sd-webui-controlnet/scripts/enums.py'
	            default: return "Just Resize";
	        }
	    }


	    public Texture2D GetCustomImg_sysFile_disposableCpy(){
	        if(_myCustomImg_from_sysFile == null || _myCustomImg_from_sysFile.tex == null){ return null; }
	        Texture2D src = _myCustomImg_from_sysFile.tex;
	        if (src.width < 1 || src.height < 1) return null;
	        // EncodeToPNG / TextureToBase64 need a CPU-readable RGBA bitmap.
	        // Graphics.CopyTexture only updates GPU memory and leaves EncodeToPNG with blank/garbage pixels.
	        if (src.isReadable){
	            var copy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
	            copy.filterMode = src.filterMode;
	            copy.SetPixels32(src.GetPixels32());
	            copy.Apply(updateMipmaps: false, makeNoLongerReadable: false);
	            return copy;
	        }
	        var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32);
	        try {
		        Graphics.Blit(src, rt);
		        return TextureTools_SPZ.RenderTextureToTexture2D(rt);
	        } finally {
		        RenderTexture.ReleaseTemporary(rt);
	        }
	    }

	    /// <summary>
	    /// Clown preview PNG as Forge ControlNet <c>image</c> (same encode path as CustomFile).
	    /// </summary>
	    public Texture2D GetCryptomattePreview_disposableCpy(){
	        Texture srcTex = CryptoPreviewTexOrPlaceholder(returnPlaceholderIfNone: true);
	        var src = srcTex as Texture2D;
	        if (src == null || src.width < 1 || src.height < 1) return null;
	        if (src.isReadable){
	            var copy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
	            copy.filterMode = src.filterMode;
	            copy.SetPixels32(src.GetPixels32());
	            copy.Apply(updateMipmaps: false, makeNoLongerReadable: false);
	            return copy;
	        }
	        var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32);
	        try {
		        Graphics.Blit(src, rt);
		        return TextureTools_SPZ.RenderTextureToTexture2D(rt);
	        } finally {
		        RenderTexture.ReleaseTemporary(rt);
	        }
	    }

	    /// <summary>
	    /// Flux.2 Klein img2img pixel co-opt (model None): CustomFile / ContentCam only.
	    /// Mesh Depth is structure via SD_KleinStructureChannel (ImageStitch), never init_images.
	    /// </summary>
	    public bool IsKleinImg2ImgInitSource(){
	        return HasValidKleinImg2ImgInit();
	    }

	    /// <summary>True when a CustomFile bitmap is still loaded (even if what-to-send was cleared).</summary>
	    public bool HasLoadedCustomFileBitmap() =>
	        _myCustomImg_from_sysFile != null && _myCustomImg_from_sysFile.tex != null;

	    /// <summary>True only when a real pixel init bitmap can be produced (not Depth structure).</summary>
	    public bool HasValidKleinImg2ImgInit(){
	        var cams = UserCameras_MGR.instance != null ? UserCameras_MGR.instance.camTextures : null;
	        if (_whatImageToSend == WhatImageToSend_CTRLNET.CustomFile)
	            return HasLoadedCustomFileBitmap();
	        if (_whatImageToSend == WhatImageToSend_CTRLNET.ContentCam)
	            return cams != null && cams._contentCam_RT_ref != null;
	        return false;
	    }

	    /// <summary>Disposable RGB pixel init for Klein img2img. Caller must Destroy. Never Depth.</summary>
	    public Texture2D TryGetDisposableKleinImg2ImgInit(out string sourceLabel){
	        sourceLabel = "";
	        if (!HasValidKleinImg2ImgInit()) return null;
	        if (_whatImageToSend == WhatImageToSend_CTRLNET.CustomFile){
	            Texture2D cpy = GetCustomImg_sysFile_disposableCpy();
	            if (cpy == null) return null;
	            sourceLabel = "CustomFile";
	            return cpy;
	        }
	        if (_whatImageToSend == WhatImageToSend_CTRLNET.ContentCam){
	            var cams = UserCameras_MGR.instance != null ? UserCameras_MGR.instance.camTextures : null;
	            if (cams == null) return null;
	            Texture2D view = cams.GetDisposable_ContentCamTexture(applyInpaintColorLayer: true);
	            if (view == null) return null;
	            sourceLabel = "ContentCam";
	            return view;
	        }
	        return null;
	    }



	    // For example to also show this texture in some preview-thumbnail elsewhere.
	    // Beware, the texture might be destroyed, so your thumb might show black.
	    public Texture getTexture_ref_ownedBySomeone( bool returnPlaceholder_ifNone=false ){
	        if(UserCameras_MGR.instance==null || UserCameras_MGR.instance.camTextures==null){
	            return returnPlaceholder_ifNone ? null : _withoutImage_texture;
	        }
	        var cams = UserCameras_MGR.instance.camTextures;
	        switch (_whatImageToSend){
	            //NOTICE: return null, not a placeholder image. This is safer:
	            case WhatImageToSend_CTRLNET.None:  return returnPlaceholder_ifNone?null : _withoutImage_texture; 
	            case WhatImageToSend_CTRLNET.Depth:  return cams._SD_depthCam_RT_R32_contrast;
	            case WhatImageToSend_CTRLNET.Normals: return cams._normalsCam_RT_ref;
	            case WhatImageToSend_CTRLNET.VertexColors: return cams._vertexColorsCam_RT_ref;
	            case WhatImageToSend_CTRLNET.ContentCam:  return cams._contentCam_RT_ref;
	            case WhatImageToSend_CTRLNET.CustomFile: return _myCustomImg_from_sysFile?.tex;
	            case WhatImageToSend_CTRLNET.Cryptomatte: return CryptoPreviewTexOrPlaceholder(returnPlaceholder_ifNone);
	            default:  Debug.LogError("unknown WhatImageToSend");  break;
	        }
	        return null;
	    }


	    void Update(){
	        //keep updating, because render taxture might be destroyed and new one allocated, during resizing, etc.
	        Texture whatToShow =  getTexture_ref_ownedBySomeone( returnPlaceholder_ifNone:true );
	        CameraTexType texType = UserCameras_Permissions.convert(_whatImageToSend);
	        _rawImage.ShowTexture_dontOwn( whatToShow, 0, isGenerated:false, texType );
	    }


	    void OnDestroy(){
	        SpzUiThemeOps.ThemeChanged -= ApplyThemeTokens;
	        if(_wholeGraphic_button!=null){ _wholeGraphic_button._onMouseClick -= OnMyGraphicClick; }
	        ControlNetUnit_ImagesDisplay.OnSome_CTRLNet_graphicClicked -= this.OnSomeCtrlNet_GraphicClicked;
	        _myCustomImg_from_sysFile?.RmvOwner(this);
	        _myCustomImg_from_sysFile = null; //don't Dispose() - there might be other objects still pointing to this.
	        if (_cryptoPreviewTex != null) {
	            UnityEngine.Object.DestroyImmediate(_cryptoPreviewTex);
	            _cryptoPreviewTex = null;
	        }
	    }

	    void Awake(){
	        _wholeGraphic_button._onMouseClick += OnMyGraphicClick;
	        ControlNetUnit_ImagesDisplay.OnSome_CTRLNet_graphicClicked += this.OnSomeCtrlNet_GraphicClicked;
	        Init_GraphicContextMenu();
	        SpzUiThemeOps.ThemeChanged += ApplyThemeTokens;
	        ApplyThemeTokens();
	    }

	    /// <summary>
	    /// Context menu was only chrome'd on open — Leave SPZ while open left Nomad SolidSquare/TMP sticky
	    /// until reopen. ApplyContextMenuChrome self-silos RestoreBoundChromeUnder on builtin.
	    /// </summary>
	    void ApplyThemeTokens() {
	        if (_contextMenu_gameObj != null)
	            SpzUiThemeOps.ApplyContextMenuChrome(_contextMenu_gameObj);
	    }

    
	    void Init_GraphicContextMenu(){
	        EnsureCryptomatteSendToggle();
	        BindWhatToSend(_imgToSend_none_toggle, WhatImageToSend_CTRLNET.None);
	        BindWhatToSend(_imgToSend_depth_toggle, WhatImageToSend_CTRLNET.Depth);
	        BindWhatToSend(_imgToSend_normals_toggle, WhatImageToSend_CTRLNET.Normals);
	        BindWhatToSend(_imgToSend_vertexColors_toggle, WhatImageToSend_CTRLNET.VertexColors);
	        BindWhatToSend(_imgToSend_contentCam_toggle, WhatImageToSend_CTRLNET.ContentCam);
	        BindWhatToSend(_imgToSend_customFile_toggle, WhatImageToSend_CTRLNET.CustomFile);
	        BindWhatToSend(_imgToSend_cryptomatte_toggle, WhatImageToSend_CTRLNET.Cryptomatte);

	        BindHowResize(_customImg_scale_toggle, HowToResizeImg_CTRLNET.Stretch);
	        BindHowResize(_customImg_innerFit_toggle, HowToResizeImg_CTRLNET.ScaleToFit_InnerFit);
	        BindHowResize(_customImg_envelope_toggle, HowToResizeImg_CTRLNET.Envelope_OutterFit);

	        if (_contextMenu_gameObj != null)
	            _contextMenu_gameObj.SetActive(true);//enables ToggleGroups while we flick one of their toggles.
	        if(_sendToggles_neverAltered && _imgToSend_depth_toggle != null){ _imgToSend_depth_toggle.isOn = true; }
	        if (_customImg_innerFit_toggle != null)
	            _customImg_innerFit_toggle.isOn = true;
	        if (_contextMenu_gameObj != null)
	            _contextMenu_gameObj.SetActive(false);
	        if (_contextMenu_resize_ifCustom_go != null)
	            _contextMenu_resize_ifCustom_go.SetActive(false);
	    }

	    void BindWhatToSend(Toggle toggle, WhatImageToSend_CTRLNET what){
	        if (toggle == null) return;
	        toggle.onValueChanged.AddListener((isOn)=>OnWhatToSendToggle(isOn, what));
	    }

	    void BindHowResize(Toggle toggle, HowToResizeImg_CTRLNET how){
	        if (toggle == null) return;
	        toggle.onValueChanged.AddListener((isOn)=>OnCustomImage_HowResize(isOn, how));
	    }

	    /// <summary>
	    /// Extra tap on every ControlNet slot (same menu as Depth/CustomFile). Cloned at runtime
	    /// so all 5 units get Cryptomatte without a prefab reserialize.
	    /// </summary>
	    void EnsureCryptomatteSendToggle() {
	        if (_imgToSend_cryptomatte_toggle != null) return;
	        if (_imgToSend_customFile_toggle == null) return;
	        Transform parent = _imgToSend_customFile_toggle.transform.parent;
	        var go = UnityEngine.Object.Instantiate(_imgToSend_customFile_toggle.gameObject, parent);
	        go.name = "Cryptomatte";
	        go.transform.SetSiblingIndex(_imgToSend_customFile_toggle.transform.GetSiblingIndex() + 1);
	        _imgToSend_cryptomatte_toggle = go.GetComponent<Toggle>();
	        if (_imgToSend_cryptomatte_toggle == null) {
	            UnityEngine.Object.Destroy(go);
	            return;
	        }
	        _imgToSend_cryptomatte_toggle.group = _imgToSend_customFile_toggle.group;
	        _imgToSend_cryptomatte_toggle.SetIsOnWithoutNotify(false);
	        _imgToSend_cryptomatte_toggle.onValueChanged.RemoveAllListeners();
	        foreach (var tmp in go.GetComponentsInChildren<TextMeshProUGUI>(true))
	            tmp.text = "Cryptomatte";
	        if (_contextMenu_gameObj != null && _contextMenu_gameObj.activeSelf)
	            ApplyThemeTokens();
	    }

	    Texture CryptoPreviewTexOrPlaceholder(bool returnPlaceholderIfNone) {
	        string path = CryptomatteCapture.LastPreviewPath;
	        if (string.IsNullOrEmpty(path) || !File.Exists(path)) {
	            if (!string.IsNullOrEmpty(CryptomatteCapture.LastWrittenExr)) {
	                string dir = Path.GetDirectoryName(CryptomatteCapture.LastWrittenExr);
	                string beside = string.IsNullOrEmpty(dir) ? "" : Path.Combine(dir, "cryptomatte_preview.png");
	                if (!string.IsNullOrEmpty(beside) && File.Exists(beside))
	                    path = beside;
	            }
	        }
	        if (string.IsNullOrEmpty(path) || !File.Exists(path))
	            return returnPlaceholderIfNone ? null : _withoutImage_texture;
	        long ticks = 0;
	        try { ticks = File.GetLastWriteTimeUtc(path).Ticks; } catch { /* */ }
	        if (_cryptoPreviewTex != null && path == _cryptoPreviewPath && ticks != 0 && ticks == _cryptoPreviewWriteTicks)
	            return _cryptoPreviewTex;
	        if (_cryptoPreviewTex != null)
	            UnityEngine.Object.DestroyImmediate(_cryptoPreviewTex);
	        _cryptoPreviewTex = null;
	        _cryptoPreviewPath = path;
	        _cryptoPreviewWriteTicks = ticks;
	        byte[] data;
	        try { data = File.ReadAllBytes(path); }
	        catch { return returnPlaceholderIfNone ? null : _withoutImage_texture; }
	        var tex = new Texture2D(2, 2, TextureFormat.RGB24, false);
	        if (!tex.LoadImage(data)) {
	            UnityEngine.Object.DestroyImmediate(tex);
	            return returnPlaceholderIfNone ? null : _withoutImage_texture;
	        }
	        tex.filterMode = FilterMode.Point;
	        _cryptoPreviewTex = tex;
	        return _cryptoPreviewTex;
	    }


	    void OnWhatToSendToggle( bool isOn,  WhatImageToSend_CTRLNET what, bool allowOpenFileNow=true ){
	        if(!isOn){ return; }
	        if(what == _whatImageToSend){ return; }//avoid duplicate invocations, especially when CopyFromOther()
	        _whatImageToSend = what;
	        _sendToggles_neverAltered = false;

	        if (what == WhatImageToSend_CTRLNET.CustomFile  &&  allowOpenFileNow){
	            LoadCustomImage( onChosen );
	            void onChosen() =>_contextMenu_resize_ifCustom_go.SetActive(_myCustomImg_from_sysFile != null);
	        }else if (what == WhatImageToSend_CTRLNET.CustomFile){
	            // Agent/MCP / restore path: keep existing file, show resize controls when a bitmap is present.
	            _contextMenu_resize_ifCustom_go.SetActive(_myCustomImg_from_sysFile != null);
	        }else{
	            _contextMenu_resize_ifCustom_go.SetActive(false);
	        }
	        //Notify, because changing our image might have changed the type we are considerd to be (depth, normals etc)
	        //our type is also inferred from the image, so maybe we are no longer considered "depth" etc:
	        _threshSliders.OnUnitAltered();
	        var unit = GetComponentInParent<ControlNetUnit_UI>();
	        if (unit != null) {
	            unit.RefreshSlotHeader();
	            unit.RefreshBoundChromeSelection();
	        }
	    }


	    void OnCustomImage_HowResize(bool isOn, HowToResizeImg_CTRLNET how){
	        if (!isOn){ return; }
	        if(how == _customImg_howResize){ return; }//avoid duplicate invocations, especially when CopyFromOther()
	        _customImg_howResize = how;
	        var unit = GetComponentInParent<ControlNetUnit_UI>();
	        if (unit != null)
	            unit.RefreshBoundChromeSelection();
	    }


	    void OnMyGraphicClick( int buttonIx ){
	        ControlNetUnit_ImagesDisplay.OnSome_CTRLNet_graphicClicked?.Invoke(this, buttonIx);
	    }

	    void OnSomeCtrlNet_GraphicClicked(ControlNetUnit_ImagesDisplay menu, int mouseButtonIx){
	        if (menu!=this || mouseButtonIx != 1){ 
	            _contextMenu_gameObj.SetActive(false); 
	            return; 
	        }
	        //else, self AND right mouse button:
	        bool wasActive = _contextMenu_gameObj.activeSelf;
	        _contextMenu_gameObj.SetActive( !wasActive );
	        if (_contextMenu_gameObj.activeSelf)
	            ApplyThemeTokens();
	    }


	    void LoadCustomImage(Action onChosen){
	        FileBrowser.SetFilters(true, new FileBrowser.Filter("Images", "png", "jpg", "jpeg"));
	        FileBrowser.SetDefaultFilter("png");
        
	        FileBrowser.ShowLoadDialog( (paths) => {
	            // Success
	            OnLoadCustomImage_FileChosen(paths, onChosen);
	        }, 
	        () => {
	            // Cancelled - pass null/empty to handle "no choice" logic
	            OnLoadCustomImage_FileChosen(null, onChosen);
	        },
	        FileBrowser.PickMode.Files, false, null, null, "Load Image", "Load");
	    }


	    // Changed signature to string[]
	    void OnLoadCustomImage_FileChosen(string[] files, Action onChosen){

	        invoke_OnMainThread();

	        void invoke_OnMainThread(){
	            _myCustomImg_from_sysFile?.RmvOwner(this);//don't dispose, some other owners might be pointing to it.
	            _myCustomImg_from_sysFile = null;

	            if(files == null || files.Length== 0){ onChosen(); return; }
	            string path = files[0]; // Get the first selected file path

	            if (string.IsNullOrEmpty(path) || !File.Exists(path)){ onChosen(); return; }

	            byte[] fileData;
	            try { fileData = File.ReadAllBytes(path); }
	            catch {
	                onChosen();
	                return;
	            }

	            // The size here is a placeholder, it will be replaced by LoadImage
	            Texture2D texture = new Texture2D( 2, 2,  GraphicsFormat.R8G8B8A8_UNorm,  mipCount:0,
	                                               TextureCreationFlags.DontInitializePixels,  
	                                               new MipmapLimitDescriptor(useMipmapLimit:false,"Default") );
	            bool isLoaded = texture.LoadImage(fileData); // Load the image data into the texture

	            if (!isLoaded){
	                Debug.LogError("Failed to load image from path: " + path);
	                if (texture != null){ DestroyImmediate(texture); }
	                onChosen();
	                return;
	            }// Else, the texture is loaded successfully

	            _myCustomImg_from_sysFile = new Texture2D_withOwners(ref texture, initialOwner:this);
	            onChosen();
	        }

	    }


	    /// <summary>
	    /// Set "what to send" without opening the CustomFile picker unless requested.
	    /// Used by agent/MCP and Klein preset cleanup.
	    /// </summary>
	    public bool TrySetWhatImageToSend(WhatImageToSend_CTRLNET what, bool allowOpenFileDialog = false){
	        Toggle target = null;
	        switch (what){
	            case WhatImageToSend_CTRLNET.None: target = _imgToSend_none_toggle; break;
	            case WhatImageToSend_CTRLNET.Depth: target = _imgToSend_depth_toggle; break;
	            case WhatImageToSend_CTRLNET.Normals: target = _imgToSend_normals_toggle; break;
	            case WhatImageToSend_CTRLNET.VertexColors: target = _imgToSend_vertexColors_toggle; break;
	            case WhatImageToSend_CTRLNET.ContentCam: target = _imgToSend_contentCam_toggle; break;
	            case WhatImageToSend_CTRLNET.CustomFile: target = _imgToSend_customFile_toggle; break;
	            case WhatImageToSend_CTRLNET.Cryptomatte:
	                EnsureCryptomatteSendToggle();
	                target = _imgToSend_cryptomatte_toggle;
	                break;
	            default: return false;
	        }
	        if (target == null) return false;
	        bool menuWas = _contextMenu_gameObj != null && _contextMenu_gameObj.activeSelf;
	        if (_contextMenu_gameObj != null) _contextMenu_gameObj.SetActive(true);
	        OnWhatToSendToggle(true, what, allowOpenFileNow: allowOpenFileDialog);
	        if (!target.isOn) target.isOn = true;
	        if (_contextMenu_gameObj != null) _contextMenu_gameObj.SetActive(menuWas);
	        return _whatImageToSend == what;
	    }

	    public void Save(int ix, ControlNetUnit_SL unit_sl, string dataDir){
	        unit_sl.whatImageToSend = _whatImageToSend.ToString();
	        unit_sl.customImg_howResize = _customImg_howResize.ToString();

	        if (_myCustomImg_from_sysFile!=null){ 
	            string pathInDataFolder = $"_ctrl_custom_img_{ix}.png";
	            ProjectSaveLoad_Helper.Save_Tex2D_To_DataFolder(_myCustomImg_from_sysFile.tex, dataDir, pathInDataFolder);
	            unit_sl.myCustomImg = pathInDataFolder;
	        }
	    }


	    public void Load(ControlNetUnit_SL unit_sl, string dataDir){
	        object parsedWhatToSend;
	        bool parsed = Enum.TryParse( typeof(WhatImageToSend_CTRLNET), unit_sl.whatImageToSend, out parsedWhatToSend);
	        _whatImageToSend = parsed? (WhatImageToSend_CTRLNET)parsedWhatToSend : WhatImageToSend_CTRLNET.Depth;
	        switch (_whatImageToSend){
	            case WhatImageToSend_CTRLNET.None: _imgToSend_none_toggle.isOn = true;  break;
	            case WhatImageToSend_CTRLNET.Depth: _imgToSend_depth_toggle.isOn = true;  break;
	            case WhatImageToSend_CTRLNET.Normals: _imgToSend_normals_toggle.isOn = true;  break;
	            case WhatImageToSend_CTRLNET.VertexColors: _imgToSend_vertexColors_toggle.isOn = true; break;
	            case WhatImageToSend_CTRLNET.ContentCam: _imgToSend_contentCam_toggle.isOn = true;  break;
	            case WhatImageToSend_CTRLNET.CustomFile: _imgToSend_customFile_toggle.SetIsOnWithoutNotify(true);  break;
	            case WhatImageToSend_CTRLNET.Cryptomatte:
	                EnsureCryptomatteSendToggle();
	                if (_imgToSend_cryptomatte_toggle != null)
	                    _imgToSend_cryptomatte_toggle.isOn = true;
	                break;
	            default:  Debug.LogError("unknown WhatImageToSend during Load()");  break;
	        }
	        object howResize;
	        parsed = Enum.TryParse( typeof(HowToResizeImg_CTRLNET), unit_sl.customImg_howResize, out howResize);
	        _customImg_howResize = parsed? (HowToResizeImg_CTRLNET)howResize : HowToResizeImg_CTRLNET.ScaleToFit_InnerFit;

	        LoadCustomTex(unit_sl, dataDir);
	    }


	    void LoadCustomTex(ControlNetUnit_SL unit_sl, string dataDir){
	        if(_myCustomImg_from_sysFile != null){ 
	            _myCustomImg_from_sysFile.RmvOwner(this);
	            _myCustomImg_from_sysFile = null;
	        }
	        Texture2D tex = ProjectSaveLoad_Helper.Load_Texture2D_from_DataFolder(dataDir, unit_sl.myCustomImg,
	                                                                    GraphicsFormat.R8G8B8A8_UNorm, GraphicsFormat.R8G8B8A8_UNorm);
	        if(tex != null){ 
	            _myCustomImg_from_sysFile = new Texture2D_withOwners(ref tex, initialOwner:this); 
	        }
	    }

	}
}//end namespace
