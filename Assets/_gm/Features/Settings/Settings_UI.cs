using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Serialization;

namespace spz {

	// Holds sliders, buttons, which are used by the other script, Settings_MGR.
	public class Settings_UI : MonoBehaviour
	{
	    [SerializeField] Button _openHelpSettingsPanel_button;
	    [SerializeField] Button _openSettingsPanel_button;

	    /// <summary>Settings gear launcher (viewport bottom-right). SERV chip pins onto this in full view.</summary>
	    public RectTransform GearLauncherRect =>
		    _openSettingsPanel_button != null ? _openSettingsPanel_button.transform as RectTransform : null;
	    [SerializeField] GameObject _settingsPanel_go;
	    [SerializeField] ScrollRect_AutoScroll _autoScroll;
	    [Space(10)]
	    [SerializeField] ColorPalette_Panel_UI _settings_colorPicker;
	    [Space(10)]
	    [SerializeField] IntegerInputField _targetFrameRate_input;
	    [Tooltip("Stable Diffusion GPU index: -1 = default/auto, 0/1/2 = nvidia-smi index. Set Min=-1 in inspector.")]
	    [SerializeField] IntegerInputField _sdGpuDeviceId_input;
	    TMP_Dropdown _sdGpuSwitch;
	    TMP_Text _sdGpuLabel;
	    readonly System.Collections.Generic.List<int> _sdGpuSwitchIds = new System.Collections.Generic.List<int>();
	    bool _sdGpuSwitchMute;
	    [FormerlySerializedAs("_brushPrecision_2048_toggle")][SerializeField] Toggle _brushPrecision_4k_toggle;
	    [SerializeField] Toggle _prompt_textHighlight_toggle;
	    [SerializeField] Toggle _alwaysFocusCameraPivot;
	    [SerializeField] Toggle _show_cameraInfoText_toggle;
	    [SerializeField] Toggle _enableTooltips_toggle;
	    [SerializeField] Toggle _avoid_NSFW_generations_toggle;
	    [SerializeField] Toggle _viewport_in_center_toggle;
	    [SerializeField] Toggle _viewport_isSwapVerticalRibbons_toggle;
	    [SerializeField] Button _wireframeColor_button;
	    [SerializeField] SliderUI_Snapping _prompt_textSize_slider;
	    [SerializeField] SliderUI_Snapping _wireframeOpacity_slider;
	    [SerializeField] SliderUI_Snapping _shadowR_chunkSize_slider;
	    [SerializeField] TextMeshProUGUI _shadowR_chunkSize_descript;
	    [SerializeField] Button _restoreDefaults_button;
	    [SerializeField] Button _openAddonManager_button;
	    [SerializeField] SliderUI_Snapping _uvWarpSpeed_slider;
	    [Space(10)]
	    [SerializeField] SliderUI_Snapping _bgNoiseSpeed_slider;
	    [SerializeField] Button _noiseColor_button;
	    [Space(10)]
	    [SerializeField] Toggle _layout_askServerOften_toggle;//helpful if we are developing a ui layout txt document.
	    [SerializeField] Toggle _useCtrlScroll_WorkflowMode_swaps_toggle;//ProjMask ->Color -> No Color.
	    [SerializeField] Toggle _ignoreCtrl_if_clickSelectMeshes_toggle;//holding ctrl will not activate the 'ClickSelect_Meshes mode'.
	    [SerializeField] Toggle _showExternalProcessWindows_toggle; // Optional: if null, runtime row is created.
	    [SerializeField] Toggle _webUiOpenBrowserOnStartup_toggle; // Optional: if null, runtime row is created.
	    [SerializeField] Toggle _sdStrictMaskIsolation_toggle; // Optional: if null, runtime row is created.
	    [SerializeField] Toggle _sdStrictIsolationFlipMask_toggle; // Optional: if null, runtime row is created (next to strict isolation).
	    [SerializeField] Toggle _sdInpaintingMaskInvert_toggle; // Optional: WebUI inpainting_mask_invert=1 (inpaint outside brush mask).
	    [SerializeField] Toggle _useVSync_toggle; // Optional: assign in scene; otherwise created at runtime.
    [Tooltip("Optional: unlocks drag-reorder of CommandRibbon tabs. If null, a runtime row is created (locked by default).")]
    [SerializeField] Toggle _dynamicTabMovement_toggle;
	    [Tooltip("button_inactive from button_active_inactive_horiz; wired on Settings_UI.prefab for runtime toggles.")]
	    [SerializeField] Sprite _settingsToggleFrameSprite;
	    [Tooltip("button_active from button_active_inactive_horiz; checkmark face.")]
	    [SerializeField] Sprite _settingsToggleCheckSprite;
    bool _paintUndoSettingsRowsCreated;
    bool _dynamicTabMovementRowsCreated;
    bool _addonManagerClickRegistered;

	    void OnEnable() {
	        EnsureAddonManagerButtonWired();
	    }

	    /// <summary>Wired in OnEnable so the first click after the panel activates cannot happen before Start().</summary>
	    void EnsureAddonManagerButtonWired() {
	        if (_addonManagerClickRegistered) return;
	        if (_openAddonManager_button == null) {
	            foreach (var b in GetComponentsInChildren<Button>(true)) {
	                if (b != null && b.gameObject.name.IndexOf("Add-on Manager", StringComparison.OrdinalIgnoreCase) >= 0) {
	                    _openAddonManager_button = b;
	                    break;
	                }
	            }
	        }
	        if (_openAddonManager_button == null) return;
	        _openAddonManager_button.onClick.AddListener(OnAddonManagerButtonClicked);
	        _addonManagerClickRegistered = true;
	        var text = _openAddonManager_button.GetComponentInChildren<TMPro.TextMeshProUGUI>();
	        if (text != null) {
	            text.horizontalAlignment = TMPro.HorizontalAlignmentOptions.Center;
	            text.verticalAlignment = TMPro.VerticalAlignmentOptions.Middle;
	        }
	    }

	    void OnAddonManagerButtonClicked() => AddonManager_UI.OpenFromMenu();

	    /// <summary>Authored Settings button frame (button_inactive from button_active_inactive_horiz). Read-only; sibling panels reuse it on the default theme so buttons match Settings.</summary>
	    public Sprite SharedButtonFrameSprite => _settingsToggleFrameSprite;

	    /// <summary>Settings TMP font (ENG Roboto-Regular SDF on Settings_UI.prefab). Read-only; null when no TMP label exists under this component.</summary>
	    public TMP_FontAsset SharedUiFont {
	        get {
	            var tmp = GetComponentInChildren<TMP_Text>(true);
	            return tmp != null ? tmp.font : null;
	        }
	    }

	    void Awake(){
	        SpzUiThemeOps.ThemeChanged += ApplyThemeTokens;
	        // Prefab ships active for edit preview — hide before first frame paints under Nomad.
	        if (_settingsPanel_go != null)
	            _settingsPanel_go.SetActive(false);
	    }

	    void OnDestroy(){
	        SpzUiThemeOps.ThemeChanged -= ApplyThemeTokens;
	    }

	    void Start(){
	        EnsureUseVSyncRowExists();
	        EnsureExternalProcessWindowsRowExists();
	        EnsureWebUiBrowserStartupRowExists();
	        EnsureSDStrictMaskIsolationRowExists();
	        EnsureSDStrictIsolationFlipMaskRowExists();
	        EnsureSDInpaintingMaskInvertRowExists();
	        EnsureSDGpuRowExists();
	        EnsurePaintUndoSettingsRowsExist();
	        EnsureDynamicTabMovementRowsExist();
	        ClampSettingsPanelHitRect();
	        FixSettingsScrollReadability();
	        ApplyThemeTokens();
	        // Prefab ships active for edit-time preview; play mode must start closed (open via gear).
	        if (_settingsPanel_go != null)
	            _settingsPanel_go.SetActive(false);
	        // Buttons (guard null so binding is safe when reference not assigned in scene)
	        if (_openHelpSettingsPanel_button != null)
	            EventsBinder.Bind_Clickable_to_event("Settings:OpenHelpSettingsPanel", _openHelpSettingsPanel_button);
	        EventsBinder.Bind_Clickable_to_event("Settings:OpenSettingsPanel", _openSettingsPanel_button);
	        // Gear / help launchers stay visible when OPEN RIGHT paints over the viewport corner.
	        OpenRightOverlay_CornerInset.Attach(_openSettingsPanel_button);
	        OpenRightOverlay_CornerInset.Attach(_openHelpSettingsPanel_button);
	        EventsBinder.Bind_Clickable_to_event("Settings:OnButton_WireframeColor", _wireframeColor_button);
	        EventsBinder.Bind_Clickable_to_event("Settings:OnButton_NoiseColor", _noiseColor_button);
	        EventsBinder.Bind_Clickable_to_event("Settings:OnButton_RestoreDefaults", _restoreDefaults_button);
	        EnsureAddonManagerButtonWired();

	        // Toggles
	        EventsBinder.Bind_Clickable_to_event("Settings:set_brushPrecision_res", _brushPrecision_4k_toggle);
	        EventsBinder.Bind_Clickable_to_event("Settings:set_prompt_textHighlight", _prompt_textHighlight_toggle);
	        EventsBinder.Bind_Clickable_to_event("Settings:set_isAlwaysFocusCameraPivot", _alwaysFocusCameraPivot);
	        EventsBinder.Bind_Clickable_to_event("Settings:set_isShow_CameraInfoText", _show_cameraInfoText_toggle);
	        EventsBinder.Bind_Clickable_to_event("Settings:set_isAllowTooltips", _enableTooltips_toggle);
	        EventsBinder.Bind_Clickable_to_event("Settings:set_avoid_NSFW_generations", _avoid_NSFW_generations_toggle);
	        EventsBinder.Bind_Clickable_to_event("Settings:set_viewport_in_center", _viewport_in_center_toggle);
	        EventsBinder.Bind_Clickable_to_event("Settings:set_viewport_isSwapVerticalRibbons", _viewport_isSwapVerticalRibbons_toggle);
	        EventsBinder.Bind_Clickable_to_event("Settings:set_layout_askServerOften", _layout_askServerOften_toggle);
	        EventsBinder.Bind_Clickable_to_event("Settings:set_useCtrlScroll_for_WorkflowMode_swaps", _useCtrlScroll_WorkflowMode_swaps_toggle);
	        EventsBinder.Bind_Clickable_to_event("Settings:set_ignoreCtrl_if_clickSelectingMeshes", _ignoreCtrl_if_clickSelectMeshes_toggle);
	        if (_showExternalProcessWindows_toggle != null) {
	            EventsBinder.Bind_Clickable_to_event("Settings:set_showExternalProcessWindows", _showExternalProcessWindows_toggle);
	            // Same source as launch paths (PlayerPrefs) — avoid Settings_MGR field before tryLoad.
	            bool show = LaunchWebUIBatFile.PrefsWantShowExternalProcessWindows();
	            _showExternalProcessWindows_toggle.SetIsOnWithoutNotify(show);
	        }
	        if (_webUiOpenBrowserOnStartup_toggle != null) {
	            EventsBinder.Bind_Clickable_to_event("Settings:set_webUiOpenBrowserOnStartup", _webUiOpenBrowserOnStartup_toggle);
	            // Match external-windows row: sync from PlayerPrefs after bind (tryLoad may run before UI exists).
	            bool openBrowser = UnityEngine.PlayerPrefs.GetInt("WebUI_OpenBrowserOnStartup", 0) == 1;
	            _webUiOpenBrowserOnStartup_toggle.SetIsOnWithoutNotify(openBrowser);
	        }
	        if (_sdStrictMaskIsolation_toggle != null)
	            EventsBinder.Bind_Clickable_to_event("Settings:set_sd_strictMaskIsolation", _sdStrictMaskIsolation_toggle);
	        if (_sdStrictIsolationFlipMask_toggle != null)
	            EventsBinder.Bind_Clickable_to_event("Settings:set_sd_strictIsolationFlipMask", _sdStrictIsolationFlipMask_toggle);
	        if (_sdInpaintingMaskInvert_toggle != null)
	            EventsBinder.Bind_Clickable_to_event("Settings:set_sd_inpaintingMaskInvert", _sdInpaintingMaskInvert_toggle);
	        if (_useVSync_toggle != null)
	            EventsBinder.Bind_Clickable_to_event("Settings:set_useVSync", _useVSync_toggle);
	        if (_dynamicTabMovement_toggle != null) {
	            EventsBinder.Bind_Clickable_to_event("Settings:set_ui_dynamicTabMovement", _dynamicTabMovement_toggle);
	            // Locked by default; reflect the stored unlock state (tryLoad may run before this row exists).
	            _dynamicTabMovement_toggle.SetIsOnWithoutNotify(RibbonTabOrder_Prefs.IsDynamicTabMovementEnabled());
	        }
	        // Custom Sliders
	        EventsBinder.Bind_Clickable_to_event("Settings:set_prompt_textSize", _prompt_textSize_slider);
	        EventsBinder.Bind_Clickable_to_event("Settings:set_wireframeOpacity", _wireframeOpacity_slider);
	        EventsBinder.Bind_Clickable_to_event("Settings:set_ShadowR_chunkSize", _shadowR_chunkSize_slider);
	        EventsBinder.Bind_Clickable_to_event("Settings:set_uvWarpSpeed01", _uvWarpSpeed_slider);
	        EventsBinder.Bind_Clickable_to_event("Settings:set_noiseSpeed", _bgNoiseSpeed_slider);

	        // Custom Input Fields
	        EventsBinder.Bind_Clickable_to_event("Settings:set_targetFrameRate", _targetFrameRate_input);
	        if (_sdGpuDeviceId_input != null)
	            EventsBinder.Bind_Clickable_to_event("Settings:set_sdGpuDeviceId", _sdGpuDeviceId_input);

	        EventsBinder.Bind_Clickable_to_event("Settings:ColorPicker", _settings_colorPicker);

	        EventsBinder.Bind_Clickable_to_event("Settings:SettingsPanel", _settingsPanel_go);
	        EventsBinder.Bind_Clickable_to_event("Settings:AutoScroll", _autoScroll);
	        EventsBinder.Bind_Clickable_to_event("Settings:set_ShadowR_chunkSize_descript_text", _shadowR_chunkSize_descript);
	    }

