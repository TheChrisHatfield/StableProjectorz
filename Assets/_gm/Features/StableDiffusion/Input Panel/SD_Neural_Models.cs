using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;


namespace spz {

	[Serializable]
	public class SDModelItem{
	    public string title;
	    public string model_name;
	    public string hash;
	    public string sha256;
	    public string filename;
	    public string config = null;
	    // Add other fields as needed
	}

	[Serializable]
	public class SDModelsList{
	    public SDModelItem[] models;
	    public static SDModelsList CreateFromJSON(string jsonString){
	        if (string.IsNullOrWhiteSpace(jsonString)) return null;
	        try {
	            var settings = new JsonSerializerSettings{ TypeNameHandling = TypeNameHandling.Auto, };
	            return JsonConvert.DeserializeObject<SDModelsList>("{\"models\":" + jsonString + "}", settings);
	        } catch {
	            return null;
	        }
	    }
	}


	public class SD_Neural_Models : MonoBehaviour{
	    public static SD_Neural_Models instance { get; private set; } = null;

	    [SerializeField] TMP_Dropdown _modelsDropdown;
	    [SerializeField] Animation _isLoading_anim;
	    [Space(10)]
	    [SerializeField] SlideOut_Widget_UI _getModes_slideOut;
	    [SerializeField] Button _loadFromDiskButton;
	    bool _loadFromDiskWired;
	    Button _refreshListButton;
	    TextMeshProUGUI _refreshStatusLabel;
	    bool _refreshRunning;
	    bool _refreshQueued;
	    bool _announceRefreshResult;
	    bool _modelsFetchApplied;
	    int _refreshGeneration;
	    float _refreshStatusHideAt = -1f;

	    public string selectedModel_name => GetSelectedModel_name();
	    public static Action<SDModelsList> Act_ListOfModelsReceived { get; set; } = null;

    
	    // Can be invoked for performance reasons, for example before the Delighting shadow-removal algorithm.
	    // This is to save VRAM.  Only invoke if needed, because loading the SD model back - takes time.
	    // Model will be automatically loaded into VRAM during next Gen Art.
	    public void UnloadModelCheckpoint(){
	        StartCoroutine( UnloadModelCheckpoint_crtn() );
	    }


	    [Serializable]
	    public class SD_UnloadModelPacket{
	        public string sd_model_checkpoint; //neural net used for Stable Diffusion. For example "ema-pruned-1.5"
	    }

	    IEnumerator UnloadModelCheckpoint_crtn(){
	        UnityWebRequest request = new UnityWebRequest(Connection_MGR.A1111_SD_API_URL + "/unload-checkpoint", "POST");
	        try {
	            var packet = new SD_UnloadModelPacket(){
	                sd_model_checkpoint = selectedModel_name,
	            };
	            string json = JsonUtility.ToJson(packet);
	            byte[] jsonToSend = new System.Text.UTF8Encoding().GetBytes(json);
	            request.uploadHandler = new UploadHandlerRaw(jsonToSend);
	            request.downloadHandler = new DownloadHandlerBuffer();

	            yield return request.SendWebRequest();

	            bool isBad = request.result == UnityWebRequest.Result.ConnectionError;
	            isBad |= request.result == UnityWebRequest.Result.ProtocolError;
	            Debug.Log("UnloadModelCheckpoint() result: " + request.result);
	        } finally {
	            request.Dispose();
	        }
	    }


	    bool _isFetchingModels = false;
	    /// <summary>True when dropdown has a real checkpoint (not empty/none/disconnect placeholder).</summary>
	    public bool HasValidModels => knowsValidModels();
	    bool knowsValidModels(){
	        var options = _modelsDropdown.options;
	        foreach(var o in options){
	            if (string.IsNullOrEmpty(o.text)) { continue; }
	            string txtLower = o.text.ToLower();
	            if (txtLower=="none") { continue; }
	            if (SdDisconnectPlaceholder.IsPlaceholder(txtLower)){ continue; }
	            return true;
	        }
	        return false;
	    }

	    public void ShowNotYetConnected() {
	        SdDisconnectPlaceholder.ApplyTo(_modelsDropdown);
	    }


	    // We remember the time when we pick an entry in the dropdown.
	    // This helps to prevent overwriting our selection (after a current model query that we send periodically).
	    // If we already sent a command to pick a model recently.
	    float _timeOf_SelectedTheModel = -9999;
	    /// <summary>Last dropdown name that is a real checkpoint. A LoRA file must not replace it.</summary>
	    string _acceptedCheckpointName;
	    string _announcedNf4Stem;
	    string _announcedWideFlux2Stem;

	    //if we loaded from a save-file, we migth want to select a model.
	    //If we are not connected, this model won't be in the dropdown.
	    //But we can try to find it as soon a we connect next time;
	    string _preferedModelName_viaLoad = "";

	    /// <summary>True while a loaded SPZ named a checkpoint that is not in the dropdown yet.</summary>
	    public bool HasPendingProjectModel => !string.IsNullOrEmpty(_preferedModelName_viaLoad);

	    /// <summary>
	    /// The saved checkpoint is not in a populated catalog. Stop blocking the adaptive default.
	    /// An empty catalog still waits.
	    /// </summary>
	    public bool AbandonPendingProjectModelIfMissing(){
	        if (string.IsNullOrEmpty(_preferedModelName_viaLoad)) return false;
	        if (_modelsDropdown == null || _modelsDropdown.options.Count == 0) return false;
	        if (CatalogContainsCheckpoint(ListCheckpointNames(), _preferedModelName_viaLoad)) return false;
	        _preferedModelName_viaLoad = "";
	        return true;
	    }

	    public static bool CatalogContainsCheckpoint(System.Collections.Generic.IList<string> catalog, string wanted){
	        if (catalog == null || catalog.Count == 0 || string.IsNullOrEmpty(wanted)) return false;
	        string want = NormalizeCheckpointPrefer(wanted);
	        for (int i = 0; i < catalog.Count; i++){
	            if (string.Equals(NormalizeCheckpointPrefer(catalog[i]), want, StringComparison.OrdinalIgnoreCase))
	                return true;
	        }
	        return false;
	    }


	    public void Save(SD_GenSettingsInput_UI settingsSL){
	        settingsSL.neural_models = new SD_InputNeuralModels_SL();
	        settingsSL.neural_models.selectedModel_name = selectedModel_name;
	    }

