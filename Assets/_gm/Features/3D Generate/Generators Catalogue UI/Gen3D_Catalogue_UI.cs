using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using Newtonsoft.Json;

namespace spz {

	// represents a panel, to show what 3D generators are available for a download.
	// For example Trellis, Dora, etc. Shows them as rows inside a scrollable list.
	public class Gen3D_Catalogue_UI : MonoBehaviour {

	    public static Gen3D_Catalogue_UI instance { get; private set; } = null;

	    [SerializeField] GameObject _whole_panel_GO;

	    [SerializeField] Transform _rows_parent;
	    [SerializeField] Gen3D_CatalogueRow_UI _row_PREFAB;
	    [SerializeField] Transform _moreToCome_text;
	    [Space(10)]
	    [SerializeField] Button _close_button;
	    [SerializeField] Button _close_surface;
	    [SerializeField] Button _discord_button;
	    [SerializeField] Button _openDownloadManager_button;

	    public Gen3D_Catalogue_StatusText_UI statusText => _statusText;
	    [SerializeField] Gen3D_Catalogue_StatusText_UI _statusText;

	    // Where can we obtain a file that contains a list of generators.
	    // We keep several links, in case one of them is unavailable.
	    static readonly List<string> _catalogue_urls = new List<string>() {
	        "https://raw.githubusercontent.com/IgorAherne/stable-projectorz-gen3d-list/main/avail-generators.txt",
	        "https://sourceforge.net/p/stable-projectorz-gen3d-list/code/ci/main/tree/avail-generators.txt?format=raw",
	    };

	    Coroutine _fetchCatalogue_crtn;

	    [System.Serializable]
	    class CatalogueData {
	        public List<GeneratorEntry> generators;
	    }

	    [System.Serializable]
	    class GeneratorEntry {
	        public string title;
	        public string description;
	        public List<string> images;
	        public string info_url;
	        public Gen3D_CatalogueRow_UI.DownloadInfo download;
	        public bool nonCommercial;
	        public string onReadyMessage = "Downloaded. Double-click its 'run-fp16.bat' file";
	        /// <summary>Optional gist extras (phase 3). Missing → R4.0 filesystem pack detect. Not a global med-vram path.</summary>
	        public string launch_dir;
	        public List<string> bats;
	        public int port;
	    }


	    void ClearExistingRows(){// Remove all existing catalogue entries
	        for (int i = _rows_parent.childCount - 1; i >= 0; i--) {
	            Transform child = _rows_parent.GetChild(i);
	            if(child == _moreToCome_text){ continue; }//always allow this text to exist.
	            Destroy(child.gameObject);
	        }
	    }

	    IEnumerator FetchCatalogue_crtn()
	    {
	        ClearExistingRows();

	        // Try each URL until we get a successful response
	        for (int urlIndex = 0; urlIndex < _catalogue_urls.Count; urlIndex++)
	        {
	            string currentUrl = _catalogue_urls[urlIndex];

	            using (UnityWebRequest www = UnityWebRequest.Get(currentUrl))
	            {
	                yield return www.SendWebRequest();
	                if (www.result != UnityWebRequest.Result.Success) { continue; }

	                try{
	                    // Use Newtonsoft.Json instead of JsonUtility
	                    CatalogueData data = JsonConvert.DeserializeObject<CatalogueData>(www.downloadHandler.text);
	                    if (data == null || data.generators == null) { continue; }

	                    foreach (var entry in data.generators) { SpawnRow(entry); }
	                    AttachLandedRowsToHub();
	                    _fetchCatalogue_crtn = null;
	                    yield break; // Successfully loaded and processed
	                }
	                catch (System.Exception e){
	                    #if UNITY_EDITOR
	                    Debug.LogError($"Failed to parse catalogue JSON from {currentUrl}: {e.Message}");
	                    #endif
	                }
	            }
	        }
	        string msg = "Failed to fetch the catalogue from all URLs. Check the internet connection";
	        if (_statusText != null)
	            _statusText.ShowStatusText(msg, 3);
	        _fetchCatalogue_crtn = null;
	    } 

	    void SpawnRow(GeneratorEntry entry) {
	        if (entry == null || _row_PREFAB == null || _rows_parent == null) return;
	        if(entry.download == null
	           || string.IsNullOrWhiteSpace(entry.download.extract_path)
	           || string.IsNullOrWhiteSpace(entry.download.zip_name)){
	            return;
	        }
	        var row = GameObject.Instantiate(_row_PREFAB, _rows_parent);
	        var arg = new Gen3D_CatalogueRow_UI.CatalogueRow_initArg {
	            imageUrls = entry.images,
	            title = entry.title,
	            description = entry.description,
	            download_info = entry.download,
	            info_url = entry.info_url,
	            isNonCommercial = entry.nonCommercial,
	            onReadyMessage = entry.onReadyMessage,
	        };
	        row.Init(this, arg);
	        if (_moreToCome_text != null)
	            _moreToCome_text.SetAsLastSibling();
	    }