	    /// <summary>Creates "Use VSync" row at runtime (or uses scene-assigned toggle). Reduces Gfx.PresentFrame; helps AMD FirePro / Alienware.</summary>
	    void EnsureUseVSyncRowExists() {
	        if (_useVSync_toggle != null) return;
	        if (_settingsPanel_go == null) return;
	        var scrollRect = _settingsPanel_go.GetComponentInChildren<UnityEngine.UI.ScrollRect>(true);
	        RectTransform content = scrollRect != null ? scrollRect.content : null;
	        if (content == null) content = _settingsPanel_go.transform as RectTransform;
	        if (content == null) return;

	        var row = new GameObject("Row_UseVSync");
	        row.transform.SetParent(content, false);
	        var rowRect = row.AddComponent<RectTransform>();
	        rowRect.sizeDelta = new Vector2(0, 28f);
	        var rowLayout = row.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
	        rowLayout.spacing = 8f;
	        rowLayout.padding = new RectOffset(4, 4, 2, 2);
	        rowLayout.childAlignment = TextAnchor.MiddleLeft;
	        rowLayout.childControlWidth = true;
	        rowLayout.childControlHeight = true;
	        rowLayout.childForceExpandWidth = false;
	        rowLayout.childForceExpandHeight = false;

	        var labelGo = new GameObject("Label");
	        labelGo.transform.SetParent(row.transform, false);
	        var labelLE = labelGo.AddComponent<UnityEngine.UI.LayoutElement>();
	        labelLE.preferredWidth = 320f;
	        labelLE.preferredHeight = 24f;
	        var labelText = labelGo.AddComponent<TMPro.TextMeshProUGUI>();
	        labelText.text = "Use VSync (reduces Gfx.PresentFrame, helps AMD FirePro / Alienware):";
	        labelText.fontSize = 14;
	        labelText.color = new Color(0.9f, 0.9f, 0.9f, 1f);
	        labelText.raycastTarget = false;

	        var toggle = CreateRuntimeSpzStyledToggle(row.transform, "Toggle_UseVSync", new Vector2(112f, 28f),
		        UnityEngine.PlayerPrefs.GetInt("UseVSync", 1) == 1, greenWhenOn: false);
	        _useVSync_toggle = toggle;
	        // Bound in Start() (avoid duplicate onValueChanged if Ensure runs first).
	    }

	    /// <summary>Creates "Show Black box / external process windows" row (WebUI + addon Python server console visibility) unless scene already provides it.</summary>
	    void EnsureExternalProcessWindowsRowExists() {
	        if (_showExternalProcessWindows_toggle != null) return;
	        if (_settingsPanel_go == null) return;
	        var scrollRect = _settingsPanel_go.GetComponentInChildren<UnityEngine.UI.ScrollRect>(true);
	        RectTransform content = scrollRect != null ? scrollRect.content : null;
	        if (content == null) content = _settingsPanel_go.transform as RectTransform;
	        if (content == null) return;

	        var row = new GameObject("Row_ShowExternalProcessWindows");
	        row.transform.SetParent(content, false);
	        var rowRect = row.AddComponent<RectTransform>();
	        rowRect.sizeDelta = new Vector2(0, 40f);
	        var rowLayout = row.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
	        rowLayout.spacing = 8f;
	        rowLayout.padding = new RectOffset(4, 4, 2, 2);
	        rowLayout.childAlignment = TextAnchor.MiddleLeft;
	        rowLayout.childControlWidth = true;
	        rowLayout.childControlHeight = true;
	        rowLayout.childForceExpandWidth = false;
	        rowLayout.childForceExpandHeight = false;

	        var labelGo = new GameObject("Label");
	        labelGo.transform.SetParent(row.transform, false);
	        var labelLE = labelGo.AddComponent<UnityEngine.UI.LayoutElement>();
	        labelLE.preferredWidth = 420f;
	        labelLE.preferredHeight = 36f;
	        var labelText = labelGo.AddComponent<TMPro.TextMeshProUGUI>();
	        labelText.text = "Show Black box (external process windows: WebUI + add-on Python server):";
	        labelText.fontSize = 14;
	        labelText.color = new Color(0.9f, 0.9f, 0.9f, 1f);
	        labelText.raycastTarget = false;
	        labelText.enableWordWrapping = true;

	        bool current = LaunchWebUIBatFile.PrefsWantShowExternalProcessWindows();
	        var toggle = CreateRuntimeSpzStyledToggle(row.transform, "Toggle_ShowExternalProcessWindows", new Vector2(112f, 28f),
		        current, greenWhenOn: false);
	        _showExternalProcessWindows_toggle = toggle;
	        // Bound in Start().
	    }

	    /// <summary>Creates "Open WebUI in browser on startup" row unless scene already provides it.</summary>
	    void EnsureWebUiBrowserStartupRowExists() {
	        if (_webUiOpenBrowserOnStartup_toggle != null) return;
	        if (_settingsPanel_go == null) return;
	        var scrollRect = _settingsPanel_go.GetComponentInChildren<UnityEngine.UI.ScrollRect>(true);
	        RectTransform content = scrollRect != null ? scrollRect.content : null;
	        if (content == null) content = _settingsPanel_go.transform as RectTransform;
	        if (content == null) return;

	        var row = new GameObject("Row_WebUiOpenBrowserOnStartup");
	        row.transform.SetParent(content, false);
	        var rowRect = row.AddComponent<RectTransform>();
	        rowRect.sizeDelta = new Vector2(0, 28f);
	        var rowLayout = row.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
	        rowLayout.spacing = 8f;
	        rowLayout.padding = new RectOffset(4, 4, 2, 2);
	        rowLayout.childAlignment = TextAnchor.MiddleLeft;
	        rowLayout.childControlWidth = true;
	        rowLayout.childControlHeight = true;
	        rowLayout.childForceExpandWidth = false;
	        rowLayout.childForceExpandHeight = false;

	        var labelGo = new GameObject("Label");
	        labelGo.transform.SetParent(row.transform, false);
	        var labelLE = labelGo.AddComponent<UnityEngine.UI.LayoutElement>();
	        labelLE.preferredWidth = 360f;
	        labelLE.preferredHeight = 24f;
	        var labelText = labelGo.AddComponent<TMPro.TextMeshProUGUI>();
	        labelText.text = "Open WebUI in browser when SD is ready (off = no auto tab; Forge/Gradio self-launch is disabled):";
	        labelText.fontSize = 14;
	        labelText.color = new Color(0.9f, 0.9f, 0.9f, 1f);
	        labelText.raycastTarget = false;

	        bool current = UnityEngine.PlayerPrefs.GetInt("WebUI_OpenBrowserOnStartup", 0) == 1;
	        var toggle = CreateRuntimeSpzStyledToggle(row.transform, "Toggle_WebUiOpenBrowserOnStartup", new Vector2(112f, 28f),
		        current, greenWhenOn: false);
	        _webUiOpenBrowserOnStartup_toggle = toggle;
	        // Bound in Start().
	    }

	    /// <summary>Creates optional strict mask isolation row (off by default, OG-aligned). When ON, img2img/redo keeps unmasked pixels from init image.</summary>
	    void EnsureSDStrictMaskIsolationRowExists() {
	        if (_sdStrictMaskIsolation_toggle != null) return;
	        if (_settingsPanel_go == null) return;
	        var scrollRect = _settingsPanel_go.GetComponentInChildren<UnityEngine.UI.ScrollRect>(true);
	        RectTransform content = scrollRect != null ? scrollRect.content : null;
	        if (content == null) content = _settingsPanel_go.transform as RectTransform;
	        if (content == null) return;

	        var row = new GameObject("Row_SD_StrictMaskIsolation");
	        row.transform.SetParent(content, false);
	        var rowRect = row.AddComponent<RectTransform>();
	        rowRect.sizeDelta = new Vector2(0, 28f);
	        var rowLayout = row.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
	        rowLayout.spacing = 8f;
	        rowLayout.padding = new RectOffset(4, 4, 2, 2);
	        rowLayout.childAlignment = TextAnchor.MiddleLeft;
	        rowLayout.childControlWidth = true;
	        rowLayout.childControlHeight = true;
	        rowLayout.childForceExpandWidth = false;
	        rowLayout.childForceExpandHeight = false;

	        var labelGo = new GameObject("Label");
	        labelGo.transform.SetParent(row.transform, false);
	        var labelLE = labelGo.AddComponent<UnityEngine.UI.LayoutElement>();
	        labelLE.preferredWidth = 360f;
	        labelLE.preferredHeight = 24f;
	        var labelText = labelGo.AddComponent<TMPro.TextMeshProUGUI>();
	        labelText.text = "Strict inpaint mask isolation (redo affects only masked pixels; off = OG behavior):";
	        labelText.fontSize = 14;
	        labelText.color = new Color(0.9f, 0.9f, 0.9f, 1f);
	        labelText.raycastTarget = false;

	        bool current = UnityEngine.PlayerPrefs.GetInt("SD_StrictMaskIsolation", 0) == 1;
	        var toggle = CreateRuntimeSpzStyledToggle(row.transform, "Toggle_SD_StrictMaskIsolation", new Vector2(112f, 28f),
		        current, greenWhenOn: false);
	        _sdStrictMaskIsolation_toggle = toggle;
	        // Bound once in Start() with other toggles (avoid duplicate onValueChanged listeners).
	    }