	    public void Load(SD_GenSettingsInput_UI from_this){
	        if (from_this == null || from_this.neural_models == null || _modelsDropdown == null) return;
	        SD_InputNeuralModels_SL m = from_this.neural_models;
	        int newIndex = FindIndex_inDropdown( m.selectedModel_name );
	        if(newIndex == -1){
	            _preferedModelName_viaLoad = m.selectedModel_name;
	            return;
	        }
	        _preferedModelName_viaLoad = "";
	        _modelsDropdown.value = newIndex;//will invoke our callback, and send JSON to SD.
	    }


	    void Awake(){
	        if(instance != null){ DestroyImmediate(this); return; }
	        instance = this;
	    }

	    void Start(){
	        _modelsDropdown.onValueChanged.AddListener( OnDropdown_EntryPicked );
	        StartCoroutine( EnsureFetchStarted_crtn() );
	        SD_Options_Fetcher.Act_onOptionsRetrieved += OnOptionsReceived;
	        SD_Options_Fetcher.Act_onWillSendOptions_AmmendPlz += OnWillSendOptions_AmmendPlz;
	        SD_Options_Fetcher.Act_OnSendOptions_done += OnSendOptions_done;
	        EnsureLoadFromDiskButton();
	        EnsureModelRefreshButton();
	        SpzUiThemeOps.ThemeChanged -= ThemeModelRefreshButton;
	        SpzUiThemeOps.ThemeChanged += ThemeModelRefreshButton;
	    }

	    Coroutine _catalogFetch;

	    void OnDestroy(){
	        SD_Options_Fetcher.Act_onOptionsRetrieved -= OnOptionsReceived;
	        SD_Options_Fetcher.Act_onWillSendOptions_AmmendPlz -= OnWillSendOptions_AmmendPlz;
	        SD_Options_Fetcher.Act_OnSendOptions_done -= OnSendOptions_done;
	        SpzUiThemeOps.ThemeChanged -= ThemeModelRefreshButton;
	        if (_catalogFetch != null && Coroutines_MGR.instance != null)
	            Coroutines_MGR.instance?.StopCoroutine(_catalogFetch);
	        if (ReferenceEquals(instance, this))
	            instance = null;
	    }

	    void EnsureLoadFromDiskButton(){
	        if (_loadFromDiskButton == null)
	            _loadFromDiskWired = false;
	        if (_loadFromDiskWired && _loadFromDiskButton != null) return;
	        if (_getModes_slideOut == null) return;
	        if (_loadFromDiskButton == null)
	            _loadFromDiskButton = SD_WeightFileImport.EnsureFromDiskButton(
	                _getModes_slideOut, SD_WeightFileImport.Kind.Checkpoint, BrowseAndImportCheckpoint);
	        if (_loadFromDiskButton == null) return;
	        _loadFromDiskButton.onClick.RemoveListener(BrowseAndImportCheckpoint);
	        _loadFromDiskButton.onClick.AddListener(BrowseAndImportCheckpoint);
	        _loadFromDiskWired = true;
	    }

	    public void BrowseAndImportCheckpoint(){
	        SD_WeightFileImport.BrowseAndImport(SD_WeightFileImport.Kind.Checkpoint);
	    }

	    /// <summary>Ask WebUI to rescan checkpoints, then poll /sd-models (drag-drop and the Refresh button).</summary>
	    public void RequestImmediateModelsFetch(){
	        if (Coroutines_MGR.instance == null) return;
	        _refreshQueued = true;
	        if (_refreshRunning) return;
	        int generation = ++_refreshGeneration;
	        Coroutines_MGR.instance?.StartCoroutine(RefreshCheckpointsThenModels_crtn(generation));
	    }

	    IEnumerator RefreshCheckpointsThenModels_crtn(int generation){
	        _refreshRunning = true;
	        bool applied = false;
	        try {
	            while (_refreshQueued) {
	                _refreshQueued = false;
	                while (_isFetchingModels)
	                    yield return null;
	                string baseUrl = Connection_MGR.A1111_SD_API_URL;
	                if (!string.IsNullOrEmpty(baseUrl) && Connection_MGR.is_sd_connected) {
	                    var refresh = new UnityWebRequest(baseUrl + "/refresh-checkpoints", "POST");
	                    try {
	                        refresh.uploadHandler = new UploadHandlerRaw(Array.Empty<byte>());
	                        refresh.downloadHandler = new DownloadHandlerBuffer();
	                        yield return refresh.SendWebRequest();
	                    } finally {
	                        refresh.Dispose();
	                    }
	                }
	                yield return GetModels_crtn();
	                applied = _modelsFetchApplied;
	            }
	        } finally {
	            _refreshRunning = false;
	        }
	        if (this == null || generation != _refreshGeneration)
	            yield break;
	        if (_refreshQueued)
	            RequestImmediateModelsFetch();
	        else
	            AnnounceRefreshResult(applied);
	    }

	    void OnRefreshModelListClicked(){
	        _announceRefreshResult = true;
	        ShowRefreshStatus("Refreshing…", 0f);
	        Viewport_StatusText.instance?.ShowStatusText("Refreshing model list…", false, 30f, false);
	        if (Coroutines_MGR.instance == null) {
	            AnnounceRefreshResult(false);
	            return;
	        }
	        RequestImmediateModelsFetch();
	    }

	    void AnnounceRefreshResult(bool applied){
	        if (!_announceRefreshResult) return;
	        _announceRefreshResult = false;
	        var hub = StableDiffusion_Hub.instance;
	        bool generating = !applied && hub != null && hub._generating;
	        string local = applied ? "Refresh complete" : (generating ? "Busy generating" : "Refresh failed");
	        string status = applied
	            ? "Model list refresh complete."
	            : (generating
	                ? "Can't refresh the model list while generating."
	                : "Model list refresh failed.");
	        ShowRefreshStatus(local, 4f);
	        Viewport_StatusText.instance?.ShowStatusText(status, false, 4f, false);
	    }

	    void ShowRefreshStatus(string text, float hideAfterSeconds){
	        EnsureRefreshStatusLabel();
	        if (_refreshStatusLabel == null) return;
	        _refreshStatusLabel.text = text;
	        _refreshStatusLabel.gameObject.SetActive(true);
	        _refreshStatusHideAt = hideAfterSeconds > 0f ? Time.time + hideAfterSeconds : -1f;
	        PlaceRefreshStatusLabel();
	        ThemeRefreshStatusLabel();
	    }

	    void HideRefreshStatus(){
	        _refreshStatusHideAt = -1f;
	        if (_refreshStatusLabel != null)
	            _refreshStatusLabel.gameObject.SetActive(false);
	    }