	    public void AttachLandedRowsToHub(){
	        if(_rows_parent == null){ return; }
	        var rows = _rows_parent.GetComponentsInChildren<Gen3D_CatalogueRow_UI>(true);
	        for(int i = 0; i < rows.Length; i++){
	            rows[i].TryAttachLandedFolderToHub();
	        }
	        // Bookkeeping only. Opening the 3D catalogue must not pop the hub dock.
	        if(DownloadManager2.instance != null){
	            DownloadManager2.instance.RequestDockRebuild();
	        }
	    }

	    public void Show(){
	        if (_whole_panel_GO == null){ return; }
	        _whole_panel_GO.SetActive(true);
	        EnsureDownloadManagerButton();
	        if(_fetchCatalogue_crtn == null){
	            _fetchCatalogue_crtn = StartCoroutine(FetchCatalogue_crtn());
	        }
	    }

	    public void Hide(){
	        if (_fetchCatalogue_crtn != null){
	            StopCoroutine(_fetchCatalogue_crtn);
	            _fetchCatalogue_crtn = null;
	        }
	        if (_whole_panel_GO != null)
	            _whole_panel_GO.SetActive(false);
	    }

	    void OnJoinDiscordButton(){
	        Application.OpenURL("https://discord.gg/aWbnX2qan2");
	    }

	    void Awake(){
	        if(instance != null){ DestroyImmediate(this); return; }
	        instance = this;
	        if (_close_button != null) _close_button.onClick.AddListener( ()=>Hide() );
	        if (_close_surface != null) _close_surface.onClick.AddListener( ()=>Hide() );
	        if (_discord_button != null) _discord_button.onClick.AddListener( OnJoinDiscordButton );
	        SpzUiThemeOps.ThemeChanged += ApplyDownloadManagerTheme;
	        EnsureDownloadManagerButton();
	    }

	    void OnEnable(){
	        ApplyDownloadManagerTheme();
	    }

	    void OnDestroy(){
	        SpzUiThemeOps.ThemeChanged -= ApplyDownloadManagerTheme;
	        if(_openDownloadManager_button != null){
	            SpzUiThemeOps.RestoreBoundChromeUnder(_openDownloadManager_button.transform);
	        }
	        if(instance == this){ instance = null; }
	    }

	    void Start(){
	        Hide(); //begin disabled.
	    }

	    /// <summary>
	    /// Overlay header control (upper-left). Reopens the hub dock after Close X without starting a GET.
	    /// Spec R1 / R1.9 — Downloads / Download Manager. docs/specs/download-manager-2.
	    /// </summary>
	    void EnsureDownloadManagerButton(){
	        Transform host = ResolveDownloadManagerHost();
	        if(_openDownloadManager_button != null){
	            BindDownloadManagerButton(_openDownloadManager_button, host);
	            return;
	        }
	        if(host == null){ return; }
	        var existing = host.Find("DownloadManager_Open");
	        if(existing != null){
	            var existingBtn = existing.GetComponent<Button>();
	            if(existingBtn == null){
	                existingBtn = existing.gameObject.AddComponent<Button>();
	            }
	            _openDownloadManager_button = existingBtn;
	            BindDownloadManagerButton(_openDownloadManager_button, host);
	            return;
	        }

	        var go = new GameObject("DownloadManager_Open", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
	        go.layer = host.gameObject.layer;
	        go.transform.SetParent(host, false);
	        var le = go.GetComponent<LayoutElement>();
	        le.ignoreLayout = true;
	        le.minWidth = -1f;
	        le.minHeight = -1f;
	        le.preferredWidth = -1f;
	        le.preferredHeight = -1f;
	        le.flexibleWidth = -1f;
	        le.flexibleHeight = -1f;
	        var img = go.GetComponent<Image>();
	        img.raycastTarget = true;
	        // Row download/inspect use this sliced atlas with Image.color white. Cream tint on
	        // that sprite double-stains the pill. Fallback cream is for a sprite-less Image.
	        Image chromeSrc = null;
	        if(_close_button != null){ chromeSrc = _close_button.GetComponent<Image>(); }
	        if(chromeSrc != null && chromeSrc.sprite != null){
	            img.sprite = chromeSrc.sprite;
	            img.type = chromeSrc.type;
	            img.pixelsPerUnitMultiplier = 1.5f;
	            img.color = Color.white;
	        } else {
	            img.color = new Color(0.93f, 0.86f, 0.74f, 1f);
	        }
	        _openDownloadManager_button = go.GetComponent<Button>();
	        _openDownloadManager_button.targetGraphic = img;
	        _openDownloadManager_button.navigation = new Navigation{ mode = Navigation.Mode.None };
	        var labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer));
	        labelGo.transform.SetParent(go.transform, false);
	        var lrt = labelGo.GetComponent<RectTransform>();
	        lrt.anchorMin = Vector2.zero;
	        lrt.anchorMax = Vector2.one;
	        lrt.offsetMin = Vector2.zero;
	        lrt.offsetMax = Vector2.zero;
	        var tmp = labelGo.AddComponent<TextMeshProUGUI>();
	        var headerTmp = host.GetComponentInChildren<TextMeshProUGUI>(true);
	        if(headerTmp != null && headerTmp.font != null){
	            tmp.font = headerTmp.font;
	            tmp.fontSharedMaterial = headerTmp.fontSharedMaterial;
	        } else if(TMP_Settings.defaultFontAsset != null){
	            tmp.font = TMP_Settings.defaultFontAsset;
	        }
	        tmp.text = "Download Manager";
	        tmp.alignment = TextAlignmentOptions.Center;
	        tmp.fontSize = 13f;
	        tmp.color = new Color(0.21176471f, 0.21176471f, 0.21176471f, 1f);
	        tmp.enableWordWrapping = false;
	        tmp.overflowMode = TextOverflowModes.Ellipsis;
	        tmp.raycastTarget = false;
	        BindDownloadManagerButton(_openDownloadManager_button, host);
	    }