	    /// <summary>Runtime row: invert which pixels strict post-SD isolation clamps to init (Paint tab mirrors the same pref).</summary>
	    void EnsureSDStrictIsolationFlipMaskRowExists() {
	        if (_sdStrictIsolationFlipMask_toggle != null) return;
	        if (_settingsPanel_go == null) return;
	        var scrollRect = _settingsPanel_go.GetComponentInChildren<UnityEngine.UI.ScrollRect>(true);
	        RectTransform content = scrollRect != null ? scrollRect.content : null;
	        if (content == null) content = _settingsPanel_go.transform as RectTransform;
	        if (content == null) return;

	        var row = new GameObject("Row_SD_StrictIsolationFlipMask");
	        row.transform.SetParent(content, false);
	        var anchor = content.Find("Row_SD_StrictMaskIsolation");
	        if (anchor != null)
	            row.transform.SetSiblingIndex(anchor.GetSiblingIndex() + 1);
	        var rowRect = row.AddComponent<RectTransform>();
	        rowRect.sizeDelta = new Vector2(0, 28f);
	        var rowLayout = row.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
	        rowLayout.spacing = 8f;
	        rowLayout.padding = new RectOffset(4, 4, 2, 2);
	        rowLayout.childAlignment = TextAnchor.MiddleLeft;
	        rowLayout.childControlWidth = true;
	        rowLayout.childControlHeight = true;
	        rowLayout.childForceExpandWidth = false;
	        rowLayout.childForceExpandHeight = false;

	        var labelGo = new GameObject("Label");
	        labelGo.transform.SetParent(row.transform, false);
	        var labelLE = labelGo.AddComponent<UnityEngine.UI.LayoutElement>();
	        labelLE.preferredWidth = 360f;
	        labelLE.preferredHeight = 24f;
	        var labelText = labelGo.AddComponent<TMPro.TextMeshProUGUI>();
	        labelText.text = "Invert strict isolation mask (keep init inside brush; post-SD only):";
	        labelText.fontSize = 14;
	        labelText.color = new Color(0.9f, 0.9f, 0.9f, 1f);
	        labelText.raycastTarget = false;

	        bool current = PaintTab_StrictIsolationBrushOptions.FlipInvertIsolationMask;
	        var toggle = CreateRuntimeSpzStyledToggle(row.transform, "Toggle_SD_StrictIsolationFlipMask", new Vector2(112f, 28f),
		        current, greenWhenOn: false);
	        _sdStrictIsolationFlipMask_toggle = toggle;
	        // Bound once in Start() with other toggles (avoid duplicate onValueChanged listeners).
	    }

	    /// <summary>WebUI API: <c>inpainting_mask_invert=1</c> so SD changes unmasked viewport pixels; brush / No Color mask region preserved in inpaint semantics.</summary>
	    void EnsureSDInpaintingMaskInvertRowExists() {
	        if (_sdInpaintingMaskInvert_toggle != null) return;
	        if (_settingsPanel_go == null) return;
	        var scrollRect = _settingsPanel_go.GetComponentInChildren<UnityEngine.UI.ScrollRect>(true);
	        RectTransform content = scrollRect != null ? scrollRect.content : null;
	        if (content == null) content = _settingsPanel_go.transform as RectTransform;
	        if (content == null) return;

	        var row = new GameObject("Row_SD_InpaintingMaskInvert");
	        row.transform.SetParent(content, false);
	        var anchorFlip = content.Find("Row_SD_StrictIsolationFlipMask");
	        var anchorStrict = content.Find("Row_SD_StrictMaskIsolation");
	        var anchor = anchorFlip != null ? anchorFlip : anchorStrict;
	        if (anchor != null)
	            row.transform.SetSiblingIndex(anchor.GetSiblingIndex() + 1);
	        var rowRect = row.AddComponent<RectTransform>();
	        rowRect.sizeDelta = new Vector2(0, 28f);
	        var rowLayout = row.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
	        rowLayout.spacing = 8f;
	        rowLayout.padding = new RectOffset(4, 4, 2, 2);
	        rowLayout.childAlignment = TextAnchor.MiddleLeft;
	        rowLayout.childControlWidth = true;
	        rowLayout.childControlHeight = true;
	        rowLayout.childForceExpandWidth = false;
	        rowLayout.childForceExpandHeight = false;

	        var labelGo = new GameObject("Label");
	        labelGo.transform.SetParent(row.transform, false);
	        var labelLE = labelGo.AddComponent<UnityEngine.UI.LayoutElement>();
	        labelLE.preferredWidth = 360f;
	        labelLE.preferredHeight = 24f;
	        var labelText = labelGo.AddComponent<TMPro.TextMeshProUGUI>();
	        labelText.text = "Inpaint outside brush mask (SD changes unmasked only; WebUI invert):";
	        labelText.fontSize = 14;
	        labelText.color = new Color(0.9f, 0.9f, 0.9f, 1f);
	        labelText.raycastTarget = false;

	        bool current = UnityEngine.PlayerPrefs.GetInt("SD_InpaintingMaskInvert", 0) == 1;
	        var toggle = CreateRuntimeSpzStyledToggle(row.transform, "Toggle_SD_InpaintingMaskInvert", new Vector2(112f, 28f),
		        current, greenWhenOn: false);
	        _sdInpaintingMaskInvert_toggle = toggle;
	        // Bound in Start().
	    }

	    /// <summary>Creates "SD GPU" row in Settings panel at runtime so it acts as remote control for which GPU Stable Diffusion uses when launched.</summary>
	    void EnsureSDGpuRowExists() {
	        int cudaCount = LaunchWebUIBatFile.GetCudaDeviceCount();
	        int maxId = SdGpuInputMax(cudaCount);
		if (_sdGpuDeviceId_input != null) {
			_sdGpuDeviceId_input.SetMin(-1);
			_sdGpuDeviceId_input.SetMax(maxId);
			// The field is [SerializeField]: a prefab-assigned input skips the runtime row below, and
			// nothing else creates the apply button — the GPU id would be unappliable forever.
			Transform existingRow = _sdGpuDeviceId_input.transform != null
				? _sdGpuDeviceId_input.transform.parent : null;
			EnsureSDGpuRestartButton(existingRow);
			EnsureSdGpuSwitch(existingRow);
			SyncSdGpuSwitch(UnityEngine.PlayerPrefs.GetInt("SD_GPU_DeviceId", -1));
			return;
		}
	        if (_settingsPanel_go == null) return;
	        var scrollRect = _settingsPanel_go.GetComponentInChildren<UnityEngine.UI.ScrollRect>(true);
	        RectTransform content = scrollRect != null ? scrollRect.content : null;
	        if (content == null) content = _settingsPanel_go.transform as RectTransform;
	        if (content == null) return;
	        int current = UnityEngine.PlayerPrefs.GetInt("SD_GPU_DeviceId", -1);
	        if (cudaCount > 0 && current > maxId) {
	            current = maxId;
	            UnityEngine.PlayerPrefs.SetInt("SD_GPU_DeviceId", current);
	            UnityEngine.PlayerPrefs.Save();
	        }
	        string deviceList = LaunchWebUIBatFile.GetCudaDeviceListString();
	        string labelBase = string.IsNullOrEmpty(deviceList)
	            ? "SD GPU — CUDA (-1=default, 0/1/2=index):"
	            : "SD GPU — CUDA (" + deviceList + "):";
	        var row = new GameObject("Row_SD_GPU");
	        row.transform.SetParent(content, false);
	        var rowRect = row.AddComponent<RectTransform>();
	        rowRect.sizeDelta = new Vector2(0, 40f);
	        var rowLayout = row.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
	        rowLayout.spacing = 8f;
	        rowLayout.padding = new RectOffset(4, 4, 2, 2);
	        rowLayout.childAlignment = TextAnchor.MiddleLeft;
	        rowLayout.childControlWidth = true;
	        rowLayout.childControlHeight = true;
	        rowLayout.childForceExpandWidth = false;
	        rowLayout.childForceExpandHeight = false;
	        var labelGo = new GameObject("Label");
	        labelGo.transform.SetParent(row.transform, false);
	        var labelRect = labelGo.AddComponent<RectTransform>();
	        var labelLE = labelGo.AddComponent<UnityEngine.UI.LayoutElement>();
	        labelLE.preferredWidth = 420f;
	        labelLE.preferredHeight = 36f;
	        var labelText = labelGo.AddComponent<TMPro.TextMeshProUGUI>();
	        _sdGpuLabel = labelText;
	        labelText.text = labelBase;
	        labelText.fontSize = 14;
	        labelText.color = new Color(0.9f, 0.9f, 0.9f, 1f);
	        labelText.raycastTarget = false;
	        labelText.enableWordWrapping = true;
	        var inputGo = new GameObject("Input");
	        inputGo.transform.SetParent(row.transform, false);
	        var inputRect = inputGo.AddComponent<RectTransform>();
	        var inputLE = inputGo.AddComponent<UnityEngine.UI.LayoutElement>();
	        inputLE.preferredWidth = 60f;
	        inputLE.preferredHeight = 24f;
	        var inputBg = inputGo.AddComponent<UnityEngine.UI.Image>();
	        inputBg.color = new Color(0.2f, 0.2f, 0.2f, 1f);
	        var inputField = inputGo.AddComponent<TMPro.TMP_InputField>();
	        var inputText = new GameObject("Text");
	        inputText.transform.SetParent(inputGo.transform, false);
	        var inputTextRect = inputText.AddComponent<RectTransform>();
	        inputTextRect.anchorMin = Vector2.zero;
	        inputTextRect.anchorMax = Vector2.one;
	        inputTextRect.sizeDelta = Vector2.zero;
	        var inputTextTMP = inputText.AddComponent<TMPro.TextMeshProUGUI>();
	        inputTextTMP.fontSize = 14;
	        inputTextTMP.color = Color.white;
	        inputField.textViewport = inputTextRect;
	        inputField.textComponent = inputTextTMP;
	        inputField.text = current.ToString();
	        var intInput = inputGo.AddComponent<IntegerInputField>();
	        intInput.SetInputField(inputField);
	        intInput.SetMin(-1);
	        intInput.SetMax(maxId);
	        intInput.SetValueWithoutNotify(current.ToString());

	        EnsureSdGpuSwitch(row.transform);
	        EnsureSDGpuRestartButton(row.transform);
	        // Assign last: the early-return above keys off this ref, so publishing it before the paired
	        // button exists would make a half-built row permanent.
	        _sdGpuDeviceId_input = intInput;
	        SyncSdGpuSwitch(current);
	    }

	    static int SdGpuInputMax(int cudaCount) {
	        if (cudaCount <= 0) return Settings_MGR.SD_GPU_ID_MAX;
	        var devices = LaunchWebUIBatFile.GetCudaDevices();
	        int maxId = 0;
	        for (int i = 0; i < devices.Count; i++)
	            if (devices[i].Index > maxId) maxId = devices[i].Index;
	        return maxId;
	    }

	    /// <summary>Re-query nvidia-smi and refresh the GPU switch. Settings can open without restarting Stable Projectorz.</summary>
	    public void RefreshSdGpuChoices() {
	        LaunchWebUIBatFile.InvalidateCudaDeviceCache();
	        int current = Settings_MGR.instance != null
	            ? Settings_MGR.instance.get_sdGpuDeviceId()
	            : UnityEngine.PlayerPrefs.GetInt("SD_GPU_DeviceId", -1);
	        int clamped = LaunchWebUIBatFile.ClampSdGpuSelection(current);
	        if (clamped != current)
	            StaticEvents.Invoke<int>("Settings:set_sdGpuDeviceId", clamped);
	        else
	            SyncSdGpuSwitch(clamped);
	    }

