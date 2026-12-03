using System.Collections;
using System.Collections.Generic;
using System.IO;
using SimpleFileBrowser;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace spz {

	public class RestartTheWebui_Trellis : RestartTheWebui{

	    [SerializeField] protected SlideOut_Widget_UI _precision_sliderOut;
	    [Space(10)]
	    [SerializeField] Toggle _fp16_toggle; //for setting precision (full, half)
	    [SerializeField] Toggle _fp32_toggle;

	    const string Gen3dLoadingStickyMsg = "3D generator is loading";
	    const float Gen3dReadyTimeoutSec = 300f;

	    Coroutine _waitForGen3dReady_crtn;
	    float _loadNotifyStartedAt = -1f;
	    DownloadManager2PackFamily _launchFamily = DownloadManager2PackFamily.Unknown;
	    RectTransform _packPickerRoot;
	    Transform _packPickerRows;
	    float _ignorePickerCloseUntil;
	    string _manualOverrideBat;
	    bool _launchArmed;
	    readonly List<RaycastResult> _pickerRaycastHits = new List<RaycastResult>(16);

	    protected override bool ClearsSdCatalogOnLaunch => false;
	    protected override bool UsesSdWebuiLaunchHelpers => false;

	    protected override string OnWillLaunchWebui_AdjustArgs(string path){
	        return path;
	    }

	    protected override string OnWillLaunchWebui_ExtraArgs(){
	        if (_launchFamily != DownloadManager2PackFamily.Trellis101
	            && _launchFamily != DownloadManager2PackFamily.Unknown)
	            return "";
	        string name = Path.GetFileName(LaunchFilepath ?? "");
	        bool trellisBat = name.Equals("run-fp16.bat", System.StringComparison.OrdinalIgnoreCase)
	                          || name.Equals("run.bat", System.StringComparison.OrdinalIgnoreCase);
	        if (_launchFamily == DownloadManager2PackFamily.Unknown && !trellisBat)
	            return "";
	        return _fp16_toggle != null && _fp16_toggle.isOn ? "--precision half" : "--precision full";
	    }

	    protected override void OnProcessStarted(uint pid, bool showExternalWindows) {
	        _ = pid;
	        _ = showExternalWindows;
	        BeginGen3dReadyWait();
	    }

	    void BeginGen3dReadyWait() {
	        _loadNotifyStartedAt = Time.realtimeSinceStartup;
	        ShowGen3dLoadingNotification();
	        if (_waitForGen3dReady_crtn != null)
	            StopCoroutine(_waitForGen3dReady_crtn);
	        _waitForGen3dReady_crtn = StartCoroutine(WaitForGen3dReadyCoroutine());
	        if (_waitForGen3dReady_crtn == null)
	            ClearGen3dLoadingNotification("3D generator wait could not start.", false);
	    }

	    void ShowGen3dLoadingNotification() {
	        if (Viewport_StatusText.instance == null) return;
	        if (_loadNotifyStartedAt < 0f)
	            _loadNotifyStartedAt = Time.realtimeSinceStartup;
	        float progress01 = LaunchWebUIBatFile.ModelLoadApproach01(Time.realtimeSinceStartup - _loadNotifyStartedAt);
	        int pct = Mathf.Clamp(Mathf.RoundToInt(progress01 * 100f), 1, 95);
	        string msg = Gen3dLoadingStickyMsg + "  " + pct + "%";
	        Viewport_StatusText.instance.ShowStatusText(msg, false, 120f, true);
	        Viewport_StatusText.instance.ShowStickyMsg(msg, new Color(1f, 0.85f, 0.35f, 1f));
	        Viewport_StatusText.instance.ReportProgress(progress01);
	    }

	    void ClearGen3dLoadingNotification(string readyOrFailMsg, bool ok) {
	        _loadNotifyStartedAt = -1f;
	        if (Viewport_StatusText.instance == null) return;
	        if (ok)
	            Viewport_StatusText.instance.ReportProgress(1f);
	        Viewport_StatusText.instance.StopStickyMsg(Gen3dLoadingStickyMsg);
	        Viewport_StatusText.instance.ShowStatusText(readyOrFailMsg, false, ok ? 4f : 8f, false);
	        if (!ok)
	            Viewport_StatusText.instance.ReportProgress(0f);
	    }

	    IEnumerator WaitForGen3dReadyCoroutine() {
	        float elapsed = 0f;
	        bool sawDisconnected = !Connection_MGR.is_3d_connected;
	        const float warmupSec = 1.5f;
	        const float connectedFallbackSec = 6f;
	        float connectedSince = -1f;
	        int connectedStreak = 0;
	        const int readyDebounceTicks = 3;
	        bool requireDisconnectBeforeReady = Connection_MGR.is_3d_connected;
	        while (elapsed < Gen3dReadyTimeoutSec) {
	            bool connected = Connection_MGR.is_3d_connected;
	            if (!connected) {
	                sawDisconnected = true;
	                connectedSince = -1f;
	                connectedStreak = 0;
	            } else if (sawDisconnected && elapsed >= warmupSec) {
	                connectedStreak++;
	                if (connectedStreak >= readyDebounceTicks) {
	                    ClearGen3dLoadingNotification("3D generator is ready.", true);
	                    _waitForGen3dReady_crtn = null;
	                    yield break;
	                }
	            } else if (!requireDisconnectBeforeReady && !sawDisconnected && elapsed >= warmupSec) {
	                if (connectedSince < 0f) connectedSince = elapsed;
	                if (elapsed - connectedSince >= connectedFallbackSec) {
	                    connectedStreak++;
	                    if (connectedStreak >= readyDebounceTicks) {
	                        ClearGen3dLoadingNotification("3D generator is ready.", true);
	                        _waitForGen3dReady_crtn = null;
	                        yield break;
	                    }
	                }
	            } else {
	                connectedStreak = 0;
	            }
	            ShowGen3dLoadingNotification();
	            yield return new WaitForSecondsRealtime(0.5f);
	            elapsed += 0.5f;
	        }
	        string pingHint = string.IsNullOrEmpty(Connection_MGR.GEN3D_URL)
	            ? "http://127.0.0.1:7960"
	            : Connection_MGR.GEN3D_URL;
	        ClearGen3dLoadingNotification(
	            "3D generator still loading... (ping " + pingHint + " / check 3D SERV port)",
	            false);
	        _waitForGen3dReady_crtn = null;
	    }

    
	    protected virtual void OnButtonLaunch_Hover(PointerEventData p){
	        if(_precision_sliderOut == null) { return; }
	        if (_packPickerRoot != null && _packPickerRoot.gameObject.activeSelf) return;
	        _precision_sliderOut.Toggle_if_Different(true);
	    }

	    /// <summary>
	    /// Chip click lists packs. Launch only after a row sets <see cref="_launchArmed"/>.
	    /// Do not add a second onClick — base.Start already binds this virtual method.
	    /// </summary>
	    protected override void OnStartWebuiButton(){
	        if (_launchArmed) {
	            _launchArmed = false;
	            base.OnStartWebuiButton();
	            return;
	        }
	        if (_packPickerRoot != null && _packPickerRoot.gameObject.activeSelf) {
	            HidePackPicker();
	            return;
	        }
	        ShowPackPicker();
	    }

	    static string Gen3dRootNextToApp(){
	        string app = Directory.GetParent(Application.dataPath)?.FullName;
	        if (string.IsNullOrEmpty(app)) return null;
	        return Path.Combine(app, "gen3d");
	    }

	    void ShowPackPicker(){
	        var packs = DownloadManager2Pack.ScanInstalledSpzPacks(Gen3dRootNextToApp());
	        EnsurePackPicker();
	        RebuildPackPickerRows(packs);
	        bool any = _packPickerRows != null && _packPickerRows.childCount > 0;
	        if (!any) {
	            HidePackPicker();
	            Viewport_StatusText.instance?.ShowStatusText(
	                "No 3D generators found in gen3d/. Download a pack, or use the folder button to pick a .bat.",
	                false, 5f, false);
	            return;
	        }
	        _packPickerRoot.gameObject.SetActive(true);
	        _packPickerRoot.SetAsLastSibling();
	        PlacePickerUnderChip();
	        LayoutRebuilder.ForceRebuildLayoutImmediate(_packPickerRoot);
	        _ignorePickerCloseUntil = Time.unscaledTime + 0.25f;
	        if (_precision_sliderOut != null)
	            _precision_sliderOut.Toggle_if_Different(false, slideDuration: 0);
	        ApplyThemeTokens();
	        LayoutRebuilder.ForceRebuildLayoutImmediate(_packPickerRoot);
	    }

	    void HidePackPicker(){
	        if (_packPickerRoot != null)
	            _packPickerRoot.gameObject.SetActive(false);
	    }

	    void EnsurePackPicker(){
	        if (_packPickerRoot != null) return;
	        // Parent to the 3D SERV cluster (not the chip) so the list is not clipped to the 118px button.
	        // IgnoreLayout: a HorizontalLayoutGroup on that cluster must not treat the picker as a strip cell.
	        var host = transform.parent != null ? transform.parent : transform;
	        var rootGo = new GameObject("Gen3dServPackPicker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
	        rootGo.transform.SetParent(host, false);
	        rootGo.GetComponent<LayoutElement>().ignoreLayout = true;
	        _packPickerRoot = rootGo.GetComponent<RectTransform>();
	        _packPickerRoot.anchorMin = new Vector2(0f, 0f);
	        _packPickerRoot.anchorMax = new Vector2(0f, 0f);
	        _packPickerRoot.pivot = new Vector2(0f, 1f);
	        _packPickerRoot.sizeDelta = new Vector2(ProjectUiScale.Space(28), 0f);
	        var bg = rootGo.GetComponent<Image>();
	        bg.sprite = UiRuntimeSprites.SolidRect;
	        bg.color = new Color(0.12f, 0.12f, 0.12f, 0.96f);
	        bg.raycastTarget = true;
	        var vlg = rootGo.AddComponent<VerticalLayoutGroup>();
	        vlg.padding = new RectOffset(
	            (int)ProjectUiScale.Space(1), (int)ProjectUiScale.Space(1),
	            (int)ProjectUiScale.Space(1), (int)ProjectUiScale.Space(1));
	        vlg.spacing = ProjectUiScale.Space(1);
	        vlg.childAlignment = TextAnchor.UpperCenter;
	        vlg.childControlHeight = true;
	        vlg.childControlWidth = true;
	        vlg.childForceExpandHeight = false;
	        vlg.childForceExpandWidth = true;
	        var fitter = rootGo.AddComponent<ContentSizeFitter>();
	        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
	        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
	        _packPickerRows = _packPickerRoot;
	        rootGo.SetActive(false);
	    }

	    void PlacePickerUnderChip(){
	        if (_packPickerRoot == null) return;
	        var chip = transform as RectTransform;
	        if (chip == null) return;
	        var corners = new Vector3[4];
	        chip.GetWorldCorners(corners);
	        _packPickerRoot.pivot = new Vector2(0f, 1f);
	        _packPickerRoot.position = corners[0];
	    }

	    void RebuildPackPickerRows(List<DownloadManager2InstalledPack> packs){
	        if (_packPickerRows == null) return;
	        for (int i = _packPickerRows.childCount - 1; i >= 0; i--)
	            DestroyImmediate(_packPickerRows.GetChild(i).gameObject);

	        var seenBats = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
	        if (packs != null) {
	            for (int i = 0; i < packs.Count; i++) {
	                var pack = packs[i];
	                if (pack == null || string.IsNullOrEmpty(pack.startBat)) continue;
	                try { seenBats.Add(Path.GetFullPath(pack.startBat)); }
	                catch { seenBats.Add(pack.startBat); }
	                AddPackPickerRow(pack.label, pack.startBat, pack.family);
	            }
	        }
	        if (!string.IsNullOrEmpty(_manualOverrideBat) && File.Exists(_manualOverrideBat)) {
	            string full;
	            try { full = Path.GetFullPath(_manualOverrideBat); }
	            catch { full = _manualOverrideBat; }
	            if (!seenBats.Contains(full))
	                AddPackPickerRow("Custom: " + Path.GetFileName(full), full, DownloadManager2PackFamily.Unknown);
	        }
	    }

	    void AddPackPickerRow(string caption, string batPath, DownloadManager2PackFamily family){
	        var go = new GameObject("PackRow", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
	        go.transform.SetParent(_packPickerRows, false);
	        go.GetComponent<LayoutElement>().preferredHeight = ProjectUiScale.Space(4);
	        var img = go.GetComponent<Image>();
	        img.sprite = UiRuntimeSprites.SolidRect;
	        img.color = new Color(0.22f, 0.22f, 0.22f, 1f);
	        img.raycastTarget = true;
	        var btn = go.GetComponent<Button>();
	        btn.targetGraphic = img;
	        btn.navigation = new Navigation { mode = Navigation.Mode.None };
	        string path = batPath;
	        var fam = family;
	        btn.onClick.AddListener(() => OnPackPicked(path, fam));
	        var labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
	        labelGo.transform.SetParent(go.transform, false);
	        var tmp = labelGo.GetComponent<TextMeshProUGUI>();
	        tmp.text = caption;
	        tmp.fontSize = 12f;
	        tmp.alignment = TextAlignmentOptions.MidlineLeft;
	        tmp.raycastTarget = false;
	        tmp.color = Color.white;
	        tmp.enableWordWrapping = true;
	        tmp.overflowMode = TextOverflowModes.Ellipsis;
	        var src = _launchButton != null ? _launchButton.GetComponentInChildren<TextMeshProUGUI>(true) : null;
	        if (src != null && src.font != null) {
	            tmp.font = src.font;
	            tmp.fontSharedMaterial = src.fontSharedMaterial;
	        }
	        if (tmp.font == null)
	            tmp.font = TMP_Settings.defaultFontAsset;
	        var lrt = tmp.rectTransform;
	        lrt.anchorMin = Vector2.zero;
	        lrt.anchorMax = Vector2.one;
	        lrt.offsetMin = new Vector2(ProjectUiScale.Space(1), 0f);
	        lrt.offsetMax = new Vector2(-ProjectUiScale.Space(1), 0f);
	    }

	    void OnPackPicked(string batPath, DownloadManager2PackFamily family){
	        HidePackPicker();
	        if (string.IsNullOrEmpty(batPath) || !File.Exists(batPath)) {
	            Viewport_StatusText.instance?.ShowStatusText("3D generator start file not found.", false, 4f, false);
	            return;
	        }
	        _launchFamily = family;
	        SetLaunchFilepath(batPath, persist: true);
	        _launchArmed = true;
	        OnStartWebuiButton();
	    }

	    void Update(){
	        if (_packPickerRoot == null || !_packPickerRoot.gameObject.activeSelf) return;
	        if (Time.unscaledTime < _ignorePickerCloseUntil) return;
	        if (!Input.GetMouseButtonDown(0)) return;
	        if (PointerHits(_packPickerRoot) || PointerHits(_launchButton) || PointerHits(_fileButton))
	            return;
	        HidePackPicker();
	    }

	    bool PointerHits(Component host){
	        if (host == null || EventSystem.current == null) return false;
	        var ped = new PointerEventData(EventSystem.current) { position = Input.mousePosition };
	        _pickerRaycastHits.Clear();
	        EventSystem.current.RaycastAll(ped, _pickerRaycastHits);
	        for (int i = 0; i < _pickerRaycastHits.Count; i++) {
	            var go = _pickerRaycastHits[i].gameObject;
	            if (go == null) continue;
	            if (go == host.gameObject || go.transform.IsChildOf(host.transform))
	                return true;
	        }
	        return false;
	    }

	    protected override void ApplyThemeTokens() {
	        base.ApplyThemeTokens();
	        if (_packPickerRoot == null) return;
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            SpzUiThemeOps.RestoreBoundChromeUnder(_packPickerRoot);
	            return;
	        }
	        var t = SpzUiThemeOps.Active;
	        var bg = _packPickerRoot.GetComponent<Image>();
	        if (bg != null)
	            SpzUiThemeOps.ApplyBoundChromeGraphic(bg, t.panelBg);
	        foreach (var btn in _packPickerRoot.GetComponentsInChildren<Button>(true)) {
	            if (btn == null) continue;
	            SpzUiThemeOps.ApplyBoundChromeSelectable(btn, t.controlBg, t.accent);
	            if (btn.targetGraphic is Image face) {
	                SpzUiThemeOps.ApplyRoundedControlSprite(face, markEligible: true);
	                SpzUiThemeOps.FlattenToolFaceImage(face);
	            }
	            foreach (var tmp in btn.GetComponentsInChildren<TextMeshProUGUI>(true)) {
	                if (tmp == null) continue;
	                SpzUiThemeOps.ApplyBoundChromeTmp(tmp, t.textPrimary, 12f);
	            }
	        }
	    }

	    protected override void OnSpecifyFileButton(){
	        FileBrowser.SetFilters(true, new FileBrowser.Filter("Executables", "bat", "cmd", "lnk", "exe", "sh"));
	        FileBrowser.SetDefaultFilter("bat");
	        FileBrowser.ShowLoadDialog((paths) => {
	            if (paths.Length > 0 && !string.IsNullOrEmpty(paths[0])) {
	                SetLaunchFilepath(paths[0], persist: true);
	                _manualOverrideBat = LaunchFilepath;
	                if (_packPickerRoot != null && _packPickerRoot.gameObject.activeSelf)
	                    ShowPackPicker();
	                Viewport_StatusText.instance?.ShowStatusText(
	                    "3D SERV will use " + Path.GetFileName(LaunchFilepath) + ". Click 3D SERV and pick it in the list.",
	                    false, 5f, false);
	            }
	        },
	        null,
	        FileBrowser.PickMode.Files, false, null, null, _openFile_os_window_headerMsg, "Select");
	    }

	    protected override void OnDestroy() {
	        if (_waitForGen3dReady_crtn != null) {
	            StopCoroutine(_waitForGen3dReady_crtn);
	            _waitForGen3dReady_crtn = null;
	        }
	        if (_launchButton != null) {
	            var hover = _launchButton.GetComponent<MouseHoverSensor_UI>();
	            if (hover != null)
	                hover.onSurfaceEnter -= OnButtonLaunch_Hover;
	        }
	        _launchArmed = false;
	        base.OnDestroy();
	    }

	    protected override void Start(){
	        base.Start();

	        EventsBinder.Bind_Clickable_to_event("RestartWebui_TrellisInputPanelButton", base._launchButton);

	        if (_launchButton != null) {
	            var hover = _launchButton.GetComponent<MouseHoverSensor_UI>();
	            if (hover != null)
	                hover.onSurfaceEnter += OnButtonLaunch_Hover;
	        }
	        if (_precision_sliderOut != null)
	            _precision_sliderOut.Toggle_if_Different(false, slideDuration:0);
	    }
	}
}//end namespace