	    Transform ResolveDownloadManagerHost(){
	        if(_close_button != null){ return _close_button.transform.parent; }
	        if(_whole_panel_GO != null){ return _whole_panel_GO.transform; }
	        return null;
	    }

	    void BindDownloadManagerButton(Button btn, Transform host){
	        if(btn == null){ return; }
	        btn.onClick.RemoveListener(OnOpenDownloadManager);
	        btn.onClick.AddListener(OnOpenDownloadManager);
	        btn.interactable = true;
	        var face = btn.GetComponent<Image>();
	        if(face != null){
	            face.raycastTarget = true;
	            btn.targetGraphic = face;
	        }
	        var rt = btn.transform as RectTransform;
	        if(rt != null){
	            rt.anchorMin = new Vector2(0f, 1f);
	            rt.anchorMax = new Vector2(0f, 1f);
	            rt.pivot = new Vector2(0f, 1f);
	            float insetX = ProjectUiScale.Space(1);
	            float insetY = ProjectUiScale.Space(1);
	            float height = ProjectUiScale.Space(4);
	            if(_close_button != null){
	                var closeRt = _close_button.transform as RectTransform;
	                if(closeRt != null){
	                    insetX = Mathf.Abs(closeRt.anchoredPosition.x);
	                    if(insetX < 1f){ insetX = ProjectUiScale.Space(1); }
	                    insetY = Mathf.Abs(closeRt.anchoredPosition.y);
	                    if(insetY < 1f){ insetY = ProjectUiScale.Space(1); }
	                    if(closeRt.sizeDelta.y > 1f){ height = closeRt.sizeDelta.y; }
	                }
	            }
	            rt.anchoredPosition = new Vector2(insetX, -insetY);
	            rt.sizeDelta = new Vector2(ProjectUiScale.Space(22), height);
	        }
	        if(host != null){ btn.transform.SetAsLastSibling(); }
	        var tipUi = btn.GetComponent<CanShowTooltip_UI>() ?? btn.gameObject.AddComponent<CanShowTooltip_UI>();
	        tipUi.set_overrideMessage("Open Download Manager to see downloads, start a generator, or uninstall one.");
	        ApplyDownloadManagerTheme();
	    }

	    void OnOpenDownloadManager(){
	        AttachLandedRowsToHub();
	        DownloadManager2.EnsureExists().OpenDock();
	    }

	    void ApplyDownloadManagerTheme(){
	        if(_openDownloadManager_button == null){ return; }
	        if(!SpzUiThemeOps.ShouldRecolorBoundChrome){
	            SpzUiThemeOps.RestoreBoundChromeUnder(_openDownloadManager_button.transform);
	            return;
	        }
	        var t = SpzUiThemeOps.Active;
	        if(t == null){ return; }
	        var img = _openDownloadManager_button.GetComponent<Image>();
	        if(img != null){ SpzUiThemeOps.ApplyBoundChromeGraphic(img, t.controlBg); }
	        SpzUiThemeOps.ApplyBoundChromeSelectable(_openDownloadManager_button, t.controlBg, t.accent);
	        var tmp = _openDownloadManager_button.GetComponentInChildren<TextMeshProUGUI>(true);
	        if(tmp != null){
	            SpzUiThemeOps.ApplyBoundChromeCompactToolLabelTmp(tmp, t.textPrimary, tmp.fontSize);
	        }
	    }
	}
}//end namespace