	    /// <summary>Match the CUDA switch to <paramref name="deviceId"/> without launching WebUI.</summary>
	    public void SyncSdGpuSwitch(int deviceId) {
	        if (_sdGpuDeviceId_input != null) {
	            _sdGpuDeviceId_input.SetMin(-1);
	            _sdGpuDeviceId_input.SetMax(SdGpuInputMax(LaunchWebUIBatFile.GetCudaDeviceCount()));
	            _sdGpuDeviceId_input.SetValueWithoutNotify(deviceId.ToString());
	        }
	        string deviceList = LaunchWebUIBatFile.GetCudaDeviceListString();
	        if (_sdGpuLabel != null) {
	            _sdGpuLabel.text = string.IsNullOrEmpty(deviceList)
	                ? "SD GPU — CUDA (-1=default, 0/1/2=index):"
	                : "SD GPU — CUDA (" + deviceList + "):";
	        }
	        if (_sdGpuSwitch == null) return;
	        _sdGpuSwitchIds.Clear();
	        _sdGpuSwitchIds.Add(-1);
	        var options = new System.Collections.Generic.List<TMP_Dropdown.OptionData> {
	            new TMP_Dropdown.OptionData("Default (auto)")
	        };
	        var devices = LaunchWebUIBatFile.GetCudaDevices();
	        int selected = 0;
	        for (int i = 0; i < devices.Count; i++) {
	            _sdGpuSwitchIds.Add(devices[i].Index);
	            options.Add(new TMP_Dropdown.OptionData(devices[i].Label));
	            if (devices[i].Index == deviceId) selected = options.Count - 1;
	        }
	        if (deviceId >= 0 && selected == 0 && devices.Count > 0) {
	            // Index was not in the list (clamp should have prevented this). Show the typed index anyway.
	            _sdGpuSwitchIds.Add(deviceId);
	            options.Add(new TMP_Dropdown.OptionData(deviceId + ": CUDA"));
	            selected = options.Count - 1;
	        }
	        _sdGpuSwitchMute = true;
	        _sdGpuSwitch.options = options;
	        _sdGpuSwitch.SetValueWithoutNotify(selected);
	        _sdGpuSwitch.RefreshShownValue();
	        _sdGpuSwitchMute = false;
	    }

	    void EnsureSdGpuSwitch(Transform row) {
	        if (row == null) return;
	        if (_sdGpuSwitch == null) {
	            foreach (Transform child in row) {
	                if (child != null && child.name == "SdGpuSwitch") {
	                    _sdGpuSwitch = child.GetComponent<TMP_Dropdown>();
	                    break;
	                }
	            }
	        }
	        if (_sdGpuLabel == null) {
	            foreach (Transform child in row) {
	                if (child != null && child.name == "Label") {
	                    _sdGpuLabel = child.GetComponent<TMP_Text>();
	                    break;
	                }
	            }
	        }
	        if (_sdGpuSwitch != null) return;
	        _sdGpuSwitch = CreateSdGpuDropdown(row);
	        _sdGpuSwitch.onValueChanged.AddListener(OnSdGpuSwitchChanged);
	    }

	    void OnSdGpuSwitchChanged(int option) {
	        if (_sdGpuSwitchMute) return;
	        if (option < 0 || option >= _sdGpuSwitchIds.Count) return;
	        int deviceId = _sdGpuSwitchIds[option];
	        StaticEvents.Invoke<int>("Settings:set_sdGpuDeviceId", deviceId);
	        // Picking a card restarts Forge only. Stable Projectorz keeps running.
	        RelaunchWebUiForGpuSwitch();
	    }

	    static TMP_Dropdown CreateSdGpuDropdown(Transform row) {
	        var root = new GameObject("SdGpuSwitch");
	        root.transform.SetParent(row, false);
	        var rootRt = root.AddComponent<RectTransform>();
	        rootRt.sizeDelta = new Vector2(260f, 24f);
	        var le = root.AddComponent<LayoutElement>();
	        le.preferredWidth = 260f;
	        le.preferredHeight = 24f;
	        le.flexibleWidth = 1f;
	        var bg = root.AddComponent<Image>();
	        bg.color = new Color(0.2f, 0.2f, 0.2f, 1f);
	        bg.raycastTarget = true;
	        var dropdown = root.AddComponent<TMP_Dropdown>();
	        dropdown.targetGraphic = bg;

	        var caption = new GameObject("Label");
	        caption.transform.SetParent(root.transform, false);
	        var captionRt = caption.AddComponent<RectTransform>();
	        captionRt.anchorMin = Vector2.zero;
	        captionRt.anchorMax = Vector2.one;
	        captionRt.offsetMin = new Vector2(8f, 1f);
	        captionRt.offsetMax = new Vector2(-8f, -1f);
	        var captionTmp = caption.AddComponent<TextMeshProUGUI>();
	        captionTmp.fontSize = 13;
	        captionTmp.color = Color.white;
	        captionTmp.alignment = TextAlignmentOptions.MidlineLeft;
	        captionTmp.raycastTarget = false;
	        dropdown.captionText = captionTmp;

	        var template = new GameObject("Template");
	        template.transform.SetParent(root.transform, false);
	        var templateRt = template.AddComponent<RectTransform>();
	        templateRt.anchorMin = new Vector2(0f, 0f);
	        templateRt.anchorMax = new Vector2(1f, 0f);
	        templateRt.pivot = new Vector2(0.5f, 1f);
	        templateRt.anchoredPosition = new Vector2(0f, 0f);
	        templateRt.sizeDelta = new Vector2(0f, 140f);
	        var templateImg = template.AddComponent<Image>();
	        templateImg.color = new Color(0.12f, 0.12f, 0.12f, 1f);
	        var scroll = template.AddComponent<ScrollRect>();
	        scroll.horizontal = false;
	        scroll.movementType = ScrollRect.MovementType.Clamped;

	        var viewport = new GameObject("Viewport");
	        viewport.transform.SetParent(template.transform, false);
	        var viewportRt = viewport.AddComponent<RectTransform>();
	        viewportRt.anchorMin = Vector2.zero;
	        viewportRt.anchorMax = Vector2.one;
	        viewportRt.sizeDelta = Vector2.zero;
	        viewportRt.offsetMin = Vector2.zero;
	        viewportRt.offsetMax = Vector2.zero;
	        var viewportImg = viewport.AddComponent<Image>();
	        viewportImg.color = new Color(1f, 1f, 1f, 0.02f);
	        viewport.AddComponent<Mask>().showMaskGraphic = false;

	        var content = new GameObject("Content");
	        content.transform.SetParent(viewport.transform, false);
	        var contentRt = content.AddComponent<RectTransform>();
	        contentRt.anchorMin = new Vector2(0f, 1f);
	        contentRt.anchorMax = new Vector2(1f, 1f);
	        contentRt.pivot = new Vector2(0.5f, 1f);
	        contentRt.sizeDelta = new Vector2(0f, 28f);
	        var contentLayout = content.AddComponent<VerticalLayoutGroup>();
	        contentLayout.childControlWidth = true;
	        contentLayout.childControlHeight = true;
	        contentLayout.childForceExpandWidth = true;
	        contentLayout.childForceExpandHeight = false;
	        var contentFit = content.AddComponent<ContentSizeFitter>();
	        contentFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

	        var item = new GameObject("Item");
	        item.transform.SetParent(content.transform, false);
	        var itemRt = item.AddComponent<RectTransform>();
	        itemRt.anchorMin = new Vector2(0f, 0.5f);
	        itemRt.anchorMax = new Vector2(1f, 0.5f);
	        itemRt.sizeDelta = new Vector2(0f, 28f);
	        var itemLe = item.AddComponent<LayoutElement>();
	        itemLe.preferredHeight = 28f;
	        var itemBg = item.AddComponent<Image>();
	        itemBg.color = new Color(0.18f, 0.18f, 0.18f, 1f);
	        var toggle = item.AddComponent<Toggle>();
	        toggle.targetGraphic = itemBg;

	        var itemLabelGo = new GameObject("Item Label");
	        itemLabelGo.transform.SetParent(item.transform, false);
	        var itemLabelRt = itemLabelGo.AddComponent<RectTransform>();
	        itemLabelRt.anchorMin = Vector2.zero;
	        itemLabelRt.anchorMax = Vector2.one;
	        itemLabelRt.offsetMin = new Vector2(8f, 1f);
	        itemLabelRt.offsetMax = new Vector2(-8f, -1f);
	        var itemLabel = itemLabelGo.AddComponent<TextMeshProUGUI>();
	        itemLabel.fontSize = 13;
	        itemLabel.color = Color.white;
	        itemLabel.alignment = TextAlignmentOptions.MidlineLeft;
	        itemLabel.raycastTarget = false;

	        scroll.viewport = viewportRt;
	        scroll.content = contentRt;
	        dropdown.template = templateRt;
	        dropdown.itemText = itemLabel;
	        template.SetActive(false);
	        return dropdown;
	    }

	    public const string SDGpuRestartButtonName = "RestartWebUI_ApplyGPU";

	    /// <summary>
	    /// Creates the "Restart WebUI (apply GPU)" button next to the SD GPU id field when it is absent.
	    /// Without it the id can be typed but never applied, and no other code path builds it.
	    /// </summary>
	    void EnsureSDGpuRestartButton(Transform row) {
	        if (row == null) return;
	        foreach (Transform child in row) {
	            if (child != null && child.name == SDGpuRestartButtonName) return;
	        }
	        var restartBtnGo = new GameObject(SDGpuRestartButtonName);
	        restartBtnGo.transform.SetParent(row, false);
	        var restartBtnRect = restartBtnGo.AddComponent<RectTransform>();
	        var restartBtnLE = restartBtnGo.AddComponent<UnityEngine.UI.LayoutElement>();
	        restartBtnLE.preferredWidth = 180f;
	        restartBtnLE.preferredHeight = 24f;
	        var restartBtnImg = restartBtnGo.AddComponent<UnityEngine.UI.Image>();
	        restartBtnImg.color = new Color(0.25f, 0.5f, 0.6f, 1f);
	        restartBtnImg.raycastTarget = true;
	        var restartBtn = restartBtnGo.AddComponent<UnityEngine.UI.Button>();
	        restartBtn.targetGraphic = restartBtnImg;
	        restartBtn.onClick.AddListener(OnRestartWebUI_ApplyGPU);
	        var restartBtnTextGo = new GameObject("Text");
	        restartBtnTextGo.transform.SetParent(restartBtnGo.transform, false);
	        var restartBtnTextRect = restartBtnTextGo.AddComponent<RectTransform>();
	        restartBtnTextRect.anchorMin = Vector2.zero;
	        restartBtnTextRect.anchorMax = Vector2.one;
	        restartBtnTextRect.sizeDelta = Vector2.zero;
	        var restartBtnText = restartBtnTextGo.AddComponent<TMPro.TextMeshProUGUI>();
	        restartBtnText.text = "Apply GPU (WebUI only)";
	        restartBtnText.fontSize = 12;
	        restartBtnText.color = new Color(0.95f, 0.95f, 0.95f, 1f);
	        restartBtnText.raycastTarget = false;
	    }