	    void EnsureModelRefreshButton(){
	        if (_modelsDropdown == null) return;
	        RestoreModelCaptionInset();
	        const string buttonName = "ModelListRefresh";
	        if (_refreshListButton != null && _refreshListButton.transform.Find("Glyph") == null) {
	            Destroy(_refreshListButton.gameObject);
	            _refreshListButton = null;
	        }
	        if (_refreshListButton == null) {
	            var stale = _modelsDropdown.transform.Find(buttonName);
	            if (stale == null && _modelsDropdown.transform.parent != null)
	                stale = _modelsDropdown.transform.parent.Find(buttonName);
	            if (stale != null && stale.Find("Glyph") == null) {
	                Destroy(stale.gameObject);
	                stale = null;
	            }
	            if (stale != null)
	                _refreshListButton = stale.GetComponent<Button>();
	        }
	        if (_refreshListButton == null) {
	            var parent = _modelsDropdown.transform.parent != null
	                ? _modelsDropdown.transform.parent
	                : _modelsDropdown.transform;
	            var go = new GameObject(buttonName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
	            go.transform.SetParent(parent, false);
	            var le = go.GetComponent<LayoutElement>();
	            le.ignoreLayout = true;
	            var rt = go.GetComponent<RectTransform>();
	            rt.sizeDelta = new Vector2(22f, 22f);
	            var face = go.GetComponent<Image>();
	            face.sprite = ModelRefreshFaceSprite();
	            face.type = Image.Type.Simple;
	            face.color = ModelRefreshFaceColor();
	            face.raycastTarget = true;
	            _refreshListButton = go.GetComponent<Button>();
	            _refreshListButton.targetGraphic = face;
	            var glyphGo = new GameObject("Glyph", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
	            glyphGo.transform.SetParent(go.transform, false);
	            var glyphRt = glyphGo.GetComponent<RectTransform>();
	            glyphRt.anchorMin = new Vector2(0.16f, 0.16f);
	            glyphRt.anchorMax = new Vector2(0.84f, 0.84f);
	            glyphRt.offsetMin = Vector2.zero;
	            glyphRt.offsetMax = Vector2.zero;
	            var glyph = glyphGo.GetComponent<Image>();
	            glyph.sprite = ModelRefreshArrowSprite();
	            glyph.color = ModelRefreshInkColor();
	            glyph.raycastTarget = false;
	        }
	        _refreshListButton.onClick.RemoveListener(OnRefreshModelListClicked);
	        _refreshListButton.onClick.AddListener(OnRefreshModelListClicked);
	        EnsureRefreshStatusLabel();
	        PlaceModelRefreshButton();
	        ThemeModelRefreshButton();
	    }

	    void EnsureRefreshStatusLabel(){
	        if (_refreshListButton == null) return;
	        if (_refreshStatusLabel != null) return;
	        const string labelName = "ModelListRefreshStatus";
	        var parent = _refreshListButton.transform.parent;
	        var existing = parent != null ? parent.Find(labelName) : null;
	        if (existing != null)
	            _refreshStatusLabel = existing.GetComponent<TextMeshProUGUI>();
	        if (_refreshStatusLabel == null) {
	            var go = new GameObject(labelName, typeof(RectTransform));
	            go.transform.SetParent(parent, false);
	            var le = go.AddComponent<LayoutElement>();
	            le.ignoreLayout = true;
	            _refreshStatusLabel = go.AddComponent<TextMeshProUGUI>();
	            _refreshStatusLabel.fontSize = 12f;
	            _refreshStatusLabel.alignment = TextAlignmentOptions.MidlineRight;
	            _refreshStatusLabel.enableWordWrapping = false;
	            _refreshStatusLabel.overflowMode = TextOverflowModes.Ellipsis;
	            _refreshStatusLabel.raycastTarget = false;
	            if (TMP_Settings.defaultFontAsset != null)
	                _refreshStatusLabel.font = TMP_Settings.defaultFontAsset;
	            var rt = go.GetComponent<RectTransform>();
	            rt.sizeDelta = new Vector2(168f, 18f);
	            go.SetActive(false);
	        }
	        ThemeRefreshStatusLabel();
	    }

	    void PlaceRefreshStatusLabel(){
	        if (_refreshStatusLabel == null || _refreshListButton == null) return;
	        var buttonRt = _refreshListButton.transform as RectTransform;
	        var parent = buttonRt != null ? buttonRt.parent as RectTransform : null;
	        var rt = _refreshStatusLabel.rectTransform;
	        if (buttonRt == null || parent == null) return;
	        if (rt.parent != parent)
	            rt.SetParent(parent, false);
	        rt.anchorMin = rt.anchorMax = parent.pivot;
	        rt.pivot = new Vector2(1f, 1f);
	        rt.sizeDelta = new Vector2(168f, 18f);
	        rt.anchoredPosition = buttonRt.anchoredPosition + new Vector2(-26f, -2f);
	        rt.SetSiblingIndex(buttonRt.GetSiblingIndex());
	    }

	    void ThemeRefreshStatusLabel(){
	        if (_refreshStatusLabel == null) return;
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome)
	            _refreshStatusLabel.color = ModelRefreshInkColor();
	        Color token = SpzUiThemeOps.ShouldRecolorBoundChrome
	            ? SpzUiThemeOps.Active.textPrimary
	            : ModelRefreshInkColor();
	        SpzUiThemeOps.ApplyBoundChromeTmp(_refreshStatusLabel, token, 12f);
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome)
	            _refreshStatusLabel.color = ModelRefreshInkColor();
	    }

	    void RestoreModelCaptionInset(){
	        if (_modelsDropdown == null || _modelsDropdown.captionText == null) return;
	        var captionRt = _modelsDropdown.captionText.rectTransform;
	        if (captionRt.offsetMax.x <= -90f)
	            captionRt.offsetMax = new Vector2(-28f, captionRt.offsetMax.y);
	    }