	    /// <summary>Runtime rows: enable paint undo + max steps (capped in Settings_MGR for RAM safety).</summary>
	    void EnsurePaintUndoSettingsRowsExist() {
	        // Resolve deps before any "already created" skip — destroyed panel/content must clear the flag so rows can be rebuilt.
	        if (_settingsPanel_go == null) {
	            _paintUndoSettingsRowsCreated = false;
	            return;
	        }
	        var scrollRect = _settingsPanel_go.GetComponentInChildren<UnityEngine.UI.ScrollRect>(true);
	        RectTransform content = scrollRect != null ? scrollRect.content : null;
	        if (content == null) content = _settingsPanel_go.transform as RectTransform;
	        if (content == null) {
	            _paintUndoSettingsRowsCreated = false;
	            return;
	        }
	        if (_paintUndoSettingsRowsCreated) {
	            if (PaintUndoSettingsRowsPresentUnder(content))
	                return;
	            DestroyPaintUndoSettingsRowsUnder(content);
	            _paintUndoSettingsRowsCreated = false;
	        }

	        bool undoOn = Settings_MGR.instance != null
		        ? Settings_MGR.instance.get_paintUndo_enabled()
		        : (PlayerPrefs.GetInt("paintUndo_enabled", 1) == 1);
	        int undoDepth = Settings_MGR.instance != null
		        ? Settings_MGR.instance.get_paintUndo_maxDepth()
		        : Mathf.Clamp(PlayerPrefs.GetInt("paintUndo_maxDepth", Settings_MGR.PAINT_UNDO_DEPTH_MAX), 1, Settings_MGR.PAINT_UNDO_DEPTH_MAX);

	        // Row: enable toggle
	        var rowEnable = new GameObject("Row_PaintUndo_Enable");
	        rowEnable.transform.SetParent(content, false);
	        var rowEnableRect = rowEnable.AddComponent<RectTransform>();
	        rowEnableRect.sizeDelta = new Vector2(0, 32f);
	        var rowEnableLayout = rowEnable.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
	        rowEnableLayout.spacing = 8f;
	        rowEnableLayout.padding = new RectOffset(4, 4, 2, 2);
	        rowEnableLayout.childAlignment = TextAnchor.MiddleLeft;
	        rowEnableLayout.childControlWidth = true;
	        rowEnableLayout.childControlHeight = true;
	        rowEnableLayout.childForceExpandWidth = false;
	        rowEnableLayout.childForceExpandHeight = false;

	        var labelEnGo = new GameObject("Label");
	        labelEnGo.transform.SetParent(rowEnable.transform, false);
	        var labelEnLE = labelEnGo.AddComponent<UnityEngine.UI.LayoutElement>();
	        labelEnLE.preferredWidth = 220f;
	        labelEnLE.preferredHeight = 26f;
	        var labelEnText = labelEnGo.AddComponent<TMPro.TextMeshProUGUI>();
	        labelEnText.text = "Paint undo & redo (Ctrl+Z; Ctrl+Y or Ctrl+Shift+Z):";
	        labelEnText.fontSize = 14;
	        labelEnText.color = new Color(0.9f, 0.9f, 0.9f, 1f);
	        labelEnText.raycastTarget = false;

	        var onOffGo = new GameObject(Settings_MGR.PAINT_UNDO_ONOFF_LABEL_NAME);
	        onOffGo.transform.SetParent(rowEnable.transform, false);
	        var onOffLE = onOffGo.AddComponent<UnityEngine.UI.LayoutElement>();
	        onOffLE.preferredWidth = 42f;
	        onOffLE.preferredHeight = 26f;
	        onOffGo.AddComponent<RectTransform>();
	        var onOffTmp = onOffGo.AddComponent<TMPro.TextMeshProUGUI>();
	        onOffTmp.fontSize = 15;
	        onOffTmp.fontStyle = FontStyles.Bold;
	        onOffTmp.alignment = TextAlignmentOptions.MidlineRight;
	        onOffTmp.raycastTarget = false;

	        var paintUndoToggle = CreateRuntimeSpzStyledToggle(rowEnable.transform, "Toggle_PaintUndo", new Vector2(128f, 28f), undoOn, greenWhenOn: true);
	        EventsBinder.Bind_Clickable_to_event("Settings:set_paintUndo_enabled", paintUndoToggle);
	        Settings_MGR.SyncPaintUndoOnOffLabel(paintUndoToggle, undoOn);

	        // Row: max depth
	        var rowDepth = new GameObject("Row_PaintUndo_Depth");
	        rowDepth.transform.SetParent(content, false);
	        var rowDepthRect = rowDepth.AddComponent<RectTransform>();
	        rowDepthRect.sizeDelta = new Vector2(0, 28f);
	        var rowDepthLayout = rowDepth.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
	        rowDepthLayout.spacing = 8f;
	        rowDepthLayout.padding = new RectOffset(4, 4, 2, 2);
	        rowDepthLayout.childAlignment = TextAnchor.MiddleLeft;
	        rowDepthLayout.childControlWidth = true;
	        rowDepthLayout.childControlHeight = true;
	        rowDepthLayout.childForceExpandWidth = false;
	        rowDepthLayout.childForceExpandHeight = false;

	        var labelDpGo = new GameObject("Label");
	        labelDpGo.transform.SetParent(rowDepth.transform, false);
	        var labelDpLE = labelDpGo.AddComponent<UnityEngine.UI.LayoutElement>();
	        labelDpLE.preferredWidth = 380f;
	        labelDpLE.preferredHeight = 24f;
	        var labelDpText = labelDpGo.AddComponent<TMPro.TextMeshProUGUI>();
	        labelDpText.text = $"Max undo steps (1–{Settings_MGR.PAINT_UNDO_DEPTH_MAX}, CPU RAM per step):";
	        labelDpText.fontSize = 14;
	        labelDpText.color = new Color(0.9f, 0.9f, 0.9f, 1f);
	        labelDpText.raycastTarget = false;

	        var inputGo = new GameObject("Input_PaintUndoDepth");
	        inputGo.transform.SetParent(rowDepth.transform, false);
	        inputGo.AddComponent<RectTransform>();
	        var inputLE = inputGo.AddComponent<UnityEngine.UI.LayoutElement>();
	        inputLE.preferredWidth = 56f;
	        inputLE.preferredHeight = 24f;
	        var inputBg = inputGo.AddComponent<UnityEngine.UI.Image>();
	        inputBg.color = new Color(0.2f, 0.2f, 0.2f, 1f);
	        var inputField = inputGo.AddComponent<TMPro.TMP_InputField>();
	        var inputText = new GameObject("Text");
	        inputText.transform.SetParent(inputGo.transform, false);
	        var inputTextRect = inputText.AddComponent<RectTransform>();
	        inputTextRect.anchorMin = Vector2.zero;
	        inputTextRect.anchorMax = Vector2.one;
	        inputTextRect.sizeDelta = Vector2.zero;
	        var inputTextTMP = inputText.AddComponent<TMPro.TextMeshProUGUI>();
	        inputTextTMP.fontSize = 14;
	        inputTextTMP.color = Color.white;
	        inputField.textViewport = inputTextRect;
	        inputField.textComponent = inputTextTMP;
	        inputField.text = undoDepth.ToString();
	        var intInput = inputGo.AddComponent<IntegerInputField>();
	        intInput.SetInputField(inputField);
	        intInput.SetMin(1);
	        intInput.SetMax(Settings_MGR.PAINT_UNDO_DEPTH_MAX);
	        intInput.SetValueWithoutNotify(undoDepth.ToString());
	        EventsBinder.Bind_Clickable_to_event("Settings:set_paintUndo_maxDepth", intInput);
	        _paintUndoSettingsRowsCreated = true;
	    }

	    /// <summary>Direct children of scroll content; matches names used in <see cref="EnsurePaintUndoSettingsRowsExist"/>.</summary>
	    static bool PaintUndoSettingsRowsPresentUnder(RectTransform content) {
	        if (content == null) return false;
	        bool hasEnable = false, hasDepth = false;
	        for (int i = 0; i < content.childCount; i++) {
	            var n = content.GetChild(i).name;
	            if (n == "Row_PaintUndo_Enable") hasEnable = true;
	            else if (n == "Row_PaintUndo_Depth") hasDepth = true;
	        }
	        return hasEnable && hasDepth;
	    }

	    static void DestroyPaintUndoSettingsRowsUnder(RectTransform content) {
	        if (content == null) return;
	        for (int i = content.childCount - 1; i >= 0; i--) {
	            Transform c = content.GetChild(i);
	            if (c.name == "Row_PaintUndo_Enable" || c.name == "Row_PaintUndo_Depth")
	                UnityEngine.Object.DestroyImmediate(c.gameObject);
	        }
	    }

	    /// <summary>
	    /// Runtime rows for reorderable ribbon tabs: unlock toggle (locked by default) plus Save / Reset of the tab order.
	    /// </summary>
	    void EnsureDynamicTabMovementRowsExist() {
	        if (_settingsPanel_go == null) {
	            _dynamicTabMovementRowsCreated = false;
	            return;
	        }
	        var scrollRect = _settingsPanel_go.GetComponentInChildren<UnityEngine.UI.ScrollRect>(true);
	        RectTransform content = scrollRect != null ? scrollRect.content : null;
	        if (content == null) content = _settingsPanel_go.transform as RectTransform;
	        if (content == null) {
	            _dynamicTabMovementRowsCreated = false;
	            return;
	        }
	        if (_dynamicTabMovementRowsCreated && _dynamicTabMovement_toggle != null) {
	            // Toggle alone is not enough — Save/Reset Order live on a second row.
	            if (DynamicTabMovementRowsPresentUnder(content))
	                return;
	            DestroyDynamicTabMovementRowsUnder(content);
	            _dynamicTabMovementRowsCreated = false;
	            _dynamicTabMovement_toggle = null;
	        }

	        bool unlocked = Settings_MGR.instance != null
		        ? Settings_MGR.instance.get_ui_dynamicTabMovement()
		        : RibbonTabOrder_Prefs.IsDynamicTabMovementEnabled();

	        var row = new GameObject("Row_DynamicTabMovement");
	        row.transform.SetParent(content, false);
	        var rowRect = row.AddComponent<RectTransform>();
	        rowRect.sizeDelta = new Vector2(0, 40f);
	        var rowLayout = row.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
	        rowLayout.spacing = 8f;
	        rowLayout.padding = new RectOffset(4, 4, 2, 2);
	        rowLayout.childAlignment = TextAnchor.MiddleLeft;
	        rowLayout.childControlWidth = true;
	        rowLayout.childControlHeight = true;
	        rowLayout.childForceExpandWidth = false;
	        rowLayout.childForceExpandHeight = false;

	        var labelGo = new GameObject("Label");
	        labelGo.transform.SetParent(row.transform, false);
	        labelGo.AddComponent<RectTransform>();
	        var labelLE = labelGo.AddComponent<UnityEngine.UI.LayoutElement>();
	        labelLE.preferredWidth = 420f;
	        labelLE.preferredHeight = 36f;
	        var labelText = labelGo.AddComponent<TMPro.TextMeshProUGUI>();
	        labelText.text = "Dynamic tab movement (drag ribbon tabs: ControlNet, Art, Mesh, add-ons):";
	        labelText.fontSize = 14;
	        labelText.color = new Color(0.9f, 0.9f, 0.9f, 1f);
	        labelText.raycastTarget = false;
	        labelText.enableWordWrapping = true;

	        _dynamicTabMovement_toggle = CreateRuntimeSpzStyledToggle(row.transform, "Toggle_DynamicTabMovement",
		        new Vector2(112f, 28f), unlocked, greenWhenOn: true);

	        var rowButtons = new GameObject("Row_DynamicTabMovement_Order");
	        rowButtons.transform.SetParent(content, false);
	        var rowButtonsRect = rowButtons.AddComponent<RectTransform>();
	        rowButtonsRect.sizeDelta = new Vector2(0, 32f);
	        var rowButtonsLayout = rowButtons.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
	        rowButtonsLayout.spacing = 8f;
	        rowButtonsLayout.padding = new RectOffset(4, 4, 2, 2);
	        rowButtonsLayout.childAlignment = TextAnchor.MiddleLeft;
	        rowButtonsLayout.childControlWidth = true;
	        rowButtonsLayout.childControlHeight = true;
	        rowButtonsLayout.childForceExpandWidth = false;
	        rowButtonsLayout.childForceExpandHeight = false;

	        var orderLabelGo = new GameObject("Label");
	        orderLabelGo.transform.SetParent(rowButtons.transform, false);
	        orderLabelGo.AddComponent<RectTransform>();
	        var orderLabelLE = orderLabelGo.AddComponent<UnityEngine.UI.LayoutElement>();
	        orderLabelLE.preferredWidth = 240f;
	        orderLabelLE.preferredHeight = 26f;
	        var orderLabelText = orderLabelGo.AddComponent<TMPro.TextMeshProUGUI>();
	        orderLabelText.text = "Tab order (kept for next launch):";
	        orderLabelText.fontSize = 14;
	        orderLabelText.color = new Color(0.9f, 0.9f, 0.9f, 1f);
	        orderLabelText.raycastTarget = false;

	        CreateRuntimeTextButton(rowButtons.transform, "SaveRibbonTabOrder", "Save Tab Order", 150f,
		        new Color(0.25f, 0.5f, 0.6f, 1f), "Settings:OnButton_SaveRibbonTabOrder");
	        CreateRuntimeTextButton(rowButtons.transform, "ResetRibbonTabOrder", "Reset Order", 120f,
		        new Color(0.42f, 0.32f, 0.32f, 1f), "Settings:OnButton_ResetRibbonTabOrder");

	        _dynamicTabMovementRowsCreated = true;
	    }

	    static bool DynamicTabMovementRowsPresentUnder(RectTransform content) {
	        if (content == null) return false;
	        bool hasToggle = false, hasOrder = false;
	        for (int i = 0; i < content.childCount; i++) {
	            var n = content.GetChild(i).name;
	            if (n == "Row_DynamicTabMovement") hasToggle = true;
	            else if (n == "Row_DynamicTabMovement_Order") hasOrder = true;
	        }
	        return hasToggle && hasOrder;
	    }

	    static void DestroyDynamicTabMovementRowsUnder(RectTransform content) {
	        if (content == null) return;
	        for (int i = content.childCount - 1; i >= 0; i--) {
	            Transform c = content.GetChild(i);
	            if (c.name == "Row_DynamicTabMovement" || c.name == "Row_DynamicTabMovement_Order")
	                UnityEngine.Object.DestroyImmediate(c.gameObject);
	        }
	    }

	    /// <summary>Simple settings-panel button (label + flat face) wired to a <see cref="StaticEvents"/> id via <see cref="EventsBinder"/>.</summary>
	    static Button CreateRuntimeTextButton(Transform rowParent, string rootName, string label, float width, Color face, string eventId) {
	        var go = new GameObject(rootName);
	        go.transform.SetParent(rowParent, false);
	        go.AddComponent<RectTransform>();
	        var le = go.AddComponent<UnityEngine.UI.LayoutElement>();
	        le.preferredWidth = width;
	        le.preferredHeight = 26f;
	        var img = go.AddComponent<Image>();
	        img.color = face;
	        img.raycastTarget = true;
	        var btn = go.AddComponent<Button>();
	        btn.targetGraphic = img;
	        var textGo = new GameObject("Text");
	        textGo.transform.SetParent(go.transform, false);
	        var textRect = textGo.AddComponent<RectTransform>();
	        textRect.anchorMin = Vector2.zero;
	        textRect.anchorMax = Vector2.one;
	        textRect.sizeDelta = Vector2.zero;
	        var tmp = textGo.AddComponent<TMPro.TextMeshProUGUI>();
	        tmp.text = label;
	        tmp.fontSize = 12;
	        tmp.color = new Color(0.95f, 0.95f, 0.95f, 1f);
	        tmp.alignment = TMPro.TextAlignmentOptions.Center;
	        tmp.raycastTarget = false;
	        if (!string.IsNullOrEmpty(eventId))
	            EventsBinder.Bind_Clickable_to_event(eventId, btn);
	        return btn;
	    }

	    void OnRestartWebUI_ApplyGPU() {
	        // Commit the GPU input and force-save to PlayerPrefs so this launch uses the visible value.
	        var gpuInput = _sdGpuDeviceId_input != null ? _sdGpuDeviceId_input : EventsBinder.FindComponent<IntegerInputField>("Settings:set_sdGpuDeviceId");
	        if (gpuInput != null) {
	            gpuInput.CommitCurrentText();
	            int deviceId = LaunchWebUIBatFile.ClampSdGpuSelection(gpuInput.recentVal);
	            UnityEngine.PlayerPrefs.SetInt("SD_GPU_DeviceId", deviceId);
	            UnityEngine.PlayerPrefs.Save();
	            StaticEvents.Invoke<int>("Settings:set_sdGpuDeviceId", deviceId);
	            if (deviceId < 0)
	                LaunchWebUIBatFile.ClearSdDeviceFromKnownWebuiFolders();
	        }
	        RelaunchWebUiForGpuSwitch();
	    }

	    void RelaunchWebUiForGpuSwitch() {
	        if (LaunchWebUIBatFile.instance != null) {
	            bool started = LaunchWebUIBatFile.instance.LaunchWebui_Manually(printStatusText_ifNotFound: true);
	            // Only claim success when a process actually started — LaunchWebUI owns fail/sticky text otherwise.
	            if (started && Viewport_StatusText.instance != null)
	                Viewport_StatusText.instance?.ShowStatusText(
	                    "Switching CUDA GPU. WebUI is restarting; Stable Projectorz stays open.", false, 4f, false);
	        } else if (Viewport_StatusText.instance != null)
	            Viewport_StatusText.instance?.ShowStatusText("GPU preference saved. Launch WebUI from the menu to apply.", false, 3f, false);
	    }

	    /// <summary>Runtime VSync / paint-undo toggles: matches in-scene settings toggles (sliced sprites) when assigned on this component.</summary>
	    Toggle CreateRuntimeSpzStyledToggle(Transform rowParent, string rootName, Vector2 size, bool initialOn, bool greenWhenOn) {
	        var root = new GameObject(rootName);
	        root.transform.SetParent(rowParent, false);
	        var rootRt = root.AddComponent<RectTransform>();
	        rootRt.sizeDelta = size;
	        var rootLe = root.AddComponent<LayoutElement>();
	        rootLe.preferredWidth = size.x;
	        rootLe.preferredHeight = size.y;
	        rootLe.minWidth = Mathf.Min(size.x, Mathf.Max(32f, size.x * 0.72f));
	        rootLe.minHeight = Mathf.Max(24f, size.y * 0.9f);

	        var host = new GameObject("ToggleHost");
	        host.transform.SetParent(root.transform, false);
	        StretchRectToParent(host.AddComponent<RectTransform>());

	        bool useAtlas = _settingsToggleFrameSprite != null && _settingsToggleCheckSprite != null;
	        var bg = host.AddComponent<Image>();
	        bg.raycastTarget = true;
	        Graphic graphic;
	        if (useAtlas) {
	            bg.sprite = _settingsToggleFrameSprite;
	            bg.type = Image.Type.Sliced;
	            bg.color = new Color(0.79514813f, 0.7285835f, 0.6933434f, 1f);
	            var chkGo = new GameObject("Checkmark");
	            chkGo.transform.SetParent(host.transform, false);
	            StretchRectToParent(chkGo.AddComponent<RectTransform>());
	            var chk = chkGo.AddComponent<Image>();
	            chk.sprite = _settingsToggleCheckSprite;
	            chk.type = Image.Type.Sliced;
	            chk.color = new Color(0.8980392f, 0.827451f, 0.7882353f, 1f);
	            chk.raycastTarget = false;
	            graphic = chk;
	        } else {
	            bg.color = new Color(0.22f, 0.22f, 0.24f, 1f);
	            graphic = AddToggleCheckmarkGraphic(host.transform);
	        }

	        var toggle = host.AddComponent<Toggle>();
	        toggle.targetGraphic = bg;
	        toggle.graphic = graphic;
	        toggle.toggleTransition = Toggle.ToggleTransition.Fade;
	        toggle.navigation = new Navigation { mode = Navigation.Mode.None };
	        if (useAtlas) {
	            if (greenWhenOn)
	                ApplyPaintUndoSlicedToggleColors(toggle);
	            else
	                ApplySettingsPrefabMatchToggleColors(toggle);
	        } else {
	            if (greenWhenOn)
	                ApplyPaintUndoEnableToggleColors(toggle);
	            else
	                ApplySelectableColors(toggle);
	        }
	        toggle.isOn = initialOn;
	        return toggle;
	    }

	    /// <summary>
	    /// Outer panel used ContentSizeFitter PreferredSize. Nomad taller rows / spacing made preferred
	    /// height cover the screen so click-outside never fired. Keep host size; ScrollRect scrolls.
	    /// </summary>
	    public void ClampSettingsPanelHitRect() {
	        if (_settingsPanel_go == null) return;
	        var csf = _settingsPanel_go.GetComponent<ContentSizeFitter>();
	        if (csf != null) {
	            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
	            csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
	        }
	        var rt = _settingsPanel_go.transform as RectTransform;
	        if (rt == null) return;
	        // Stretch fill of Settings_UI host (authored ~480×970, bottom-right).
	        rt.anchorMin = Vector2.zero;
	        rt.anchorMax = Vector2.one;
	        rt.pivot = new Vector2(1f, 0f);
	        rt.anchoredPosition = Vector2.zero;
	        rt.sizeDelta = Vector2.zero;
	        rt.offsetMin = Vector2.zero;
	        rt.offsetMax = Vector2.zero;
	    }

	    const string SettingsScrollbarName = "SettingsScrollbar";
	    const float SettingsScrollbarWidth = 12f;

	    /// <summary>
	    /// Runtime option rows were ~28px with long labels and parent spacing 0 → text overlapped.
	    /// Enforce readable row height, label wrap, and vertical gaps; kill negative TMP lineSpacing.
	    /// Also wire the missing vertical bar + wheel catcher (prefab ScrollRect has neither).
	    /// </summary>
	    public void FixSettingsScrollReadability() {
	        if (_settingsPanel_go == null) return;
	        ClampSettingsPanelHitRect();
	        var scrollRect = _settingsPanel_go.GetComponentInChildren<ScrollRect>(true);
	        if (scrollRect == null) return;
	        EnsureSettingsScrollChrome(scrollRect);
	        RectTransform content = scrollRect.content;
	        if (content == null) return;

	        var vlg = content.GetComponent<VerticalLayoutGroup>();
	        if (vlg != null) {
	            vlg.spacing = Mathf.Max(vlg.spacing, 12f);
	            vlg.childControlHeight = true;
	            vlg.childForceExpandHeight = false;
	            var pad = vlg.padding;
	            pad.top = Mathf.Max(pad.top, 8);
	            pad.bottom = Mathf.Max(pad.bottom, 12);
	            vlg.padding = pad;
	        }

	        for (int i = 0; i < content.childCount; i++) {
	            Transform child = content.GetChild(i);
	            if (child == null || !child.name.StartsWith("Row_", StringComparison.Ordinal))
	                continue;
	            StyleRuntimeSettingsOptionRow(child);
	        }

	        foreach (var tmp in content.GetComponentsInChildren<TextMeshProUGUI>(true)) {
	            if (tmp == null) continue;
	            if (tmp.lineSpacing < 0f)
	                tmp.lineSpacing = 0f;
	        }

	        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
	        var scrollRt = scrollRect.transform as RectTransform;
	        if (scrollRt != null)
	            LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRt);
	    }

	    /// <summary>
	    /// Prefab ScrollRect has no <see cref="ScrollRect.verticalScrollbar"/> and no viewport graphic,
	    /// so overflow rows were unreachable except by hoping a child Graphic ate the wheel (and the
	    /// camera still stole scroll when the pointer sat in empty padding). Connectivity: bar + wheel
	    /// catcher are both required; do not keep one half.
	    /// </summary>
	    public Scrollbar EnsureSettingsScrollChrome(ScrollRect scroll) {
	        if (scroll == null) return null;
	        scroll.horizontal = false;
	        scroll.vertical = true;
	        if (scroll.scrollSensitivity < 24f)
	            scroll.scrollSensitivity = 40f;
	        scroll.movementType = ScrollRect.MovementType.Clamped;
	        EnsureSettingsWheelCatcher(scroll);
	        Scrollbar bar = EnsureSettingsScrollbar(scroll);
	        if (bar == null || bar.handleRect == null) {
	            Debug.LogWarning("[Settings_UI] Could not build the settings scrollbar — wheel scrolling still works.");
	            return null;
	        }
	        if (scroll.content != null) {
	            var csf = scroll.content.GetComponent<ContentSizeFitter>();
	            if (csf == null)
	                csf = scroll.content.gameObject.AddComponent<ContentSizeFitter>();
	            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
	            var vlg = scroll.content.GetComponent<VerticalLayoutGroup>();
	            if (vlg != null) {
	                var pad = vlg.padding;
	                pad.right = Mathf.Max(pad.right, Mathf.CeilToInt(SettingsScrollbarWidth) + 2);
	                vlg.padding = pad;
	            }
	        }
	        var le = scroll.GetComponent<LayoutElement>();
	        if (le != null)
	            le.flexibleHeight = 1f;
	        ThemeSettingsScrollbar(scroll);
	        return bar;
	    }