	    void PlaceModelRefreshButton(){
	        if (_refreshListButton == null || _modelsDropdown == null) return;
	        var dd = _modelsDropdown.transform as RectTransform;
	        var parent = dd != null ? dd.parent as RectTransform : null;
	        var rt = _refreshListButton.transform as RectTransform;
	        if (dd == null || parent == null || rt == null) return;
	        Vector3 below = dd.TransformPoint(new Vector3(dd.rect.xMax, dd.rect.yMin - 26f, 0f));
	        RectTransform host = parent;
	        while (host.parent is RectTransform up && !RectContainsWorld(host, below)) {
	            host = up;
	            if (host.GetComponent<Canvas>() != null)
	                break;
	        }
	        parent = host;
	        if (rt.parent != parent)
	            rt.SetParent(parent, false);
	        Camera cam = UiCameraFor(parent);
	        Vector3 worldBr = dd.TransformPoint(new Vector3(dd.rect.xMax, dd.rect.yMin, 0f));
	        Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, worldBr);
	        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, cam, out Vector2 local))
	            return;
	        rt.anchorMin = rt.anchorMax = parent.pivot;
	        rt.pivot = new Vector2(1f, 1f);
	        rt.sizeDelta = new Vector2(22f, 22f);
	        rt.anchoredPosition = local + new Vector2(0f, -4f);
	        rt.SetAsLastSibling();
	    }

	    static bool RectContainsWorld(RectTransform rt, Vector3 world){
	        Vector3 local = rt.InverseTransformPoint(world);
	        return rt.rect.Contains(new Vector2(local.x, local.y));
	    }

	    static Color ModelRefreshFaceColor(){
	        return new Color(0.91f, 0.84f, 0.75f, 1f);
	    }

	    static Color ModelRefreshInkColor(){
	        return new Color(0.28f, 0.20f, 0.14f, 1f);
	    }

	    static Sprite _modelRefreshFaceSprite;
	    static Sprite _modelRefreshArrowSprite;

	    static Sprite ModelRefreshFaceSprite(){
	        if (_modelRefreshFaceSprite != null) return _modelRefreshFaceSprite;
	        const int size = 32;
	        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
	        tex.wrapMode = TextureWrapMode.Clamp;
	        tex.filterMode = FilterMode.Bilinear;
	        float r = 5f;
	        for (int y = 0; y < size; y++) {
	            for (int x = 0; x < size; x++) {
	                float sd = DistToRoundedRect(x + 0.5f, y + 0.5f, size, size, r);
	                float a = Mathf.Clamp01(0.5f - sd);
	                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
	            }
	        }
	        tex.Apply(false, true);
	        _modelRefreshFaceSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
	        return _modelRefreshFaceSprite;
	    }

	    static Sprite ModelRefreshArrowSprite(){
	        if (_modelRefreshArrowSprite != null) return _modelRefreshArrowSprite;
	        const int size = 64;
	        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
	        tex.wrapMode = TextureWrapMode.Clamp;
	        tex.filterMode = FilterMode.Bilinear;
	        float cx = size * 0.5f;
	        float cy = size * 0.5f;
	        float radius = size * 0.30f;
	        float thick = size * 0.07f;
	        float arc0 = -2.35f;
	        float arc1 = 2.15f;
	        for (int y = 0; y < size; y++) {
	            for (int x = 0; x < size; x++) {
	                float dx = (x + 0.5f) - cx;
	                float dy = (y + 0.5f) - cy;
	                float dist = Mathf.Sqrt(dx * dx + dy * dy);
	                float ang = Mathf.Atan2(dy, dx);
	                float ring = Mathf.Abs(dist - radius) - thick * 0.5f;
	                bool onArc = AngInSweep(ang, arc0, arc1) && ring < 1.2f;
	                float head = ArrowHeadAlpha(dx, dy, radius, arc1);
	                float a = onArc ? Mathf.Clamp01(1f - ring) : 0f;
	                a = Mathf.Max(a, head);
	                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
	            }
	        }
	        tex.Apply(false, true);
	        _modelRefreshArrowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
	        return _modelRefreshArrowSprite;
	    }

	    static bool AngInSweep(float ang, float a0, float a1){
	        if (a0 <= a1) return ang >= a0 && ang <= a1;
	        return ang >= a0 || ang <= a1;
	    }

	    static float ArrowHeadAlpha(float dx, float dy, float radius, float tipAng){
	        float tipX = Mathf.Cos(tipAng) * radius;
	        float tipY = Mathf.Sin(tipAng) * radius;
	        float tx = -Mathf.Sin(tipAng);
	        float ty = Mathf.Cos(tipAng);
	        float px = dx - tipX;
	        float py = dy - tipY;
	        float along = px * tx + py * ty;
	        float across = px * (-ty) + py * tx;
	        float half = radius * 0.42f;
	        if (along < -2f || along > half) return 0f;
	        float width = (1f - along / half) * radius * 0.34f;
	        float d = Mathf.Abs(across) - width;
	        return Mathf.Clamp01(1f - d);
	    }

	    static float DistToRoundedRect(float x, float y, float w, float h, float r){
	        float cx = Mathf.Clamp(x, r, w - r);
	        float cy = Mathf.Clamp(y, r, h - r);
	        float dx = x - cx;
	        float dy = y - cy;
	        float outside = Mathf.Sqrt(dx * dx + dy * dy) - r;
	        if (x >= r && x <= w - r && y >= r && y <= h - r)
	            return -Mathf.Min(Mathf.Min(x, w - x), Mathf.Min(y, h - y));
	        return outside;
	    }

	    void ThemeModelRefreshButton(){
	        if (_refreshListButton == null) return;
	        var face = _refreshListButton.targetGraphic;
	        var glyph = _refreshListButton.transform.Find("Glyph")?.GetComponent<Image>();
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	        if (face != null) face.color = ModelRefreshFaceColor();
	            if (glyph != null) glyph.color = ModelRefreshInkColor();
	            SpzUiThemeOps.ApplyBoundChromeGraphic(face, ModelRefreshFaceColor());
	            if (glyph != null)
	                SpzUiThemeOps.ApplyBoundChromeIconTint(glyph, ModelRefreshInkColor());
	            ThemeRefreshStatusLabel();
	            return;
	        }
	        var tokens = SpzUiThemeOps.Active;
	        SpzUiThemeOps.ApplyBoundChromeGraphic(face, tokens.controlBg);
	        if (glyph != null)
	            SpzUiThemeOps.ApplyBoundChromeIconTint(glyph, tokens.textPrimary);
	        ThemeRefreshStatusLabel();
	    }

	    /// <summary>Prefer this checkpoint after list refresh (also selects immediately if already listed).</summary>
	    public void PreferModelWhenAvailable(string name){
	        if (string.IsNullOrEmpty(name)) return;
	        if (_modelsDropdown == null) {
	            _preferedModelName_viaLoad = NormalizeCheckpointPrefer(name);
	            return;
	        }
	        string want = NormalizeCheckpointPrefer(name);
	        _preferedModelName_viaLoad = want;
	        // Exact stem match only — IndexOf would pick flux-2… when wanting "flux".
	        int ix = _modelsDropdown.options.FindIndex(opt =>
	            opt.text != null
	            && string.Equals(NormalizeCheckpointPrefer(opt.text), want, StringComparison.OrdinalIgnoreCase));
	        if (ix >= 0) {
	            _preferedModelName_viaLoad = "";
	            if (_modelsDropdown.value == ix) {
	                // Same entry (e.g. overwrite of active checkpoint) — value= won't fire onValueChanged.
	                _timeOf_SelectedTheModel = Time.time;
	                EnsureKleinSdVaeSelected(GetSelectedModel_name());
	                SD_Options_Fetcher.instance?.SubmitOptions_Asap();
	            } else {
	                _modelsDropdown.value = ix;
	            }
	            _modelsDropdown.RefreshShownValue();
	        }
	    }

	    public static bool CheckpointStemsMatch(string a, string b){
	        return string.Equals(CheckpointStemOnly(a), CheckpointStemOnly(b), StringComparison.OrdinalIgnoreCase);
	    }

	    static string CheckpointStemOnly(string name){
	        string n = NormalizeCheckpointPrefer(name);
	        int slash = n.LastIndexOf('/');
	        if (slash >= 0 && slash < n.Length - 1) n = n.Substring(slash + 1);
	        return n;
	    }

	    static string NormalizeCheckpointPrefer(string name){
	        if (string.IsNullOrEmpty(name)) return "";
	        string n = name.Trim().Replace('\\', '/');
	        string exten = Path.GetExtension(n);
	        if (exten.IndexOf(".safetensors", StringComparison.OrdinalIgnoreCase) >= 0
	            || exten.IndexOf(".ckpt", StringComparison.OrdinalIgnoreCase) >= 0
	            || exten.IndexOf(".pt", StringComparison.OrdinalIgnoreCase) >= 0
	            || exten.IndexOf(".pth", StringComparison.OrdinalIgnoreCase) >= 0) {
	            string dir = Path.GetDirectoryName(n)?.Replace('\\', '/') ?? "";
	            string stem = Path.GetFileNameWithoutExtension(n);
	            return string.IsNullOrEmpty(dir) ? stem : (dir + "/" + stem);
	        }
	        return n;
	    }

	    /// <summary>True when screen point is over Model dropdown, visible slide-out, or this panel.</summary>
	    public bool ScreenPointHitsOwnership(Vector2 screenPoint){
	        Camera cam = UiCameraFor(transform);
	        if (transform is RectTransform root
	            && RectTransformUtility.RectangleContainsScreenPoint(root, screenPoint, cam))
	            return true;
	        if (_modelsDropdown != null
	            && _modelsDropdown.transform is RectTransform dd
	            && RectTransformUtility.RectangleContainsScreenPoint(dd, screenPoint, cam))
	            return true;
	        if (_refreshListButton != null
	            && _refreshListButton.transform is RectTransform refreshRt
	            && RectTransformUtility.RectangleContainsScreenPoint(refreshRt, screenPoint, cam))
	            return true;
	        if (_getModes_slideOut != null && _getModes_slideOut.isShowing
	            && _getModes_slideOut.transform is RectTransform slide
	            && RectTransformUtility.RectangleContainsScreenPoint(slide, screenPoint, cam))
	            return true;
	        return false;
	    }

	    static Camera UiCameraFor(Transform t){
	        var canvas = t != null ? t.GetComponentInParent<Canvas>() : null;
	        if (canvas == null) return null;
	        if (canvas.renderMode == RenderMode.ScreenSpaceOverlay) return null;
	        return canvas.worldCamera;
	    }

	    IEnumerator EnsureFetchStarted_crtn(){
	        while (Coroutines_MGR.instance == null)
	            yield return null;
	        _catalogFetch = Coroutines_MGR.instance.StartCoroutine( FetchContiniously_crtn() );
	    }

	    void Update(){
	        if (!_loadFromDiskWired)
	            EnsureLoadFromDiskButton();
	        if (_refreshListButton == null)
	            EnsureModelRefreshButton();
	        else
	            PlaceModelRefreshButton();
	        if (_refreshStatusLabel != null && _refreshStatusLabel.gameObject.activeSelf)
	            PlaceRefreshStatusLabel();
	        if (_refreshStatusHideAt > 0f && Time.time >= _refreshStatusHideAt)
	            HideRefreshStatus();
	        if (_getModes_slideOut == null || _modelsDropdown == null) return;
	        _getModes_slideOut._dontAutoHide = true;
	        _getModes_slideOut.Toggle_if_Different( _modelsDropdown.IsExpanded );
	    }


	    IEnumerator FetchContiniously_crtn(){
	        while (true){
	            if (SdDisconnectPlaceholder.ShouldHoldCatalogs()) {
	                SdDisconnectPlaceholder.ApplyToCatalogDropdowns();
	                yield return new WaitForSeconds(0.211f);
	                continue;
	            }
	            if (!Connection_MGR.is_sd_connected){ 
	                yield return new WaitForSeconds(0.211f); 
	                continue; 
	            }
	            if (!_isFetchingModels){
	                if (Coroutines_MGR.instance == null){
	                    yield return null;
	                    continue;
	                }
	                yield return Coroutines_MGR.instance.StartCoroutine( GetModels_crtn() );
	            }
	            dropdown_LoadedSavedModel_maybe();
	            SdAdaptiveModelStack.TryApplyStartupDefaults();
	            yield return new WaitForSeconds(3f);
	        }
	    }


	    void OnOptionsReceived(SD_OptionsPacket options){
	        if (options == null || _modelsDropdown == null) return;
	        if (SdDisconnectPlaceholder.ShouldHoldCatalogs()) return;
	        //to avoid overwriting with potentially old value if I recently sent "Set Current Model" to SD:
	        float elapsedSinceSendModel =  Time.time - _timeOf_SelectedTheModel;
	        if(elapsedSinceSendModel < 10){
	            return; 
	        }
        
	        string activeModel_name = StripExtensions(options.sd_model_checkpoint);
	        if (SD_OptionsPacket.CheckpointFileIsNetworkLoRA(activeModel_name)
	            || SD_OptionsPacket.CheckpointFileIsBitsAndBytesNf4(activeModel_name)
	            || SD_OptionsPacket.CheckpointFileIsUnsupportedFlux2Width(activeModel_name)){
	            int back = FindIndex_inDropdown(_acceptedCheckpointName);
	            if (back >= 0)
	                _modelsDropdown.SetValueWithoutNotify(back);
	            return;
	        }
	        _acceptedCheckpointName = activeModel_name;

	        int modelIndex = FindIndex_inDropdown(activeModel_name);
	        if(modelIndex >= 0){ 
	            _modelsDropdown.SetValueWithoutNotify(modelIndex);
	            return;
	        }
	        //else, not found in our list. This can happen during start.
        
	        if( string.IsNullOrEmpty(activeModel_name)  &&  knowsValidModels()){
	            //during first launch, webui might have '' as model in browser. 
	            //So we need to ignore this '' entry, and instead set a correct model as soon as we can:
	            SD_Options_Fetcher.instance?.SubmitOptions_Asap();
	        }else{
	            _modelsDropdown.options.Add( new TMP_Dropdown.OptionData(activeModel_name) );
	            _modelsDropdown.SetValueWithoutNotify( _modelsDropdown.options.Count-1 );
	        }
	    }


	    string StripExtensions( string modelName ){
	        if (string.IsNullOrEmpty(modelName)) return "";
	        string exten = Path.GetExtension(modelName);
	        // Use .Contains not ==
	        // Because extension can contain the some number like ".safetensors [12381248]":
	        if(exten.Contains(".safetensors") || exten.Contains(".pth")){ 
	            return Path.GetFileNameWithoutExtension(modelName); 
	        }
	        //NOTICE, it has no extension. Don't use Path.GetFileNameWithoutExtension here.
	        // otherwise you will have issues with names such as `sd_xl_base_1.0`
	        return modelName;
	    }


	    // If we loaded a project file, maybe we couldn't find required model back then.
	    // So, see if we can find it now, and set dropdown to that value if possible.
	    void dropdown_LoadedSavedModel_maybe(){
	        bool wantsLoaded = string.IsNullOrEmpty(_preferedModelName_viaLoad) == false;
	        if(!wantsLoaded){ return; }
	        if (_modelsDropdown == null || _modelsDropdown.options.Count == 0){ return; }
	        string want = NormalizeCheckpointPrefer(_preferedModelName_viaLoad);
	        int modelIndex = _modelsDropdown.options.FindIndex(opt =>
	            opt.text != null
	            && string.Equals(NormalizeCheckpointPrefer(opt.text), want, StringComparison.OrdinalIgnoreCase));
	        if(modelIndex>=0){ 
	            _preferedModelName_viaLoad = "";//found, no longer need to search for it.
	            using (SdAdaptiveModelStack.SuppressUserAdjust())
	                _modelsDropdown.value = modelIndex;//will invoke our callback, and send JSON to SD.
	        }
	    }


    
	    IEnumerator GetModels_crtn(){
	        _modelsFetchApplied = false;
	        //Don't send network request to webui if rendering, else it seems to stuck it sometimes.
	        var hub = StableDiffusion_Hub.instance;
	        if(hub == null || hub._generating){ yield break; }

	        _isFetchingModels = true;
	        try {
	            UnityWebRequest request = UnityWebRequest.Get(Connection_MGR.A1111_SD_API_URL + "/sd-models");
	            try {
	                yield return request.SendWebRequest();
	                if (this == null) yield break;

	                bool isBad = request.result == UnityWebRequest.Result.ConnectionError;
	                    isBad |= request.result == UnityWebRequest.Result.ProtocolError;
	                if (!isBad){
	                    string body = request.downloadHandler != null ? request.downloadHandler.text : null;
	                    SDModelsList listOfModels = SDModelsList.CreateFromJSON(body);
	                    if (listOfModels != null) {
	                        Act_ListOfModelsReceived?.Invoke(listOfModels);
	                        Populate_Dropdown(listOfModels);
	                        _modelsFetchApplied = true;
	                    }
	                }
	            } finally {
	                request.Dispose();
	            }
	        } finally {
	            _isFetchingModels = false;
	        }
	    }

    
	    void Populate_Dropdown(SDModelsList listOfModels){
	        if (SdDisconnectPlaceholder.ShouldHoldCatalogs()) return;
	        if (listOfModels == null || listOfModels.models == null || _modelsDropdown == null) return;
	        //extract into list the names without extensions:
	        var newOptions  =  new List<TMP_Dropdown.OptionData>( listOfModels.models.Length );
	        int droppedLoRAs = 0;
	        int droppedNf4 = 0;
	        string skippedNf4 = null;
	        int droppedWideFlux2 = 0;
	        string skippedWideFlux2 = null;
	        for(int i=0; i<listOfModels.models.Length; ++i){
	            string model_name = StripExtensions(listOfModels.models[i].model_name);
	            if (SD_OptionsPacket.CheckpointFileIsNetworkLoRA(model_name)){
	                droppedLoRAs++;
	                continue;
	            }
	            if (SD_OptionsPacket.CheckpointFileIsBitsAndBytesNf4(model_name)){
	                droppedNf4++;
	                if (skippedNf4 == null) skippedNf4 = model_name;
	                continue;
	            }
	            if (SD_OptionsPacket.CheckpointFileIsUnsupportedFlux2Width(model_name)){
	                droppedWideFlux2++;
	                if (skippedWideFlux2 == null) skippedWideFlux2 = model_name;
	                continue;
	            }
	            newOptions.Add( new TMP_Dropdown.OptionData(model_name) );
	        }
	        //compare the new names with existing:
	        bool different  =  newOptions.Count != _modelsDropdown.options.Count;

	        for(int i=0; i<newOptions.Count && !different; ++i){
	            different |= _modelsDropdown.options[i].text != newOptions[i].text;
	        }

	        if (droppedNf4 > 0 && skippedNf4 != _announcedNf4Stem){
	            _announcedNf4Stem = skippedNf4;
	            Viewport_StatusText.instance?.ShowStatusText(
	                SD_OptionsPacket.BitsAndBytesNf4SelectedAsCheckpointMessage(skippedNf4),
	                false, 12f, false);
	        }
	        if (droppedNf4 == 0 && droppedWideFlux2 > 0 && skippedWideFlux2 != _announcedWideFlux2Stem){
	            _announcedWideFlux2Stem = skippedWideFlux2;
	            Viewport_StatusText.instance?.ShowStatusText(
	                SD_OptionsPacket.UnsupportedFlux2WidthMessage(skippedWideFlux2),
	                false, 12f, false);
	        }

	        if(different){
	            if (droppedNf4 == 0 && droppedWideFlux2 == 0 && droppedLoRAs > 0){
	                Viewport_StatusText.instance?.ShowStatusText(
	                    "A LoRA in the checkpoint folder was left out of the model list. Add it with a <lora:name:1> prompt tag. Forge loads LoRAs from models/Lora.",
	                    false, 8, true);
	            }
	            int prevIx = _modelsDropdown.value;
	            string previousSelection = prevIx >= 0 && prevIx < _modelsDropdown.options.Count
	                ? _modelsDropdown.options[prevIx].text : "";
	            if (SD_OptionsPacket.CheckpointFileIsNetworkLoRA(previousSelection)
	                || SD_OptionsPacket.CheckpointFileIsBitsAndBytesNf4(previousSelection)
	                || SD_OptionsPacket.CheckpointFileIsUnsupportedFlux2Width(previousSelection))
	                previousSelection = _acceptedCheckpointName ?? "";
	            using (SdAdaptiveModelStack.SuppressUserAdjust()){
	            _modelsDropdown.ClearOptions();
	            _modelsDropdown.AddOptions(newOptions);
	            int newIndex = _modelsDropdown.options.FindIndex(opt => opt.text==previousSelection);
	            if (newIndex >= 0){  _modelsDropdown.value = newIndex;  }// doing 'dropdown.value ='   will invoke a callback.
	            }
	        }

	        _modelsDropdown.RefreshShownValue();//refresh text and image of currently shown option.
	    }

    
	    int FindIndex_inDropdown(string activeModel_name){
	        if (_modelsDropdown.options.Count==0){ return -1; }
	        return _modelsDropdown.options.FindIndex( opt=> opt.text==activeModel_name );
	    }


	    string GetSelectedModel_name(){
	        if (_modelsDropdown == null || _modelsDropdown.options.Count == 0){ return ""; }
	        int ix = _modelsDropdown.value;
	        if (ix < 0 || ix >= _modelsDropdown.options.Count){ return ""; }
	        string chosen = _modelsDropdown.options[ix].text;
	        if (SdDisconnectPlaceholder.IsPlaceholder(chosen)){ return ""; }
	        return chosen;
	    }

	    public List<string> ListCheckpointNames(){
	        var list = new List<string>();
	        if (_modelsDropdown == null) return list;
	        for (int i = 0; i < _modelsDropdown.options.Count; i++)
	            list.Add(_modelsDropdown.options[i].text);
	        return list;
	    }

	    /// <summary>Agent / MCP: select checkpoint by dropdown label or basename (e.g. flux-2-klein-4b).</summary>
	    public bool TrySelectModelByName(string name, out string resolvedName, out string error){
	        resolvedName = "";
	        error = null;
	        if (string.IsNullOrEmpty(name)){ error = "checkpoint name is empty"; return false; }
	        if (_modelsDropdown == null || _modelsDropdown.options.Count == 0){
	            error = "SD model dropdown is empty (not connected?)";
	            return false;
	        }
	        string want = NormalizeCheckpointPrefer(name.Trim());
	        int ix = _modelsDropdown.options.FindIndex(opt =>
	            opt.text != null
	            && string.Equals(NormalizeCheckpointPrefer(opt.text), want, StringComparison.OrdinalIgnoreCase));
	        if (ix < 0){
	            error = "checkpoint not in dropdown: " + want;
	            return false;
	        }
	        _modelsDropdown.value = ix;
	        _modelsDropdown.RefreshShownValue();
	        resolvedName = GetSelectedModel_name();
	        EnsureKleinSdVaeSelected(resolvedName);
	        EnsureKrea2SdVaeSelected(resolvedName);
	        try {
	            SD_ControlNetsList_UI.instance?.TryHealFamilyMismatchedModels();
	        } catch { /* CN list may be unavailable during early boot */ }
	        SD_Options_Fetcher.instance?.SubmitOptions_Asap();
	        return true;
	    }

	    /// <summary>
	    /// Klein ImageStitch / RefControl encode refs through the SD VAE dropdown.
	    /// forge_additional_modules alone is not enough — sd_vae=None breaks depth structure.
	    /// Always queues options sync so Neo receives sd_vae even when the dropdown already
	    /// shows Klein VAE (reselect does not fire onValueChanged).
	    /// </summary>
	    public static bool EnsureKleinSdVaeSelected(string checkpointName = null){
	        if (string.IsNullOrEmpty(checkpointName))
	            checkpointName = instance != null ? instance.GetSelectedModel_name() : null;
	        if (!SdCheckpointModuleTable.TryResolve(checkpointName, out var modules)
	            || modules.VaeModule != SD_OptionsPacket.KleinVaeModule)
	            return false;
	        var vae = SD_VAE.instance;
	        if (vae == null) return false;
	        string cur = vae.selectedVAE_name ?? "";
	        bool selected = SD_VAE.VaeLabelContainsToken(cur, modules.VaeMatchToken);
	        if (!selected){
	            // Prefer exact module filename, then stem.
	            selected = vae.TrySelectVAEByName(SD_OptionsPacket.KleinVaeModule, out _, out _)
	                || vae.TrySelectVAEByName("flux2_klein_4b_vae", out _, out _);
	        }
	        if (selected)
	            SD_Options_Fetcher.instance?.SubmitOptions_Asap();
	        return selected;
	    }

	    /// <summary>
	    /// Krea-2 encodes through the Qwen image VAE. Leaving the dropdown on ae / None
	    /// desyncs the saved SPZ from the VAE the options packet forces on send.
	    /// </summary>
	    public static bool EnsureKrea2SdVaeSelected(string checkpointName = null){
	        if (string.IsNullOrEmpty(checkpointName))
	            checkpointName = instance != null ? instance.GetSelectedModel_name() : null;
	        if (!SdCheckpointModuleTable.TryResolve(checkpointName, out var modules)
	            || modules.VaeModule != SD_OptionsPacket.Krea2VaeModule)
	            return false;
	        var vae = SD_VAE.instance;
	        if (vae == null) return false;
	        string cur = vae.selectedVAE_name ?? "";
	        bool selected = SD_VAE.VaeLabelContainsToken(cur, modules.VaeMatchToken);
	        if (!selected){
	            selected = vae.TrySelectVAEByName(SD_OptionsPacket.Krea2VaeModule, out _, out _)
	                || vae.TrySelectVAEByName("qwen_image_vae", out _, out _)
	                || vae.TrySelectVAEByName("qwen_image", out _, out _);
	        }
	        if (selected)
	            SD_Options_Fetcher.instance?.SubmitOptions_Asap();
	        return selected;
	    }



	    void OnWillSendOptions_AmmendPlz(SD_OptionsPacket payload){
	        if(!knowsValidModels()){ return; }
	        string selectedModel_name = GetSelectedModel_name();
	        if(selectedModel_name == ""){ return; }
	        if (SD_OptionsPacket.CheckpointFileIsNetworkLoRA(selectedModel_name)
	            || SD_OptionsPacket.CheckpointFileIsBitsAndBytesNf4(selectedModel_name)
	            || SD_OptionsPacket.CheckpointFileIsUnsupportedFlux2Width(selectedModel_name)){
	            // The live options packet can still name the bad file. Posting it again
	            // reloads that checkpoint. Swap back to the last good model, or send no name.
	            if (SD_OptionsPacket.CheckpointFileIsNetworkLoRA(payload.sd_model_checkpoint)
	                || SD_OptionsPacket.CheckpointFileIsBitsAndBytesNf4(payload.sd_model_checkpoint)
	                || SD_OptionsPacket.CheckpointFileIsUnsupportedFlux2Width(payload.sd_model_checkpoint)){
	                string safe = _acceptedCheckpointName;
	                if (!string.IsNullOrEmpty(safe)
	                    && !SD_OptionsPacket.CheckpointFileIsNetworkLoRA(safe)
	                    && !SD_OptionsPacket.CheckpointFileIsBitsAndBytesNf4(safe)
	                    && !SD_OptionsPacket.CheckpointFileIsUnsupportedFlux2Width(safe))
	                    selectedModel_name = safe;
	                else {
	                    payload.sd_model_checkpoint = "";
	                    return;
	                }
	            } else return;
	        }
	        // Anima with no Qwen3 0.6B file asserts inside Forge if this name is posted.
	        // Leave a live other checkpoint alone. Do not reload Anima until the file exists.
	        SdForgeExternalModules.TryListInstalled(out var installedModules);
	        if (SdCheckpointModuleTable.TryAnimaMissingTextEncoderMessage(selectedModel_name, installedModules, out _)){
	            string live = payload.sd_model_checkpoint ?? "";
	            bool liveIsAnima = live.Length == 0 || SD_OptionsPacket.CheckpointLooksAnima(live);
	            if (!liveIsAnima) return;
	            string safe = _acceptedCheckpointName;
	            if (!string.IsNullOrEmpty(safe)
	                && !SD_OptionsPacket.CheckpointLooksAnima(safe)
	                && !SD_OptionsPacket.CheckpointFileIsNetworkLoRA(safe)
	                && !SD_OptionsPacket.CheckpointFileIsBitsAndBytesNf4(safe)
	                && !SD_OptionsPacket.CheckpointFileIsUnsupportedFlux2Width(safe))
	                selectedModel_name = safe;
	            else {
	                payload.sd_model_checkpoint = "";
	                return;
	            }
	        }
	        payload.sd_model_checkpoint = selectedModel_name;
	        if (SdCheckpointModuleTable.TryResolve(selectedModel_name, installedModules, out var modules)){
	            payload.forge_additional_modules = modules.AdditionalModules;
	            string vaeName = SD_VAE.instance != null ? SD_VAE.instance.selectedVAE_name : null;
	            payload.sd_vae = modules.ResolveOutboundVae(vaeName);
	        } else {
	            // Leaving Klein/Krea modules without clearing sticks on SD1.5/XL loads.
	            payload.forge_additional_modules = System.Array.Empty<string>();
	        }
	    }


	    void OnDropdown_EntryPicked(int ix){
	        string selectedModel = GetSelectedModel_name();
	        if(selectedModel == ""){ return; }
	        if (SD_OptionsPacket.CheckpointFileIsNetworkLoRA(selectedModel)
	            || SD_OptionsPacket.CheckpointFileIsBitsAndBytesNf4(selectedModel)
	            || SD_OptionsPacket.CheckpointFileIsUnsupportedFlux2Width(selectedModel)){
	            Viewport_StatusText.instance?.ShowStatusText(
	                SD_OptionsPacket.CheckpointFileIsBitsAndBytesNf4(selectedModel)
	                    ? SD_OptionsPacket.BitsAndBytesNf4SelectedAsCheckpointMessage(selectedModel)
	                    : SD_OptionsPacket.CheckpointFileIsUnsupportedFlux2Width(selectedModel)
	                        ? SD_OptionsPacket.UnsupportedFlux2WidthMessage(selectedModel)
	                        : SD_OptionsPacket.NetworkLoRASelectedAsCheckpointMessage(selectedModel),
	                false, 12f, false);
	            int back = FindIndex_inDropdown(_acceptedCheckpointName);
	            if (back >= 0)
	                _modelsDropdown.SetValueWithoutNotify(back);
	            return;
	        }
	        SdForgeExternalModules.TryListInstalled(out var animaModules);
	        bool animaWaiting = SdCheckpointModuleTable.TryAnimaMissingTextEncoderMessage(
	            selectedModel, animaModules, out string animaText);
	        if (animaWaiting)
	            Viewport_StatusText.instance?.ShowStatusText(animaText, false, 12f, false);
	        else
	            _acceptedCheckpointName = selectedModel;
	        // Populate VAE, sampler, steps, CFG, and ControlNet for this checkpoint.
	        // A project load is ignored inside ApplyForUserCheckpointPick.
	        SdAdaptiveModelStack.ApplyForUserCheckpointPick(selectedModel);
	        // A project load or catalog refresh restores a saved VAE. Forcing the family VAE here
	        // puts qwen_image back on a file that already chose a different one.
	        if (!SdAdaptiveModelStack.IsLoadingFile && !SdAdaptiveModelStack.IsProgrammaticWrite){
	            EnsureKleinSdVaeSelected(selectedModel);
	            EnsureKrea2SdVaeSelected(selectedModel);
	        }
	        SD_Options_Fetcher.instance?.SubmitOptions_Asap();

	        _timeOf_SelectedTheModel =  Time.time;
	        ActivateDropdown(false);
	    }

	    void OnSendOptions_done(UnityWebRequest.Result rslt, string msg){
	        ActivateDropdown(true);
	    }

	    void ActivateDropdown(bool isActivate){
	        if (_modelsDropdown != null)
		        _modelsDropdown.interactable = isActivate;
	        if (_isLoading_anim == null) return;
	        _isLoading_anim.gameObject.SetActive(!isActivate);
	        if (!isActivate){
	            _isLoading_anim.Play();
	        }else{
	            _isLoading_anim.Stop();
	        }
	    }
	}
}//end namespace