	    /// <summary>Transparent Image so IScrollHandler fires over empty padding, not the viewport behind.</summary>
	    static void EnsureSettingsWheelCatcher(ScrollRect scroll) {
	        if (scroll == null) return;
	        var img = scroll.GetComponent<Image>();
	        if (img == null)
	            img = scroll.gameObject.AddComponent<Image>();
	        // RectMask2D does not need alpha; Color.clear still raycasts when raycastTarget is on.
	        if (img.color.a > 0.05f)
	            img.color = new Color(0f, 0f, 0f, 0f);
	        img.raycastTarget = true;
	        if (img.sprite == null)
	            img.sprite = UiRuntimeSprites.SolidRect;
	        if (scroll.viewport == null)
	            scroll.viewport = scroll.transform as RectTransform;
	    }

	    Scrollbar EnsureSettingsScrollbar(ScrollRect scroll) {
	        if (scroll == null) return null;
	        Scrollbar bar = scroll.verticalScrollbar;
	        if (bar == null) {
	            Transform existing = scroll.transform.Find(SettingsScrollbarName);
	            bar = existing != null ? existing.GetComponent<Scrollbar>() : null;
	        }
	        if (bar == null)
	            bar = BuildSettingsVerticalScrollbar(scroll.transform);
	        if (bar == null || bar.handleRect == null)
	            return null;
	        scroll.verticalScrollbar = bar;
	        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
	        scroll.verticalScrollbarSpacing = 0f;
	        return bar;
	    }

	    static Scrollbar BuildSettingsVerticalScrollbar(Transform parent) {
	        if (parent == null) return null;
	        var barObj = new GameObject(SettingsScrollbarName);
	        barObj.layer = parent.gameObject.layer;
	        barObj.transform.SetParent(parent, false);
	        barObj.transform.SetAsLastSibling();
	        var barRect = barObj.AddComponent<RectTransform>();
	        barRect.anchorMin = new Vector2(1f, 0f);
	        barRect.anchorMax = new Vector2(1f, 1f);
	        barRect.pivot = new Vector2(1f, 1f);
	        barRect.sizeDelta = new Vector2(SettingsScrollbarWidth, 0f);
	        barRect.anchoredPosition = Vector2.zero;
	        var trackImg = barObj.AddComponent<Image>();
	        trackImg.sprite = UiRuntimeSprites.SolidRect;
	        trackImg.type = Image.Type.Simple;
	        trackImg.color = new Color(30f / 255f, 30f / 255f, 33f / 255f, 0.85f);
	        trackImg.raycastTarget = true;

	        var areaObj = new GameObject("Sliding Area");
	        areaObj.layer = barObj.layer;
	        areaObj.transform.SetParent(barObj.transform, false);
	        var areaRect = areaObj.AddComponent<RectTransform>();
	        areaRect.anchorMin = Vector2.zero;
	        areaRect.anchorMax = Vector2.one;
	        areaRect.sizeDelta = Vector2.zero;
	        areaRect.anchoredPosition = Vector2.zero;

	        var handleObj = new GameObject("Handle");
	        handleObj.layer = barObj.layer;
	        handleObj.transform.SetParent(areaObj.transform, false);
	        var handleRect = handleObj.AddComponent<RectTransform>();
	        handleRect.anchorMin = Vector2.zero;
	        handleRect.anchorMax = Vector2.one;
	        handleRect.sizeDelta = Vector2.zero;
	        handleRect.anchoredPosition = Vector2.zero;
	        var handleImg = handleObj.AddComponent<Image>();
	        handleImg.sprite = UiRuntimeSprites.SolidRect;
	        handleImg.type = Image.Type.Simple;
	        handleImg.color = new Color(88f / 255f, 88f / 255f, 96f / 255f, 0.95f);
	        handleImg.raycastTarget = true;

	        var bar = barObj.AddComponent<Scrollbar>();
	        bar.direction = Scrollbar.Direction.BottomToTop;
	        bar.handleRect = handleRect;
	        bar.targetGraphic = handleImg;
	        bar.transition = Selectable.Transition.ColorTint;
	        return bar;
	    }

	    void ThemeSettingsScrollbar(ScrollRect scroll = null) {
	        if (scroll == null && _settingsPanel_go != null)
	            scroll = _settingsPanel_go.GetComponentInChildren<ScrollRect>(true);
	        if (scroll == null || scroll.verticalScrollbar == null) return;
	        var bar = scroll.verticalScrollbar;
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            SpzUiThemeOps.RestoreBoundChromeUnder(bar.transform);
	            return;
	        }
	        var t = SpzUiThemeOps.Active;
	        var track = bar.GetComponent<Image>();
	        if (track != null)
	            SpzUiThemeOps.ApplyBoundChromeGraphic(track, Color.Lerp(t.panelBg, t.controlBg, 0.35f));
	        if (bar.targetGraphic is Image handle)
	            SpzUiThemeOps.ApplyBoundChromeGraphic(handle, Color.Lerp(t.controlBg, t.accent, 0.25f));
	    }

	    static void StyleRuntimeSettingsOptionRow(Transform row) {
	        if (row == null) return;
	        var rowLe = row.GetComponent<LayoutElement>();
	        if (rowLe == null)
	            rowLe = row.gameObject.AddComponent<LayoutElement>();
	        rowLe.minHeight = 44f;
	        rowLe.preferredHeight = 48f;
	        rowLe.flexibleHeight = 0f;

	        var hlg = row.GetComponent<HorizontalLayoutGroup>();
	        if (hlg != null) {
	            hlg.padding = new RectOffset(4, 8, 8, 8);
	            hlg.spacing = Mathf.Max(hlg.spacing, 10f);
	            hlg.childAlignment = TextAnchor.MiddleLeft;
	            hlg.childControlHeight = true;
	            hlg.childForceExpandHeight = false;
	        }

	        var labelTmp = row.Find("Label")?.GetComponent<TextMeshProUGUI>();
	        if (labelTmp == null) return;
	        labelTmp.enableWordWrapping = true;
	        labelTmp.overflowMode = TextOverflowModes.Ellipsis;
	        labelTmp.lineSpacing = 0f;
	        labelTmp.fontSize = 13f;
	        labelTmp.alignment = TextAlignmentOptions.MidlineLeft;
	        var labelLe = labelTmp.GetComponent<LayoutElement>();
	        if (labelLe != null) {
	            labelLe.minHeight = 36f;
	            labelLe.preferredHeight = 40f;
	            labelLe.flexibleWidth = 1f;
	            if (labelLe.preferredWidth < 280f)
	                labelLe.preferredWidth = 320f;
	        }
	    }

	    /// <summary>
	    /// Themes panel shell, fields, controls, and ON-state success on known Settings_UI widgets.
	    /// Also themes launcher buttons (gear / help) that live outside the panel hierarchy.
	    /// Wireframe/noise/product colors stay in Settings_MGR and are not touched.
	    /// </summary>
	    void ApplyThemeTokens() {
	        ThemeSettingsLauncherButtons();
	        if (_settingsPanel_go == null) return;
	        ClampSettingsPanelHitRect();
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            SpzUiThemeOps.RestoreBoundChromeUnder(_settingsPanel_go.transform);
	            SpzUiThemeOps.RefreshScaledLayoutGroupsUnder(_settingsPanel_go.transform);
	            return;
	        }
	        var t = SpzUiThemeOps.Active;
	        var panelImg = _settingsPanel_go.GetComponent<Image>();
	        if (panelImg != null) {
	            // Opaque enough that welcome/help text does not ghost through the settings list.
	            Color shell = t.panelBg;
	            shell.a = Mathf.Max(shell.a, 0.96f);
	            SpzUiThemeOps.ApplyBoundChromeGraphic(panelImg, shell);
	        }
	        foreach (var btn in _settingsPanel_go.GetComponentsInChildren<Button>(true)) {
	            if (btn == null) continue;
	            // Skip product color swatch buttons (wireframe/noise) — those are prefs, not chrome.
	            if (ReferenceEquals(btn, _wireframeColor_button) || ReferenceEquals(btn, _noiseColor_button))
	                continue;
	            if (IsUnderProductColorSurface(btn.transform))
	                continue;
	            SpzUiThemeOps.EnsureSelectableHitFace(btn);
	            // Glyph-as-face buttons (close/X, icons) — SolidSquare blanks them under Nomad.
	            if (SpzUiThemeOps.IsAuthoredIconFace(btn.targetGraphic)) {
	                if (btn.targetGraphic is Image face)
	                    SpzUiThemeOps.ApplyBoundChromeIconTint(face, t.iconTint);
	                SpzUiThemeOps.ClearNonFaceRaycastsForTheme(btn);
	                continue;
	            }
	            bool primary = ReferenceEquals(btn, _restoreDefaults_button)
	                           || ReferenceEquals(btn, _openAddonManager_button);
	            Color normal = primary ? Color.Lerp(t.controlBg, t.accent, 0.55f) : t.controlBg;
			SpzUiThemeOps.ApplyBoundChromeSelectable(btn, normal, t.accent);
			if (btn.targetGraphic is Image btnImg)
				SpzUiThemeOps.ApplyRoundedControlSprite(btnImg, markEligible: true);
	        }
	        foreach (var toggle in _settingsPanel_go.GetComponentsInChildren<Toggle>(true)) {
	            if (toggle == null || IsUnderProductColorSurface(toggle.transform)) continue;
	            // CUDA GPU dropdown rows are toggles; settings ON-colors would restyle the popup.
	            if (toggle.GetComponentInParent<TMP_Dropdown>(true) != null) continue;
	            ApplyThemeToggleColors(toggle, t);
	            // Round the frame only — never replace the checkmark face sprite.
	            if (toggle.targetGraphic is Image toggleBg)
	                SpzUiThemeOps.ApplyRoundedControlSprite(toggleBg, markEligible: true);
	        }
	        foreach (var gpuSwitch in _settingsPanel_go.GetComponentsInChildren<TMP_Dropdown>(true)) {
	            if (gpuSwitch == null || IsUnderProductColorSurface(gpuSwitch.transform)) continue;
	            var ddBg = gpuSwitch.GetComponent<Image>();
	            if (ddBg != null) {
	                SpzUiThemeOps.ApplyBoundChromeGraphic(ddBg, t.fieldBg);
	                SpzUiThemeOps.ApplyRoundedControlSprite(ddBg, markEligible: true);
	            }
	            if (gpuSwitch.captionText != null)
	                SpzUiThemeOps.ApplyBoundChromeTmp(gpuSwitch.captionText, t.textPrimary);
	            if (gpuSwitch.itemText != null)
	                SpzUiThemeOps.ApplyBoundChromeTmp(gpuSwitch.itemText, t.textPrimary);
	        }
	        foreach (var input in _settingsPanel_go.GetComponentsInChildren<TMP_InputField>(true)) {
	            if (input == null || IsUnderProductColorSurface(input.transform)) continue;
	            var bg = input.GetComponent<Image>();
	            if (bg != null) {
	                SpzUiThemeOps.ApplyBoundChromeGraphic(bg, t.fieldBg);
	                SpzUiThemeOps.ApplyRoundedControlSprite(bg, markEligible: true);
	            }
	            if (input.textComponent != null)
	                SpzUiThemeOps.ApplyBoundChromeTmp(input.textComponent, t.textPrimary);
	            if (input.placeholder is TMP_Text ph)
	                SpzUiThemeOps.ApplyBoundChromeTmp(ph, t.textMuted);
	        }
	        foreach (var tmp in _settingsPanel_go.GetComponentsInChildren<TextMeshProUGUI>(true)) {
	            if (tmp == null || IsUnderProductColorSurface(tmp.transform)) continue;
	            if (tmp.gameObject.name == "Placeholder" || tmp.gameObject.name == "Checkmark")
	                continue;
	            if (tmp.GetComponentInParent<TMP_InputField>(true) != null)
	                continue;
	            // Short chrome captions on buttons/toggles — Compact truncates long Settings prefs.
	            if (tmp.GetComponentInParent<Button>(true) != null
	                || tmp.GetComponentInParent<Toggle>(true) != null) {
	                string raw = tmp.text ?? "";
	                bool useReadable = raw.IndexOf(' ') >= 0 || raw.Length >= 10;
	                if (useReadable)
	                    SpzUiThemeOps.ApplyBoundChromeReadableBodyTmp(tmp, t.textPrimary, 12f);
	                else
	                    SpzUiThemeOps.ApplyBoundChromeCompactToolLabelTmp(tmp, t.textPrimary, 12f);
	            } else {
	                SpzUiThemeOps.ApplyBoundChromeTmp(tmp, t.textPrimary);
	                tmp.characterSpacing = 0f;
	            }
	            if (tmp.lineSpacing < 0f)
	                tmp.lineSpacing = 0f;
	        }
	        // Compact clears label raycasts — re-assert face-only hits after label pass.
	        foreach (var btn in _settingsPanel_go.GetComponentsInChildren<Button>(true)) {
	            if (btn == null) continue;
	            if (ReferenceEquals(btn, _wireframeColor_button) || ReferenceEquals(btn, _noiseColor_button))
	                continue;
	            if (IsUnderProductColorSurface(btn.transform))
	                continue;
	            SpzUiThemeOps.EnsureSelectableHitFace(btn);
	            SpzUiThemeOps.ClearNonFaceRaycastsForTheme(btn);
	        }
	        foreach (var slider in _settingsPanel_go.GetComponentsInChildren<Slider>(true)) {
	            if (slider == null || IsUnderProductColorSurface(slider.transform)) continue;
	            SpzUiThemeOps.ApplyNomadSliderChrome(slider);
	        }
	        foreach (var lg in _settingsPanel_go.GetComponentsInChildren<LayoutGroup>(true)) {
	            if (lg == null || IsUnderProductColorSurface(lg.transform)) continue;
	            SpzUiThemeOps.ApplyScaledLayoutGroup(lg);
	        }
	        ThemeSettingsScrollbar();
	    }

	    /// <summary>
	    /// Gear / help launchers sit outside the settings panel — theme them even when the panel is closed.
	    /// </summary>
	    void ThemeSettingsLauncherButtons() {
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            if (_openSettingsPanel_button != null) {
	                SpzUiThemeOps.RestoreBoundChromeUnder(_openSettingsPanel_button.transform);
	                HideMonolithUnder(_openSettingsPanel_button.transform);
	            }
	            if (_openHelpSettingsPanel_button != null) {
	                SpzUiThemeOps.RestoreBoundChromeUnder(_openHelpSettingsPanel_button.transform);
	                HideMonolithUnder(_openHelpSettingsPanel_button.transform);
	            }
	            return;
	        }
	        var t = SpzUiThemeOps.Active;
	        ThemeFlatLauncherButton(_openSettingsPanel_button, StudioLineIcon.Settings, t);
	        ThemeFlatLauncherButton(_openHelpSettingsPanel_button, StudioLineIcon.Eye, t);
	    }

	    static void HideMonolithUnder(Transform root) {
	        if (root == null) return;
	        foreach (var tr in root.GetComponentsInChildren<Transform>(true)) {
	            if (tr == null) continue;
	            string n = tr.name ?? "";
	            if (n == "MonolithLineIcon" || n == "MonolithActiveBar")
	                tr.gameObject.SetActive(false);
	        }
	    }

	    /// <summary>
	    /// Gear / help launchers: solid square + line icon only.
	    /// Strip-label "SETTINGS" + gear over the adjacent "thank" cell read as an overlay soup.
	    /// </summary>
	    static void ThemeFlatLauncherButton(Button btn, StudioLineIcon glyph, SpzUiThemeOps.ThemeTokens t) {
	        if (btn == null) return;
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            SpzUiThemeOps.RestoreBoundChromeUnder(btn.transform);
	            HideMonolithUnder(btn.transform);
	            return;
	        }
	        SpzUiThemeOps.EnsureSelectableHitFace(btn);
	        if (btn.targetGraphic == null) return;
	        SpzUiThemeOps.ApplySolidSquareChrome(btn, t.controlBg, t.accent);
	        if (btn.targetGraphic != null)
	            btn.targetGraphic.raycastTarget = true;
	        SpzUiThemeOps.ApplyControlLineIcon(btn.transform, glyph, 18f);
	        foreach (var tmp in btn.GetComponentsInChildren<TextMeshProUGUI>(true)) {
	            if (tmp == null) continue;
	            // Snapshot via BoundChrome before hide — leave Restore SPZ must unwind.
	            SpzUiThemeOps.ApplyBoundChromeTmp(tmp, t.textPrimary);
	            SpzUiThemeOps.HideAuthoredGraphicForTheme(tmp);
	        }
	        SpzUiThemeOps.ClearNonFaceRaycastsForTheme(btn);
	    }

	    /// <summary>True when screen point hits the gear or help launcher (outside the panel rect).</summary>
	    public bool IsPointerOverLauncher(Vector2 screenPos, Camera cam) {
	        if (IsOverButton(_openSettingsPanel_button, screenPos, cam)) return true;
	        if (IsOverButton(_openHelpSettingsPanel_button, screenPos, cam)) return true;
	        return false;
	    }

	    static bool IsOverButton(Button btn, Vector2 screenPos, Camera cam) {
	        if (btn == null || !btn.isActiveAndEnabled) return false;
	        var rt = btn.transform as RectTransform;
	        return rt != null && RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, cam);
	    }

	    /// <summary>
	    /// Color picker / final-color preview surfaces hold product RGB — not chrome tokens.
	    /// </summary>
	    bool IsUnderProductColorSurface(Transform t) {
	        if (t == null) return false;
	        if (_settings_colorPicker != null && t.IsChildOf(_settings_colorPicker.transform))
	            return true;
	        return false;
	    }

	    static void ApplyThemeToggleColors(Toggle tgl, SpzUiThemeOps.ThemeTokens t) {
	        if (tgl == null) return;
	        // Ensure + BoundChrome graphic only under Nomad — CreateToggle* runs on builtin too.
	        if (!SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            SpzUiThemeOps.RestoreBoundChromeUnder(tgl.transform);
	            ApplySettingsPrefabMatchToggleColors(tgl);
	            return;
	        }
	        tgl.transition = Selectable.Transition.ColorTint;
	        SpzUiThemeOps.EnsureSelectableHitFace(tgl);
	        // Image.color = chrome token; ColorBlock stays white-based so Unity does not multiply twice.
	        if (tgl.targetGraphic != null)
	            SpzUiThemeOps.ApplyBoundChromeGraphic(tgl.targetGraphic, t.controlBg);
	        SpzUiThemeOps.SnapshotAuthoredColorBlock(tgl);
	        var colors = tgl.colors;
	        colors.normalColor = Color.white;
	        colors.highlightedColor = Color.Lerp(Color.white, t.accent, 0.25f);
	        colors.pressedColor = Color.Lerp(Color.white, t.accent, 0.55f);
	        colors.selectedColor = Color.Lerp(Color.white, t.success, 0.35f);
	        colors.disabledColor = new Color(1f, 1f, 1f, 0.45f);
	        tgl.colors = colors;
	        if (tgl.graphic != null)
	            SpzUiThemeOps.ApplyBoundChromeGraphic(tgl.graphic, t.success);
	    }

	    /// <summary>Same ColorBlock as built-in Settings_UI.prefab toggles (tints sliced frame).</summary>
	    static void ApplySettingsPrefabMatchToggleColors(Selectable sel) {
	        var t = SpzUiThemeOps.Active;
	        Color accent = SpzUiThemeOps.ShouldRecolorBoundChrome
	            ? t.accent
	            : new Color(0.55f, 0.55f, 0.58f, 1f);
	        Color success = SpzUiThemeOps.ShouldRecolorBoundChrome
	            ? t.success
	            : new Color(0.35f, 0.72f, 0.42f, 1f);
	        sel.transition = Selectable.Transition.ColorTint;
	        SpzUiThemeOps.SnapshotAuthoredColorBlock(sel);
	        sel.colors = new ColorBlock {
	            normalColor = Color.white,
	            highlightedColor = Color.Lerp(Color.white, accent, 0.15f),
	            pressedColor = Color.Lerp(Color.white, accent, 0.35f),
	            selectedColor = Color.Lerp(Color.white, success, 0.35f),
	            disabledColor = new Color(0.78431374f, 0.78431374f, 0.78431374f, 0.5019608f),
	            colorMultiplier = 1f,
	            fadeDuration = 0.1f
	        };
	    }

	    /// <summary>Green selected tint on sliced frame; normal white so sprite skin shows through.</summary>
	    static void ApplyPaintUndoSlicedToggleColors(Toggle t) {
	        ApplyThemeToggleColors(t, SpzUiThemeOps.Active);
	    }

	    /// <summary>Apply hover/pressed/selected colors so the control looks selectable and shows active state.</summary>
	    static void ApplySelectableColors(Selectable sel, Color? whenOnTint = null) {
	        sel.transition = Selectable.Transition.ColorTint;
	        var t = SpzUiThemeOps.Active;
	        // On builtin, keep the authored targetGraphic set by CreateToggle*; only retint when themed.
	        if (SpzUiThemeOps.ShouldRecolorBoundChrome) {
	            SpzUiThemeOps.EnsureSelectableHitFace(sel);
	            if (sel.targetGraphic != null)
	                SpzUiThemeOps.ApplyBoundChromeGraphic(sel.targetGraphic, t.controlBg);
	        }
	        Color accent = SpzUiThemeOps.ShouldRecolorBoundChrome
	            ? t.accent
	            : new Color(0.55f, 0.55f, 0.58f, 1f);
	        Color success = SpzUiThemeOps.ShouldRecolorBoundChrome
	            ? t.success
	            : new Color(0.35f, 0.72f, 0.42f, 1f);
	        SpzUiThemeOps.SnapshotAuthoredColorBlock(sel);
	        var block = new ColorBlock {
	            normalColor = Color.white,
	            highlightedColor = Color.Lerp(Color.white, accent, 0.25f),
	            pressedColor = Color.Lerp(Color.white, accent, 0.55f),
	            selectedColor = whenOnTint ?? success,
	            disabledColor = new Color(0.2f, 0.2f, 0.2f, 0.5f),
	            colorMultiplier = 1f,
	            fadeDuration = 0.12f
	        };
	        sel.colors = block;
	    }

	    /// <summary>Toggle ON = bright green box (selected); OFF = dark gray. Improves visibility vs generic gray toggles.</summary>
	    static void ApplyPaintUndoEnableToggleColors(Toggle t) {
	        ApplyThemeToggleColors(t, SpzUiThemeOps.Active);
	    }

	    static void StretchRectToParent(RectTransform r) {
	        r.anchorMin = Vector2.zero;
	        r.anchorMax = Vector2.one;
	        r.offsetMin = Vector2.zero;
	        r.offsetMax = Vector2.zero;
	        r.sizeDelta = Vector2.zero;
	    }

	    /// <summary>Child checkmark for uGUI Toggle.graphic. Toggle + clickable Image must live on the same GameObject as the Toggle component.</summary>
	    static TMPro.TextMeshProUGUI AddToggleCheckmarkGraphic(Transform toggleRoot) {
	        var checkGo = new GameObject("Checkmark");
	        checkGo.transform.SetParent(toggleRoot, false);
	        var checkRect = checkGo.AddComponent<RectTransform>();
	        StretchRectToParent(checkRect);
	        var checkTmp = checkGo.AddComponent<TMPro.TextMeshProUGUI>();
	        checkTmp.text = "\u2713";
	        checkTmp.fontSize = 20;
	        checkTmp.fontStyle = FontStyles.Bold;
	        checkTmp.alignment = TextAlignmentOptions.Center;
	        checkTmp.color = Color.white;
	        checkTmp.raycastTarget = false;
	        return checkTmp;
	    }
	}
}//end namespace
