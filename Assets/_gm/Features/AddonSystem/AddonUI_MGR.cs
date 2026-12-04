using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using TMPro;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace spz {

	/// <summary>
	/// Manages dynamic UI creation for add-ons.
	/// Creates panels, buttons, and other UI elements requested by Python add-ons.
	/// </summary>
	public partial class AddonUI_MGR : MonoBehaviour {
		public static AddonUI_MGR instance { get; private set; }
		
		[SerializeField] RectTransform _addonPanelsParent; // Where to place add-on panels
		[SerializeField] GameObject _panelPrefab; // Generic panel prefab
		[SerializeField] GameObject _buttonPrefab; // Generic button prefab
		
		// Registry of UI elements by add-on ID
		private Dictionary<string, List<GameObject>> _addonUIElements = new Dictionary<string, List<GameObject>>();
		
		// Callback registry for button clicks
		private Dictionary<string, Action> _buttonCallbacks = new Dictionary<string, Action>();
		
		const string StableProjectorzGoAddonId = "StableProjectorzGO";
		const string NomadThemeAddonId = "NomadThemeSPZ";
		const string NomadThemeId = "nomad-inspired";
		const string NomadThemeLabel = "Nomad inspired";
		const float NomadDefaultFontScale = 0.84f;
		const float NomadDefaultSpacingScale = 0.94f;
		/// <summary>Charcoal skybox RGB from Nomad panel_bg / field_bg.</summary>
		static readonly Color NomadSkyboxTop = new Color(0x1E / 255f, 0x1F / 255f, 0x23 / 255f, 1f);
		static readonly Color NomadSkyboxBottom = new Color(0x12 / 255f, 0x13 / 255f, 0x17 / 255f, 1f);

		string _nomadFontScaleSliderId;
		string _nomadSpacingScaleSliderId;
		bool _nomadSkyboxCaptured;
		Color _nomadSkyboxTopBefore = Color.clear;
		Color _nomadSkyboxBottomBefore = Color.clear;

		/// <summary>Pro-Studio Monolith palette from the supplied Nomad UI replication design (rpc 1.13 scales).</summary>
		static JObject BuildNomadThemeTokens(float fontScale = NomadDefaultFontScale, float spacingScale = NomadDefaultSpacingScale) {
			return new JObject {
				["panel_bg"] = "#1E1F23F2",
				["control_bg"] = "#292A2EFF",
				["field_bg"] = "#545454FF",
				["accent"] = "#F2CA50FF",
				["text_primary"] = "#F4F3F7FF",
				["text_muted"] = "#E9DFC8FF",
				["handle"] = "#C8C5CBFF",
				["success"] = "#7BC96FFF",
				["danger"] = "#FFB4ABFF",
				["border"] = "#99907C66",
				["tab_active"] = "#343539FF",
				["selection"] = "#F2CA5033",
				["icon_tint"] = "#D0C5AFFF",
				["font_scale"] = fontScale,
				["spacing_scale"] = spacingScale,
				["corner_radius"] = 0,
				["panel_width"] = 220,
				["panel_alpha"] = 0.92,
				["ribbon_icon_only"] = 1,
			};
		}
		
		// Registry of UI element values by element ID
		private Dictionary<string, object> _uiElementValues = new Dictionary<string, object>();
		
		// Registry of UI element references by element ID
		private Dictionary<string, Component> _uiElementComponents = new Dictionary<string, Component>();
		/// <summary>Preview sprites for art-icon cells (destroy on replace / addon unload).</summary>
		readonly Dictionary<string, Sprite> _artIconPreviewSprites = new Dictionary<string, Sprite>();
		/// <summary>Art-icon faces bound to the live depth texture (Multi View Z depth view).</summary>
		readonly Dictionary<string, LiveDepthFace> _liveDepthFaces = new Dictionary<string, LiveDepthFace>();
		sealed class LiveDepthFace {
			public Image face;
			// Overlay child that draws the depth. An Image with a custom material cannot show live depth:
			// with no sprite its mainTexture is Graphic.s_WhiteTexture, and the Canvas batcher binds that
			// into _MainTex, which turns the square white. RawImage.texture is honoured, like the ControlNet thumb.
			public RawImage overlay;
			// Keeps the depth texture's own aspect inside the face. The face rect stretches with the panel width
			// (fullscreen, right panel show/hide), and the depth RT follows the viewport size, so a plain stretch distorts it.
			public AspectRatioFitter fit;
			public Material material;
			// Per-face lock owner (the overlay Component): depth locks are a set keyed by requestor, so a
			// shared owner would release the lock for every live face. A Component also shows up in the
			// editor-only CameraTexture_PermisionsVisualizer, which casts lockers to Component.
			public object lockOwner;
		}
		const string LiveDepthOverlayChild = "LiveDepth";
		// Same shader + keyword the ControlNet Depth thumb uses (ControlNetUnit_Thumb_UI).
		const string LiveDepthShaderName = "Unlit/UI_Tintable_R_or_RGBA";
		// Preview face colour from the Multi View Z art cell (#262626).
		static readonly Color LiveDepthNeutralFaceColor = new Color32(0x26, 0x26, 0x26, 0xFF);
		const string ArtIconFaceChild = "ArtPreview";
		const string ArtIconGlyphChild = "LineIcon";
		const string ArtIconLabelChild = "ArtLabel";
		const string GenericScrollViewName = "AddonScrollView";
		const string GenericScrollContentName = "AddonScrollContent";
		const string GenericScrollbarName = "AddonScrollbar";
		const float GenericScrollbarWidth = 10f;
		bool _genericScrollFillQueued;
		/// <summary>One in-flight text notify per field. A keystroke storm was starving map clicks.</summary>
		readonly Dictionary<string, Coroutine> _textNotifyDebounce = new Dictionary<string, Coroutine>();
		const float TextNotifyDebounceSeconds = 0.4f;

		/// <summary>
		/// Panels created before <see cref="CommandRibbon_UI"/> existed. Parked off-screen (never mid-viewport)
		/// until the ribbon can host them as proper tabs.
		/// </summary>
		sealed class ParkedPanel {
			public string addonId;
			public string title;
			public GameObject panel;
		}
		readonly List<ParkedPanel> _parkedForRibbon = new List<ParkedPanel>();
		bool _ribbonMigrateRunning;
		/// <summary>Completed 30s migrate passes while panels remain parked; capped to avoid infinite retry.</summary>
		int _ribbonMigrateRounds;
		const int kRibbonMigrateMaxRounds = 6;
		
		void Awake() {
			if (instance != null) { DestroyImmediate(gameObject); return; }
			instance = this;
			SpzUiThemeOps.ThemeChanged += ApplyThemeToAllAddonUi;
			// Stub hosts (ZBrush / Painter) light up only once their file-exchange bridge is installed.
			SpzGoHosts.BridgeInstalledProbe = SpzGoBridgeInstall.IsInstalled;
		}

		void Start() {
			// Legacy mid-screen AddonPanelsRoot (center anchors) must never stay visible.
			QuarantineLegacyMidScreenFallbackRoot();
			EnsureRibbonMigrateCoroutine();
			StartCoroutine(CoRestorePersistedThemeNextFrame());
		}

		System.Collections.IEnumerator CoRestorePersistedThemeNextFrame() {
			// Let other ThemeChanged subscribers finish Awake/Start first.
			yield return null;
			// Wait until add-on discovery has registered ids so Nomad enable gate is meaningful.
			for (int i = 0; i < 120; i++) {
				if (Addon_MGR.instance != null && Addon_MGR.instance.GetAddons().Count > 0)
					break;
				yield return null;
			}

			string themeId = UnityEngine.PlayerPrefs.GetString("SpzUiTheme.ActiveThemeId", "");
			bool discovered = Addon_MGR.instance != null && Addon_MGR.instance.GetAddons().Count > 0;
			if (discovered
			    && string.Equals(themeId, "nomad-inspired", System.StringComparison.Ordinal)
			    && !Addon_MGR.IsAddonEnabledStatic("NomadThemeSPZ")) {
				UnityEngine.Debug.Log(
					"[AddonUI_MGR] Theme restore skipped: NomadThemeSPZ disabled — clearing persisted Nomad for default SPZ.");
				SpzUiThemeOps.ResetTheme();
				SpzUiThemeOps.ClearPersistedTheme();
				yield break;
			}
			if (!SpzUiThemeOps.TryRestorePersistedTheme(out string detail)) {
				if (!string.IsNullOrEmpty(detail) && detail.IndexOf("no persisted", StringComparison.OrdinalIgnoreCase) < 0)
					UnityEngine.Debug.LogWarning($"[AddonUI_MGR] Theme restore skipped: {detail}");
				yield break;
			}
			UnityEngine.Debug.Log($"[AddonUI_MGR] Theme restore: {detail}");
			if (SpzUiThemeOps.ShouldRecolorBoundChrome
			    && Addon_MGR.IsAddonEnabledStatic("NomadThemeSPZ")) {
				ComposeNomadStripIconsNative();
			}
		}

		void OnDestroy() {
			SpzUiThemeOps.ThemeChanged -= ApplyThemeToAllAddonUi;
			foreach (var id in new List<string>(_liveDepthFaces.Keys))
				ReleaseLiveDepth(id);
			if (instance == this)
				instance = null;
		}

		/// <summary>
		/// Multi View Z live depth: the art-icon face shows the same R32 contrast depth texture the ControlNet
		/// Depth thumb shows, redrawn every frame by <see cref="LateUpdate"/>. No PNG, no camera switch.
		/// Holds the depth-render lock while on, like ControlNetUnit_Thumb_UI.
		/// </summary>
		public bool SetArtIconLiveDepth(string elementId, bool on) {
			if (string.IsNullOrEmpty(elementId))
				return false;
			if (!on) {
				ReleaseLiveDepth(elementId);
				return true;
			}
			if (!_uiElementComponents.TryGetValue(elementId, out var component) || component == null)
				return false;
			var faceT = component.transform.Find(ArtIconFaceChild);
			var face = faceT != null ? faceT.GetComponent<Image>() : null;
			if (face == null)
				return false;
			if (_liveDepthFaces.TryGetValue(elementId, out var existing) && existing.face == face && existing.overlay != null)
				return true;
			ReleaseLiveDepth(elementId);
			Shader shader = Shader.Find(LiveDepthShaderName);
			if (shader == null)
				return false;
			var mat = new Material(shader);
			TextureTools_SPZ.SetKeyword_Material(mat, "SHOW_R_CHANNEL_ONLY", true);
			TextureTools_SPZ.SetKeyword_Material(mat, "USING_TEXTURE_ARRAY", false);
			ReleaseArtIconSprite(elementId);
			// The sprite was just destroyed; clear the face's reference so it never draws a dead sprite.
			face.sprite = null;
			// The PNG path leaves the face white. With no sprite that white shows as a flash, so use the neutral preview tone.
			// Not snapshotted: the face's last colour is the PNG white, not the authored one, so restoring it would bring the flash back.
			face.color = LiveDepthNeutralFaceColor;
			// Keep the face Image as the plain background; the depth is drawn by a RawImage overlay that fills the face,
			// with an AspectRatioFitter inside it so the depth keeps its own proportions.
			var overlayGo = new GameObject(LiveDepthOverlayChild);
			overlayGo.transform.SetParent(faceT, false);
			var overlayRt = overlayGo.AddComponent<RectTransform>();
			overlayRt.anchorMin = Vector2.zero;
			overlayRt.anchorMax = Vector2.one;
			overlayRt.offsetMin = Vector2.zero;
			overlayRt.offsetMax = Vector2.zero;
			var overlay = overlayGo.AddComponent<RawImage>();
			overlay.material = mat;
			// Draw the live depth on the first frame instead of waiting for LateUpdate, so the switch has no gray gap.
			Texture depthNow = CurrentLiveDepthTexture();
			overlay.texture = depthNow;
			overlay.color = depthNow != null ? Color.white : Color.gray;
			overlay.raycastTarget = false;
			// Same pattern as ControlNetUnit_Thumb_UI: fit the depth texture inside the face at its own aspect.
			var fit = overlayGo.AddComponent<AspectRatioFitter>();
			fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
			fit.aspectRatio = DepthTextureAspect(depthNow);
			var skip = overlayGo.AddComponent<SpzUiThemeRoleTag>();
			skip.role = SpzUiThemeRole.Skip;
			var glyph = faceT.Find(ArtIconGlyphChild);
			if (glyph != null)
				glyph.gameObject.SetActive(false);
			var live = new LiveDepthFace { face = face, overlay = overlay, fit = fit, material = mat, lockOwner = overlay };
			UserCameras_Permissions.LockOrUnlock_ByType(CameraTexType.DepthUserCamera, live.lockOwner, isLock: true);
			_liveDepthFaces[elementId] = live;
			return true;
		}

		/// <summary>Change the caption under an art-icon cell (for example Camera layout vs Depth).</summary>
		public bool SetArtIconLabel(string elementId, string text) {
			if (string.IsNullOrEmpty(elementId))
				return false;
			if (!_uiElementComponents.TryGetValue(elementId, out var component) || component == null)
				return false;
			var caption = component.transform.Find(ArtIconLabelChild);
			var tmp = caption != null ? caption.GetComponent<TMPro.TextMeshProUGUI>() : null;
			if (tmp == null)
				return false;
			tmp.text = text ?? "";
			return true;
		}

		void ReleaseLiveDepth(string elementId) {
			if (string.IsNullOrEmpty(elementId) || !_liveDepthFaces.TryGetValue(elementId, out var live))
				return;
			_liveDepthFaces.Remove(elementId);
			UserCameras_Permissions.LockOrUnlock_ByType(CameraTexType.DepthUserCamera, live.lockOwner, isLock: false);
			// Released with no sprite: the next UI call sets the PNG (white), or the face keeps the neutral tone
			// on a failed PNG write. Restoring the earlier colour here would show a white square.
			if (live.face != null)
				live.face.color = LiveDepthNeutralFaceColor;
			if (live.overlay != null)
				DestroyOwned(live.overlay.gameObject);
			if (live.material != null)
				DestroyOwned(live.material);
		}

		static Texture CurrentLiveDepthTexture() {
			var cams = UserCameras_MGR.instance != null ? UserCameras_MGR.instance.camTextures : null;
			return cams != null ? cams._SD_depthCam_RT_R32_contrast : null;
		}

		static float DepthTextureAspect(Texture depth) {
			if (depth == null || depth.height <= 0)
				return 1f;
			return depth.width / (float)depth.height;
		}

		void LateUpdate() {
			if (_liveDepthFaces.Count == 0)
				return;
			Texture depth = CurrentLiveDepthTexture();
			float aspect = DepthTextureAspect(depth);
			foreach (var live in _liveDepthFaces.Values) {
				if (live.overlay == null)
					continue;
				live.overlay.texture = depth;
				live.overlay.color = depth != null ? Color.white : Color.gray;
				// The depth RT resizes with the viewport (fullscreen, panel show/hide); keep its aspect in the face.
				if (live.fit != null && !Mathf.Approximately(live.fit.aspectRatio, aspect))
					live.fit.aspectRatio = aspect;
			}
		}

		void ApplyThemeToAllAddonUi() {
			var themed = new HashSet<GameObject>();
			void ThemeRoot(GameObject go) {
				if (go == null || themed.Contains(go))
					return;
				themed.Add(go);
				SpzUiThemeOps.ApplyToAddonUiRoot(go);
			}

			foreach (var elements in _addonUIElements.Values) {
				if (elements == null)
					continue;
				foreach (var element in elements) {
					if (element == null)
						continue;
					// Panel roots cover child widgets via GetComponentsInChildren.
					if (element.name.StartsWith("AddonPanel_", StringComparison.Ordinal)) {
						ThemeRoot(element);
						continue;
					}
					// Orphans reparented outside AddonPanel_* kept Nomad SolidSquare after leave.
					if (!IsUnderAddonPanelRoot(element.transform))
						ThemeRoot(element);
				}
			}
			// Parked / legacy mid-screen panels are not always in _addonUIElements.
			for (int i = 0; i < _parkedForRibbon.Count; i++) {
				ParkedPanel parked = _parkedForRibbon[i];
				if (parked != null && parked.panel != null)
					ThemeRoot(parked.panel);
			}
		}

		static bool IsUnderAddonPanelRoot(Transform t) {
			while (t != null) {
				string n = t.name ?? "";
				if (n.StartsWith("AddonPanel_", StringComparison.Ordinal))
					return true;
				t = t.parent;
			}
			return false;
		}
		
		/// <summary>
		/// Creates add-on UI under the ribbon tab shell for <paramref name="addonId"/> (see <see cref="AddonRibbonIntegration"/>).
		/// The shell shares the same stacked body rect as Art/ControlNet/Paint; widgets are parented as children of that shell.
		/// </summary>
		public string CreatePanel(string addonId, string title) {
			UnityEngine.Debug.Log($"[AddonUI_MGR] CreatePanel requested for addon: {addonId}, title: {title}");
			if (string.Equals(addonId, Addon_MGR.RibbonOnlyFullscreenAddonId, StringComparison.Ordinal)) {
				UnityEngine.Debug.Log("[AddonUI_MGR] Skipping command-ribbon tab/panel for RibbonOnlyFullscreen (viewport Gen Art strip only; enable in Add-on Manager).");
				return null;
			}
			// Hard gate: disabled add-ons must not create ribbon tabs (blocks stale Python register / prefs restore).
			if (!Addon_MGR.IsAddonEnabledStatic(addonId)) {
				UnityEngine.Debug.LogWarning(
					$"[AddonUI_MGR] Refusing CreatePanel for disabled add-on '{addonId}'. Enable it in Add-on Manager.");
				return null;
			}
			RectTransform parentForThisAddon = null;
			var commandRibbon = AddonRibbonIntegration.ResolveCommandRibbon();
			if (CommandRibbon_UI.instance == null && commandRibbon != null)
				UnityEngine.Debug.Log("[AddonUI_MGR] CommandRibbon_UI.instance was null; resolved ribbon via FindObjectOfType(including inactive).");
			bool forceParkHiddenRibbon = !Addon_MGR.ShouldShowInCommandRibbonStatic(addonId);
			bool ribbonResolved = commandRibbon != null && !forceParkHiddenRibbon;
			if (forceParkHiddenRibbon && commandRibbon != null) {
				// Prefer a single parking host — drop any leftover ribbon tab/shell without destroying panel content.
				commandRibbon.RemoveAddonPanelPreservingContent(addonId);
			}
			if (ribbonResolved) {
				parentForThisAddon = commandRibbon.GetOrCreatePanelForAddon(addonId, title);
				if (parentForThisAddon != null)
					UnityEngine.Debug.Log($"[AddonUI_MGR] Got ribbon panel parent for: {title}");
				else
					UnityEngine.Debug.LogWarning($"[AddonUI_MGR] GetOrCreatePanelForAddon returned null for: {addonId}. Parking until ribbon shell is ready.");
			} else if (forceParkHiddenRibbon) {
				UnityEngine.Debug.Log($"[AddonUI_MGR] Host pref hide ribbon for '{addonId}' — parking panel (add-on stays active).");
			} else {
				UnityEngine.Debug.LogWarning("[AddonUI_MGR] CommandRibbon_UI not found yet. Parking panel off-screen until ribbon is ready (will not overlay the viewport).");
			}
			// Temporary parking — ribbon missing OR ribbon present but shell not creatable yet OR host ribbon pref off.
			bool parkedPendingRibbon = parentForThisAddon == null;
			if (parkedPendingRibbon)
				parentForThisAddon = EnsureHiddenAddonPanelsParking();
			if (parentForThisAddon == null) {
				UnityEngine.Debug.LogError("[AddonUI_MGR] No parent found for add-on panels (ribbon and parking failed). Returning null.");
				return null;
			}
			// Live shell: adopt parked AddonPanel_* before creating a duplicate (Purge would Destroy widgets).
			if (!parkedPendingRibbon) {
				GameObject adopted = TryAdoptParkedPanelForCreate(addonId, title, parentForThisAddon);
				if (adopted != null)
					return adopted.GetInstanceID().ToString();
			}
			// Reuse an existing AddonPanel_* under the resolved parent (ribbon shell OR parking).
			// Must run when ribbon is missing too, or repeated CreatePanel stacks duplicate parked panels.
			string expectedPanelName = $"AddonPanel_{addonId}_{title}";
			for (int ch = 0; ch < parentForThisAddon.childCount; ch++) {
				var t = parentForThisAddon.GetChild(ch);
				if (t == null) {
					continue;
				}
				if (!IsExactAddonPanelChild(t.name, addonId, title, expectedPanelName))
					continue;
				var go = t.gameObject;
				if (!_addonUIElements.ContainsKey(addonId)) {
					_addonUIElements[addonId] = new List<GameObject>();
				}
				if (!_addonUIElements[addonId].Contains(go)) {
					_addonUIElements[addonId].Add(go);
				}
				if (Addon_MGR.instance != null) {
					Addon_MGR.instance?.RegisterAddonUI(addonId, go);
				}
				// Reload / second create_panel: clear widgets so add_button does not stack duplicates.
				RecycleAddonPanelForPythonRebuild(go, title);
				EnsureAddonPanelScrollForCreate(addonId, go);
				SpzUiThemeOps.ApplyToAddonUiRoot(go);
				if (!parkedPendingRibbon) {
					PurgeParkedForAddon(addonId, go);
					ClearAddonShellWaitingPlaceholder(parentForThisAddon);
				} else {
					EnsureParkedEntry(addonId, title, go);
				}
				UnityEngine.Debug.Log($"[AddonUI_MGR] Reusing existing panel for {addonId} under {parentForThisAddon.name} (parked={parkedPendingRibbon})");
				return go.GetInstanceID().ToString();
			}
			UnityEngine.Debug.Log($"[AddonUI_MGR] Creating panel content under: {parentForThisAddon.name}");

			// Create panel GameObject
			GameObject panelObj;
			if (_panelPrefab != null) {
				panelObj = Instantiate(_panelPrefab, parentForThisAddon);
				// Prefab instances keep the prefab asset name; theme apply and reuse both key off AddonPanel_*.
				panelObj.name = $"AddonPanel_{addonId}_{title}";
			} else {
				// Create basic panel if no prefab
				panelObj = new GameObject($"AddonPanel_{addonId}_{title}");
				panelObj.transform.SetParent(parentForThisAddon, false);
				
				var rectTransform = panelObj.AddComponent<RectTransform>();
				rectTransform.anchorMin = new Vector2(0, 0);
				rectTransform.anchorMax = new Vector2(1, 1);
				rectTransform.sizeDelta = Vector2.zero;
				
				var image = panelObj.AddComponent<Image>();
				image.color = new Color(0.2f, 0.2f, 0.2f, 0.8f);
				
				var verticalLayout = panelObj.AddComponent<VerticalLayoutGroup>();
				int pad = Mathf.RoundToInt(ProjectUiScale.Space(1)); // 8px grid
				verticalLayout.spacing = ProjectUiScale.Space(1);
				verticalLayout.padding = new RectOffset(pad, pad, pad, pad); // left, right, top, bottom
				verticalLayout.childControlHeight = false;
				verticalLayout.childControlWidth = true;
				verticalLayout.childForceExpandHeight = false;
				verticalLayout.childForceExpandWidth = true;
			}

			// Shell LayoutElement so Nomad panel_width applies here — not to every AddButton face.
			var shellLe = panelObj.GetComponent<LayoutElement>();
			if (shellLe == null)
				shellLe = panelObj.AddComponent<LayoutElement>();
			if (!string.Equals(addonId, StableProjectorzGoAddonId, StringComparison.Ordinal))
				SpzUiThemeOps.ApplyPanelWidth(shellLe);
			shellLe.flexibleWidth = 1f;
			var titleText = panelObj.GetComponentInChildren<TextMeshProUGUI>();
			if (titleText == null) {
				// Try to find or create title
				var titleObj = new GameObject("Title");
				titleObj.transform.SetParent(panelObj.transform, false);
				var titleLe = titleObj.AddComponent<LayoutElement>();
				titleLe.preferredHeight = ProjectUiScale.Space(3); // 24
				titleLe.minHeight = ProjectUiScale.Space(2);
				titleLe.flexibleWidth = 1f;
				titleText = titleObj.AddComponent<TextMeshProUGUI>();
				titleText.text = title;
				titleText.fontSize = 18;
				titleText.overflowMode = TextOverflowModes.Ellipsis;
				ApplyRuntimeTmpFont(titleText);
			} else {
				titleText.text = title;
				if (titleText.GetComponent<LayoutElement>() == null) {
					var titleLe = titleText.gameObject.AddComponent<LayoutElement>();
					titleLe.preferredHeight = ProjectUiScale.Space(3);
					titleLe.minHeight = ProjectUiScale.Space(2);
					titleLe.flexibleWidth = 1f;
				}
			}
			
			// Register with add-on
			if (!_addonUIElements.ContainsKey(addonId)) {
				_addonUIElements[addonId] = new List<GameObject>();
			}
			_addonUIElements[addonId].Add(panelObj);
			
			// Register with Addon_MGR
			if (Addon_MGR.instance != null) {
				Addon_MGR.instance?.RegisterAddonUI(addonId, panelObj);
			}
			EnsureAddonPanelScrollForCreate(addonId, panelObj);
			SpzUiThemeOps.ApplyToAddonUiRoot(panelObj);

			if (parkedPendingRibbon) {
				_parkedForRibbon.Add(new ParkedPanel {
					addonId = addonId,
					title = title,
					panel = panelObj,
				});
				// Only retry migrate when a ribbon tab is expected; host-hidden stays parked until pref flips.
				if (Addon_MGR.ShouldShowInCommandRibbonStatic(addonId)) {
					_ribbonMigrateRounds = 0;
					EnsureRibbonMigrateCoroutine();
				}
			} else {
				// Live under ribbon — purge any earlier parked duplicates for this addon.
				PurgeParkedForAddon(addonId, panelObj);
				ClearAddonShellWaitingPlaceholder(parentForThisAddon);
			}
			
			// Return panel ID (use GameObject instance ID)
			return panelObj.GetInstanceID().ToString();
		}

		/// <summary>
		/// When CreatePanel targets a live ribbon shell but widgets already live under parking,
		/// reparent that panel (keep instance IDs / children) instead of creating a duplicate and Purge-Destroying it.
		/// </summary>
		GameObject TryAdoptParkedPanelForCreate(string addonId, string title, RectTransform shell) {
			if (shell == null || string.IsNullOrEmpty(addonId)) return null;
			string expectedPanelName = $"AddonPanel_{addonId}_{title}";
			GameObject best = null;
			int bestIx = -1;
			for (int i = 0; i < _parkedForRibbon.Count; i++) {
				ParkedPanel parked = _parkedForRibbon[i];
				if (parked == null || parked.panel == null) continue;
				if (!string.Equals(parked.addonId, addonId, StringComparison.Ordinal)) continue;
				string cn = parked.panel.name ?? "";
				if (IsExactAddonPanelChild(cn, addonId, title, expectedPanelName)
				    || IsAddonPanelOwnedBy(cn, addonId)) {
					best = parked.panel;
					bestIx = i;
					if (IsExactAddonPanelChild(cn, addonId, title, expectedPanelName))
						break;
				}
			}
			if (best == null || bestIx < 0) return null;
			best.transform.SetParent(shell, false);
			var rt = best.transform as RectTransform;
			if (rt != null) {
				rt.anchorMin = Vector2.zero;
				rt.anchorMax = Vector2.one;
				rt.sizeDelta = Vector2.zero;
				rt.anchoredPosition = Vector2.zero;
			}
			_parkedForRibbon.RemoveAt(bestIx);
			if (!_addonUIElements.ContainsKey(addonId))
				_addonUIElements[addonId] = new List<GameObject>();
			if (!_addonUIElements[addonId].Contains(best))
				_addonUIElements[addonId].Add(best);
			if (Addon_MGR.instance != null)
				Addon_MGR.instance?.RegisterAddonUI(addonId, best);
			// Same rebuild as in-shell reuse: keep-alive must not preserve croissant Subject / LoRA widgets.
			RecycleAddonPanelForPythonRebuild(best, title);
			EnsureAddonPanelScrollForCreate(addonId, best);
			SpzUiThemeOps.ApplyToAddonUiRoot(best);
			ClearAddonShellWaitingPlaceholder(shell);
			PurgeParkedForAddon(addonId, best);
			UnityEngine.Debug.Log($"[AddonUI_MGR] Adopted parked panel '{best.name}' into shell {shell.name} (create_panel keep-alive)");
			return best;
		}

		/// <summary>
		/// Removes parking-lot entries for <paramref name="addonId"/>. Destroys parked GOs that are not
		/// <paramref name="keepAlive"/> so a later migrate cannot stack a second panel under the ribbon.
		/// </summary>
		void PurgeParkedForAddon(string addonId, GameObject keepAlive) {
			if (string.IsNullOrEmpty(addonId)) return;
			for (int i = _parkedForRibbon.Count - 1; i >= 0; i--) {
				ParkedPanel parked = _parkedForRibbon[i];
				if (parked == null || parked.panel == null) {
					_parkedForRibbon.RemoveAt(i);
					continue;
				}
				if (!string.Equals(parked.addonId, addonId, StringComparison.Ordinal))
					continue;
				if (keepAlive != null && parked.panel == keepAlive) {
					_parkedForRibbon.RemoveAt(i);
					continue;
				}
				UnityEngine.Debug.Log($"[AddonUI_MGR] Purging parked duplicate for {addonId}: {parked.panel.name}");
				UnityEngine.Object.Destroy(parked.panel);
				_parkedForRibbon.RemoveAt(i);
			}
		}

		/// <summary>Ensures <paramref name="panel"/> is tracked for ribbon migrate (idempotent).</summary>
		void EnsureParkedEntry(string addonId, string title, GameObject panel) {
			if (panel == null || string.IsNullOrEmpty(addonId)) return;
			for (int p = 0; p < _parkedForRibbon.Count; p++) {
				if (_parkedForRibbon[p] != null && _parkedForRibbon[p].panel == panel)
					return;
			}
			_parkedForRibbon.Add(new ParkedPanel {
				addonId = addonId,
				title = title,
				panel = panel,
			});
			if (!Addon_MGR.ShouldShowInCommandRibbonStatic(addonId))
				return;
			_ribbonMigrateRounds = 0;
			EnsureRibbonMigrateCoroutine();
		}

		/// <summary>
		/// Reparents salvaged AddonPanel_* content into off-screen parking after a failed ribbon shell recreate.
		/// Keeps GameObject instance IDs alive for AddonUI_MGR / Python.
		/// </summary>
		public void ReparkSalvagedAddonContent(string addonId, string title, List<Transform> content) {
			if (content == null || content.Count == 0) return;
			var parking = EnsureHiddenAddonPanelsParking();
			if (parking == null) {
				UnityEngine.Debug.LogError("[AddonUI_MGR] ReparkSalvagedAddonContent: parking unavailable; leaving salvaged roots unparented.");
				return;
			}
			for (int i = 0; i < content.Count; i++) {
				Transform child = content[i];
				if (child == null) continue;
				child.SetParent(parking, false);
				var rt = child as RectTransform;
				if (rt != null) {
					rt.anchorMin = Vector2.zero;
					rt.anchorMax = Vector2.one;
					rt.sizeDelta = Vector2.zero;
					rt.anchoredPosition = Vector2.zero;
				}
				string id = addonId;
				string panelTitle = title;
				if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(panelTitle))
					TryParseAddonPanelName(child.name, out id, out panelTitle);
				EnsureParkedEntry(id ?? addonId, panelTitle ?? title ?? child.name, child.gameObject);
			}
			UnityEngine.Debug.Log($"[AddonUI_MGR] Reparked {content.Count} salvaged panel(s) for {addonId} after failed ribbon recreate.");
		}

		/// <summary>
		/// Hidden off-screen parking for panels created before the command ribbon exists.
		/// Must never use center anchors (legacy AddonPanelsRoot put add-on panels mid-viewport).
		/// </summary>
		RectTransform EnsureHiddenAddonPanelsParking() {
			if (_addonPanelsParent != null
			    && _addonPanelsParent
			    && string.Equals(_addonPanelsParent.name, "AddonPanelsParking", StringComparison.Ordinal)) {
				_addonPanelsParent.gameObject.SetActive(false);
				return _addonPanelsParent;
			}
			var existing = GameObject.Find("AddonPanelsParking");
			if (existing != null) {
				var rt = existing.transform as RectTransform;
				if (rt != null) {
					// Legacy parking used center anchors and painted mid-viewport when briefly active.
					rt.anchorMin = new Vector2(0f, 0f);
					rt.anchorMax = new Vector2(0f, 0f);
					rt.pivot = new Vector2(0f, 0f);
					rt.sizeDelta = new Vector2(320f, 800f);
					rt.anchoredPosition = new Vector2(-4000f, -4000f);
					existing.SetActive(false);
					var ray = existing.GetComponentInParent<GraphicRaycaster>();
					if (ray != null && existing.transform.parent != null
					    && string.Equals(existing.transform.parent.name, "AddonPanelsParking_Canvas", StringComparison.Ordinal))
						ray.enabled = false;
					_addonPanelsParent = rt;
					return rt;
				}
			}
			Transform canvasParent = null;
			var rightPanel = GameObject.Find("UI_Global_Right_Panel");
			if (rightPanel != null) {
				var canvas = rightPanel.GetComponentInChildren<Canvas>();
				if (canvas != null) canvasParent = canvas.transform;
			}
			if (canvasParent == null) {
				var canvas = UnityEngine.Object.FindObjectOfType<Canvas>();
				if (canvas != null) canvasParent = canvas.transform;
			}
			if (canvasParent == null) {
				var canvasObj = new GameObject("AddonPanelsParking_Canvas");
				canvasObj.layer = 5;
				var c = canvasObj.AddComponent<Canvas>();
				c.renderMode = RenderMode.ScreenSpaceOverlay;
				c.sortingOrder = -100; // behind app chrome while parking
				canvasObj.AddComponent<CanvasScaler>();
				// No GraphicRaycaster — parking must never steal viewport / ribbon hits.
				canvasParent = canvasObj.transform;
			}
			var root = new GameObject("AddonPanelsParking");
			root.transform.SetParent(canvasParent, false);
			var parking = root.AddComponent<RectTransform>();
			// Park far off-screen; keep inactive so children cannot raycast or paint the viewport.
			parking.anchorMin = new Vector2(0f, 0f);
			parking.anchorMax = new Vector2(0f, 0f);
			parking.pivot = new Vector2(0f, 0f);
			parking.sizeDelta = new Vector2(320f, 800f);
			parking.anchoredPosition = new Vector2(-4000f, -4000f);
			root.SetActive(false);
			_addonPanelsParent = parking;
			return parking;
		}

		void QuarantineLegacyMidScreenFallbackRoot() {
			var legacy = GameObject.Find("AddonPanelsRoot");
			if (legacy == null) return;
			UnityEngine.Debug.LogWarning("[AddonUI_MGR] Quarantining legacy mid-screen AddonPanelsRoot (add-on overlay).");
			var parking = EnsureHiddenAddonPanelsParking();
			for (int i = legacy.transform.childCount - 1; i >= 0; i--) {
				var child = legacy.transform.GetChild(i);
				if (child == null) continue;
				if (!TryParseAddonPanelName(child.name, out string addonId, out string title)) {
					child.SetParent(parking, false);
					continue;
				}
				child.SetParent(parking, false);
				bool already = false;
				for (int p = 0; p < _parkedForRibbon.Count; p++) {
					if (_parkedForRibbon[p].panel == child.gameObject) { already = true; break; }
				}
				if (!already) {
					if (!Addon_MGR.IsAddonEnabledStatic(addonId)) {
						UnityEngine.Debug.Log(
							$"[AddonUI_MGR] Discarding legacy panel for disabled add-on '{addonId}' (no park/migrate).");
						Destroy(child.gameObject);
						continue;
					}
					_parkedForRibbon.Add(new ParkedPanel {
						addonId = addonId,
						title = title,
						panel = child.gameObject,
					});
					if (!_addonUIElements.ContainsKey(addonId))
						_addonUIElements[addonId] = new List<GameObject>();
					if (!_addonUIElements[addonId].Contains(child.gameObject))
						_addonUIElements[addonId].Add(child.gameObject);
					_ribbonMigrateRounds = 0;
				}
			}
			legacy.SetActive(false);
			Destroy(legacy);
		}

		/// <summary>
		/// Parses <c>AddonPanel_{addonId}_{title}</c>. Uses longest known addon-id prefix so ids that
		/// contain underscores (e.g. <c>My_Cool_Addon</c>) are not truncated at the first underscore.
		/// </summary>
		bool TryParseAddonPanelName(string goName, out string addonId, out string title) {
			addonId = null;
			title = null;
			const string prefix = "AddonPanel_";
			if (string.IsNullOrEmpty(goName) || !goName.StartsWith(prefix, StringComparison.Ordinal))
				return false;
			string rest = goName.Substring(prefix.Length);
			string bestId = null;
			void Consider(string id) {
				if (string.IsNullOrEmpty(id) || rest.Length <= id.Length) return;
				if (!rest.StartsWith(id, StringComparison.Ordinal)) return;
				if (rest[id.Length] != '_') return;
				if (bestId == null || id.Length > bestId.Length)
					bestId = id;
			}
			if (Addon_MGR.instance != null) {
				var registered = Addon_MGR.instance.GetAddons();
				if (registered != null) {
					foreach (var id in registered.Keys)
						Consider(id);
				}
			}
			foreach (var id in _addonUIElements.Keys)
				Consider(id);
			for (int p = 0; p < _parkedForRibbon.Count; p++) {
				if (_parkedForRibbon[p] != null)
					Consider(_parkedForRibbon[p].addonId);
			}
			if (bestId != null) {
				addonId = bestId;
				title = rest.Substring(bestId.Length + 1);
				return !string.IsNullOrEmpty(addonId) && !string.IsNullOrEmpty(title);
			}
			// Fallback for unknown addons: first underscore (legacy ids without underscores).
			int sep = rest.IndexOf('_');
			if (sep <= 0 || sep >= rest.Length - 1)
				return false;
			addonId = rest.Substring(0, sep);
			title = rest.Substring(sep + 1);
			return !string.IsNullOrEmpty(addonId);
		}

		void EnsureRibbonMigrateCoroutine() {
			if (_ribbonMigrateRunning || !isActiveAndEnabled)
				return;
			if (_ribbonMigrateRounds >= kRibbonMigrateMaxRounds) {
				// Late ribbon after give-up: allow another migrate cycle when shell exists and panels await show.
				if (AddonRibbonIntegration.ResolveCommandRibbon() == null || CountParkedAwaitingRibbonShow() == 0)
					return;
				UnityEngine.Debug.Log(
					"[AddonUI_MGR] Ribbon became available after migrate give-up — resetting round counter.");
				_ribbonMigrateRounds = 0;
			}
			_ribbonMigrateRunning = true;
			StartCoroutine(MigrateParkedPanelsToRibbon_crtn());
		}

		IEnumerator MigrateParkedPanelsToRibbon_crtn() {
			const float maxWait = 30f;
			float elapsed = 0f;
			try {
				while (elapsed < maxWait) {
					QuarantineLegacyMidScreenFallbackRoot();
					TryMigrateParkedPanelsNow();
					if (CountParkedAwaitingRibbonShow() == 0)
						yield break;
					elapsed += 0.25f;
					yield return new WaitForSeconds(0.25f);
				}
				int pending = CountParkedAwaitingRibbonShow();
				if (pending > 0)
					UnityEngine.Debug.LogWarning($"[AddonUI_MGR] {pending} add-on panel(s) still parked after {maxWait}s (ribbon shell not ready).");
			}
			finally {
				_ribbonMigrateRunning = false;
				if (CountParkedAwaitingRibbonShow() == 0) {
					_ribbonMigrateRounds = 0;
				} else {
					_ribbonMigrateRounds++;
					if (_ribbonMigrateRounds < kRibbonMigrateMaxRounds && isActiveAndEnabled) {
						// Back off between passes so we do not spin forever at 0.25s.
						float backoff = Mathf.Min(8f, 0.5f * _ribbonMigrateRounds);
						StartCoroutine(RestartRibbonMigrateAfterBackoff_crtn(backoff));
					} else if (CountParkedAwaitingRibbonShow() > 0) {
						UnityEngine.Debug.LogWarning(
							$"[AddonUI_MGR] Giving up ribbon migrate after {kRibbonMigrateMaxRounds} passes; {CountParkedAwaitingRibbonShow()} panel(s) remain parked.");
					}
				}
			}
		}

		IEnumerator RestartRibbonMigrateAfterBackoff_crtn(float delaySeconds) {
			if (delaySeconds > 0f)
				yield return new WaitForSeconds(delaySeconds);
			if (CountParkedAwaitingRibbonShow() > 0 && isActiveAndEnabled && !_ribbonMigrateRunning)
				EnsureRibbonMigrateCoroutine();
		}

		/// <summary>Parked panels that should move onto the ribbon when the shell is ready (excludes host ribbon-hidden).</summary>
		public int CountParkedAwaitingRibbonShow() {
			int n = 0;
			for (int i = 0; i < _parkedForRibbon.Count; i++) {
				ParkedPanel parked = _parkedForRibbon[i];
				if (parked == null || parked.panel == null)
					continue;
				if (!Addon_MGR.IsAddonEnabledStatic(parked.addonId))
					continue;
				if (!Addon_MGR.ShouldShowInCommandRibbonStatic(parked.addonId))
					continue;
				n++;
			}
			return n;
		}

		/// <summary>Re-run park→ribbon migrate (e.g. after host pref Show in Command Ribbon turns on).</summary>
		public void RequestMigrateParkedPanelsNow() {
			TryMigrateParkedPanelsNow();
			if (CountParkedAwaitingRibbonShow() == 0)
				return;
			// Pref flip / late ribbon must not be blocked by a prior give-up counter.
			_ribbonMigrateRounds = 0;
			EnsureRibbonMigrateCoroutine();
		}

		/// <summary>
		/// True when the panel lives under the off-screen parking host (ribbon missing or Show-in-Ribbon off).
		/// Python create_panel success must not be read as "visible tab".
		/// </summary>
		public bool IsPanelParkedOffRibbon(string panelId) {
			GameObject go = FindUIElement(panelId);
			if (go == null) return false;
			for (int i = 0; i < _parkedForRibbon.Count; i++) {
				var p = _parkedForRibbon[i];
				if (p != null && p.panel == go)
					return true;
			}
			Transform t = go.transform;
			while (t != null) {
				if (string.Equals(t.name, "AddonPanelsParking", StringComparison.Ordinal)
				    || string.Equals(t.name, "HiddenAddonPanelsParking", StringComparison.Ordinal))
					return true;
				t = t.parent;
			}
			return false;
		}

		void TryMigrateParkedPanelsNow() {
			var ribbon = AddonRibbonIntegration.ResolveCommandRibbon();
			if (ribbon == null) return;
			for (int i = _parkedForRibbon.Count - 1; i >= 0; i--) {
				ParkedPanel parked = _parkedForRibbon[i];
				if (parked == null || parked.panel == null) {
					_parkedForRibbon.RemoveAt(i);
					continue;
				}
				// SoftLoad/HTTP unload parks content for Python get_value during unregister while isEnabled
				// is already false. Do not Destroy here — DestroyAddonUI / Unload finishes tear-down.
				// Leaving parked also avoids OpenPanel migrate deleting panels mid-unload.
				if (!Addon_MGR.IsAddonEnabledStatic(parked.addonId))
					continue;
				if (!Addon_MGR.ShouldShowInCommandRibbonStatic(parked.addonId)) {
					// Host pref: keep under parking; leave on migrate list until ribbon is shown again.
					continue;
				}
				RectTransform shell = ribbon.GetOrCreatePanelForAddon(parked.addonId, parked.title);
				if (shell == null) {
					UnityEngine.Debug.LogWarning($"[AddonUI_MGR] Ribbon shell still null for parked {parked.addonId}; will retry.");
					continue;
				}
				parked.panel.transform.SetParent(shell, false);
				var rt = parked.panel.transform as RectTransform;
				if (rt != null) {
					rt.anchorMin = Vector2.zero;
					rt.anchorMax = Vector2.one;
					rt.sizeDelta = Vector2.zero;
					rt.anchoredPosition = Vector2.zero;
				}
				EnsureAddonPanelScrollForCreate(parked.addonId, parked.panel);
				SpzUiThemeOps.ApplyToAddonUiRoot(parked.panel);
				ClearAddonShellWaitingPlaceholder(shell);
				UnityEngine.Debug.Log($"[AddonUI_MGR] Migrated parked panel '{parked.panel.name}' onto ribbon shell {shell.name}");
				_parkedForRibbon.RemoveAt(i);
			}
		}

		/// <summary>Removes the temporary “loading…” label CommandRibbon shows before Python create_panel.</summary>
		static void ClearAddonShellWaitingPlaceholder(Transform shell) {
			if (shell == null) return;
			Transform ph = shell.Find("AddonShell_WaitingPlaceholder");
			if (ph != null)
				UnityEngine.Object.Destroy(ph.gameObject);
		}
		
		/// <summary>
		/// When Python HTTP never runs create_panel, seed a minimal in-process panel for known add-ons so the ribbon tab is not blank.
		/// </summary>
		/// <param name="force">True from MarkAddonLoadFailed — seed even while the launcher PID is still alive.</param>
		public void EnsureNativeFallbackUiWhenPythonMissing(string addonId, bool force = false) {
			if (string.IsNullOrEmpty(addonId) || !Addon_MGR.IsAddonEnabledStatic(addonId))
				return;
			// SPZ GO multi-host shell integrity is not an HTTP-down fallback: a half-built panel that only
			// got Blender must still gain ZBrush/Painter while Python :5557 is healthy (tab activate path).
			if (string.Equals(addonId, StableProjectorzGoAddonId, StringComparison.Ordinal)) {
				EnsureSpzGoHostSectionsComplete();
				if (!force && !Addon_MGR.ShouldSeedNativeAddonFallbackStatic())
					return;
				EnsureNativeSpzGoPanel();
				return;
			}
			if (!force && !Addon_MGR.ShouldSeedNativeAddonFallbackStatic())
				return;
			if (string.Equals(addonId, NomadThemeAddonId, StringComparison.Ordinal)) {
				EnsureNativeNomadThemePanel();
			}
		}

		/// <summary>
		/// Ensures every registered DCC has a <c>HostSection_*</c> under the live SPZ GO panel. Safe to call
		/// when HTTP is up — does not invent a panel, only completes missing hosts (R6 / connectivity).
		/// </summary>
		public void EnsureSpzGoHostSectionsComplete() {
			if (!TryGetLiveAddonPanel(StableProjectorzGoAddonId, out GameObject panel) || panel == null)
				return;
			string panelId = panel.GetInstanceID().ToString();
			if (!_addonUIElements.ContainsKey(StableProjectorzGoAddonId))
				_addonUIElements[StableProjectorzGoAddonId] = new List<GameObject>();
			if (!_addonUIElements[StableProjectorzGoAddonId].Contains(panel))
				_addonUIElements[StableProjectorzGoAddonId].Add(panel);
			EnsureNativeSpzGoMissingWidgets(panelId, panel);
			RefreshSpzGoPanelLayoutWhenShown();
		}

		void EnsureNativeSpzGoPanel() {
			// A panel carrying only some host sections is not parity — complete it rather than bail.
			if (TryGetLiveAddonPanel(StableProjectorzGoAddonId, out GameObject existingPanel) && existingPanel != null) {
				string existingId = existingPanel.GetInstanceID().ToString();
				if (!_addonUIElements.ContainsKey(StableProjectorzGoAddonId))
					_addonUIElements[StableProjectorzGoAddonId] = new List<GameObject>();
				if (!_addonUIElements[StableProjectorzGoAddonId].Contains(existingPanel))
					_addonUIElements[StableProjectorzGoAddonId].Add(existingPanel);
				EnsureNativeSpzGoMissingWidgets(existingId, existingPanel);
				return;
			}

			string panelId = CreatePanel(StableProjectorzGoAddonId, "SPZ GO");
			if (string.IsNullOrEmpty(panelId)) {
				UnityEngine.Debug.LogWarning("[AddonUI_MGR] Native SPZ GO fallback: CreatePanel failed.");
				return;
			}
			UnityEngine.Debug.Log("[AddonUI_MGR] Seeding native SPZ GO panel (Python create_panel missing / HTTP :5557 down).");
			EnsureNativeSpzGoMissingWidgets(panelId, FindUIElement(panelId));
		}

		/// <summary>
		/// Brings a SPZ GO panel up to the multi-host shell: one section per registered DCC. Python and
		/// this fallback both land here (via <see cref="AddHostSection"/>), so the two cannot drift.
		/// </summary>
		void EnsureNativeSpzGoMissingWidgets(string panelId, GameObject panel) {
			if (panel == null || string.IsNullOrEmpty(panelId)) return;
			RetireFlatSpzGoLayout(panel);
			EnsureSpzGoPanelScroll(panel);
			foreach (var host in SpzGoHosts.All) {
				if (!PanelHasNamedControlPrefix(panel, SpzGoHostSection.SectionName(host.Id)))
					AddHostSection(StableProjectorzGoAddonId, panelId, host.Id);
			}
			EnsureSpzGoPanelScroll(panel);
			ExpandAddonPanelToFillShell(panel);
			SizeSpzGoScrollToFillPanel(panel);
		}

		/// <summary>
		/// Panels outlive a session, so one seeded before host sections existed still carries the old flat
		/// stack of paths, axis dropdowns and action buttons. Left in place the user would see both
		/// surfaces at once, and the loose Import/Export buttons would still transfer without a mode.
		/// Always strip panel-root flat rows — even after HostSection_* exists — so a half-upgraded panel
		/// does not keep stacking the old Dropdown_/TextInput_/Button_ on top of the new sections.
		/// </summary>
		void RetireFlatSpzGoLayout(GameObject panel) {
			if (panel == null) return;
			RemovePanelRootNamedControls(StableProjectorzGoAddonId, panel, "Toggle_" + ExportAxisSettings.FlipXLabel);
			RemovePanelRootNamedControls(StableProjectorzGoAddonId, panel, "Toggle_" + ExportAxisSettings.FlipYLabel);
			RemovePanelRootNamedControls(StableProjectorzGoAddonId, panel, "Toggle_" + ExportAxisSettings.FlipZLabel);
			RemovePanelRootNamedControls(StableProjectorzGoAddonId, panel, "Dropdown_");
			RemovePanelRootNamedControls(StableProjectorzGoAddonId, panel, "TextInput_");
			RemovePanelRootNamedControls(StableProjectorzGoAddonId, panel, "Button_");
		}

		/// <summary>
		/// Like <see cref="RemoveNamedControls"/> but only destroys direct children of the panel. Host
		/// sections nest their own Dropdown_/TextInput_/Button_ under HostSection_*; walking the whole
		/// tree would delete those too.
		/// </summary>
		int RemovePanelRootNamedControls(string addonId, GameObject panel, string namePrefix) {
			if (panel == null || string.IsNullOrEmpty(namePrefix)) return 0;
			var doomed = new List<GameObject>();
			var root = panel.transform;
			for (int i = 0; i < root.childCount; i++) {
				var ch = root.GetChild(i);
				if (ch == null) continue;
				if (ch.name.StartsWith(namePrefix, StringComparison.Ordinal))
					doomed.Add(ch.gameObject);
			}
			for (int i = 0; i < doomed.Count; i++) {
				GameObject go = doomed[i];
				if (go == null) continue;
				string elementId = go.GetInstanceID().ToString();
				_uiElementValues.Remove(elementId);
				_uiElementComponents.Remove(elementId);
				if (_addonUIElements.TryGetValue(addonId, out var owned))
					owned.Remove(go);
				Destroy(go);
			}
			return doomed.Count;
		}

		public void RefreshAddonPanelLayoutWhenShown(string addonId) {
			if (string.IsNullOrEmpty(addonId)) return;
			if (string.Equals(addonId, StableProjectorzGoAddonId, StringComparison.Ordinal)) {
				RefreshSpzGoPanelLayoutWhenShown();
				return;
			}
			if (!TryGetLiveAddonPanel(addonId, out GameObject panel) || panel == null)
				return;
			ExpandAddonPanelToFillShell(panel);
			EnsureGenericAddonPanelScroll(panel);
			RebuildLayoutChain(panel.transform);
			var shell = panel.transform.parent as RectTransform;
			if (shell != null)
				LayoutRebuilder.ForceRebuildLayoutImmediate(shell);
			var panelRt = panel.transform as RectTransform;
			if (panelRt != null)
				LayoutRebuilder.ForceRebuildLayoutImmediate(panelRt);
			SizeGenericAddonScrollToFillPanel(panel);
			QueueGenericAddonScrollFill();
		}

		bool TryGetLiveAddonPanel(string addonId, out GameObject panel) {
			panel = null;
			if (!_addonUIElements.TryGetValue(addonId, out var list) || list == null)
				return false;
			for (int i = 0; i < list.Count; i++) {
				var go = list[i];
				if (go == null) continue;
				if (!go.name.StartsWith("AddonPanel_", StringComparison.Ordinal)) continue;
				panel = go;
				return true;
			}
			return false;
		}

		static bool PanelHasNamedControlPrefix(GameObject panel, string namePrefix) {
			if (panel == null || string.IsNullOrEmpty(namePrefix)) return false;
			var transforms = panel.GetComponentsInChildren<Transform>(true);
			for (int c = 0; c < transforms.Length; c++) {
				var ch = transforms[c];
				if (ch == null || ch == panel.transform) continue;
				if (ch.name.StartsWith(namePrefix, StringComparison.Ordinal))
					return true;
			}
			return false;
		}

		/// <summary>RPC / tests: resolve a live UI element by instance-id string.</summary>
		public GameObject FindUIElementPublic(string elementId) => FindUIElement(elementId);

		/// <summary>True when this panel already owns <c>HostSection_&lt;hostId&gt;</c> (any depth).</summary>
		public bool PanelHasSpzGoHostSection(GameObject panel, string hostId) {
			if (panel == null || string.IsNullOrEmpty(hostId)) return false;
			return PanelHasNamedControlPrefix(panel, SpzGoHostSection.SectionName(hostId));
		}

		/// <summary>
		/// Destroys panel rows whose name starts with <paramref name="namePrefix"/>, used to retire a
		/// control that a newer layout replaced. Registry entries go with them: a stale element id
		/// would keep answering get_value for a control the user can no longer see.
		/// </summary>
		int RemoveNamedControls(string addonId, GameObject panel, string namePrefix) {
			if (panel == null || string.IsNullOrEmpty(namePrefix)) return 0;
			var doomed = new List<GameObject>();
			var transforms = panel.GetComponentsInChildren<Transform>(true);
			for (int c = 0; c < transforms.Length; c++) {
				var ch = transforms[c];
				if (ch == null || ch == panel.transform) continue;
				if (ch.name.StartsWith(namePrefix, StringComparison.Ordinal))
					doomed.Add(ch.gameObject);
			}
			for (int i = 0; i < doomed.Count; i++) {
				GameObject go = doomed[i];
				if (go == null) continue;
				string elementId = go.GetInstanceID().ToString();
				_uiElementValues.Remove(elementId);
				_uiElementComponents.Remove(elementId);
				if (_addonUIElements.TryGetValue(addonId, out var owned))
					owned.Remove(go);
				Destroy(go);
			}
			return doomed.Count;
		}

		void EnsureNativeNomadThemePanel() {
			if (TryGetLiveAddonPanel(NomadThemeAddonId, out GameObject existingPanel) && existingPanel != null) {
				string existingId = existingPanel.GetInstanceID().ToString();
				if (!_addonUIElements.ContainsKey(NomadThemeAddonId))
					_addonUIElements[NomadThemeAddonId] = new List<GameObject>();
				if (!_addonUIElements[NomadThemeAddonId].Contains(existingPanel))
					_addonUIElements[NomadThemeAddonId].Add(existingPanel);
				EnsureNativeNomadMissingWidgets(existingId, existingPanel);
				return;
			}

			string panelId = CreatePanel(NomadThemeAddonId, "Nomad Theme");
			if (string.IsNullOrEmpty(panelId)) {
				UnityEngine.Debug.LogWarning("[AddonUI_MGR] Native Nomad fallback: CreatePanel failed.");
				return;
			}
			UnityEngine.Debug.Log("[AddonUI_MGR] Seeding native Nomad Theme panel (Python create_panel missing / HTTP :5557 down).");
			AddButton(NomadThemeAddonId, panelId, "Apply Pro-Studio Nomad palette", "apply_nomad_palette");
			AddButton(NomadThemeAddonId, panelId, "Restore StableProjectorz palette", "restore_stableprojectorz_palette");
			_nomadFontScaleSliderId = AddSlider(NomadThemeAddonId, panelId, "Font scale", 0.75f, 1.5f, NomadDefaultFontScale);
			_nomadSpacingScaleSliderId = AddSlider(NomadThemeAddonId, panelId, "Spacing scale", 0.75f, 1.5f, NomadDefaultSpacingScale);
			AddButton(NomadThemeAddonId, panelId, "Apply Scales", "apply_nomad_scales");
			AddButton(NomadThemeAddonId, panelId, "Refresh Theme Status", "refresh_nomad_theme_status");
		}

		void EnsureNativeNomadMissingWidgets(string panelId, GameObject panel) {
			if (panel == null || string.IsNullOrEmpty(panelId)) return;
			if (!PanelHasNamedControlPrefix(panel, "Button_Apply Pro-Studio Nomad palette")
			    && !PanelHasNamedControlPrefix(panel, "Button_Apply Nomad Palette"))
				AddButton(NomadThemeAddonId, panelId, "Apply Pro-Studio Nomad palette", "apply_nomad_palette");
			if (!PanelHasNamedControlPrefix(panel, "Button_Restore StableProjectorz palette")
			    && !PanelHasNamedControlPrefix(panel, "Button_Restore SPZ Palette"))
				AddButton(NomadThemeAddonId, panelId, "Restore StableProjectorz palette", "restore_stableprojectorz_palette");
			if (!PanelHasNamedControlPrefix(panel, "Slider_Font scale"))
				_nomadFontScaleSliderId = AddSlider(NomadThemeAddonId, panelId, "Font scale", 0.75f, 1.5f, NomadDefaultFontScale);
			else
				MaybeBindNomadSlidersFromExistingPanel();
			if (!PanelHasNamedControlPrefix(panel, "Slider_Spacing scale"))
				_nomadSpacingScaleSliderId = AddSlider(NomadThemeAddonId, panelId, "Spacing scale", 0.75f, 1.5f, NomadDefaultSpacingScale);
			else
				MaybeBindNomadSlidersFromExistingPanel();
			if (!PanelHasNamedControlPrefix(panel, "Button_Apply Scales"))
				AddButton(NomadThemeAddonId, panelId, "Apply Scales", "apply_nomad_scales");
			if (!PanelHasNamedControlPrefix(panel, "Button_Refresh Theme Status"))
				AddButton(NomadThemeAddonId, panelId, "Refresh Theme Status", "refresh_nomad_theme_status");
			RefreshAddonPanelLayoutWhenShown(NomadThemeAddonId);
		}

		bool HasLiveAddonPanelWithWidgets(string addonId) {
			if (!_addonUIElements.TryGetValue(addonId, out var list) || list == null)
				return false;
			for (int i = 0; i < list.Count; i++) {
				var go = list[i];
				if (go == null) continue;
				if (!go.name.StartsWith("AddonPanel_", StringComparison.Ordinal)) continue;
				// Title only = not enough; need at least one control descendant beyond Title
				// (widgets may sit under Content/ wrappers from Python layouts).
				var transforms = go.GetComponentsInChildren<Transform>(true);
				int controls = 0;
				for (int c = 0; c < transforms.Length; c++) {
					var ch = transforms[c];
					if (ch == null || ch == go.transform) continue;
					if (string.Equals(ch.name, "Title", StringComparison.Ordinal)) continue;
					if (ch.name.StartsWith("Button_", StringComparison.Ordinal)
					    || ch.name.StartsWith("TextInput_", StringComparison.Ordinal)
					    || ch.name.StartsWith("Slider_", StringComparison.Ordinal)
					    || ch.name.StartsWith("Dropdown_", StringComparison.Ordinal)
					    || ch.name.StartsWith("Toggle_", StringComparison.Ordinal))
						controls++;
				}
				if (controls > 0) return true;
			}
			return false;
		}

		static void ApplyRuntimeTmpFont(TextMeshProUGUI tmp) {
			if (tmp == null || tmp.font != null) return;
			TextMeshProUGUI src = null;
			if (CommandRibbon_UI.instance != null)
				src = CommandRibbon_UI.instance.GetComponentInChildren<TextMeshProUGUI>(true);
			if (src == null)
				src = UnityEngine.Object.FindObjectOfType<TextMeshProUGUI>();
			if (src != null && src.font != null) {
				tmp.font = src.font;
				tmp.fontSharedMaterial = src.fontSharedMaterial;
			}
		}

		/// <summary>
		/// Hover tip on the widget that receives the pointer. Empty tips add nothing, so the
		/// shared tooltip does not show its placeholder. Follows Settings → Allow tooltips.
		/// </summary>
		static void AttachAddonTooltip(GameObject go, string tip) {
			if (go == null || string.IsNullOrWhiteSpace(tip))
				return;
			var tipUi = go.GetComponent<CanShowTooltip_UI>() ?? go.AddComponent<CanShowTooltip_UI>();
			tipUi.set_overrideMessage(tip.Trim());
			// A text or slider row has no graphic behind its caption. Leave the caption
			// able to take the pointer or hovering the name never reaches this tip.
			// Call after ApplyToAddonUiRoot — Nomad forces those captions non-raycast.
			foreach (var tmp in go.GetComponentsInChildren<TMP_Text>(true)) {
				if (tmp == null || tmp.raycastTarget)
					continue;
				if (!string.Equals(tmp.gameObject.name, "Label", StringComparison.Ordinal))
					continue;
				tmp.raycastTarget = true;
			}
		}

		/// <summary>
		/// Adds a button to a panel
		/// </summary>
		/// <param name="align">"center" centers the buttons in the row; anything else keeps them left-aligned.</param>
		public string AddInlineButtonRow(string addonId, string panelId, string align = null) {
			GameObject panelObj = FindUIElement(panelId);
			if (panelObj == null) return null;
			panelObj = ResolveAddonWidgetParent(panelObj);
			if (panelObj == null) return null;
			var row = new GameObject("InlineButtonRow");
			row.transform.SetParent(panelObj.transform, false);
			var le = row.AddComponent<LayoutElement>();
			// Tall enough for 32px Save icons and 36px preview arrows (childControlHeight
			// used to pin the row at 32 and squash those squares).
			le.preferredHeight = 36f;
			le.minHeight = 36f;
			le.flexibleWidth = 1f;
			var layout = row.AddComponent<HorizontalLayoutGroup>();
			layout.spacing = 6f;
			bool center = string.Equals(align, "center", StringComparison.OrdinalIgnoreCase);
			layout.childAlignment = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
			layout.childControlWidth = true;
			layout.childControlHeight = false;
			layout.childForceExpandWidth = false;
			layout.childForceExpandHeight = false;
			if (_addonUIElements.ContainsKey(addonId))
				_addonUIElements[addonId].Add(row);
			SpzUiThemeOps.ApplyToAddonUiRoot(row);
			return row.GetInstanceID().ToString();
		}

		public string AddButton(string addonId, string panelId, string label, string callbackName, string tooltip = null, bool compact = false, float compactSide = DefaultCompactButtonSide, string lineIconName = null) {
			GameObject panelObj = FindUIElement(panelId);
			if (panelObj == null) {
				UnityEngine.Debug.LogError($"[AddonUI_MGR] Panel {panelId} not found");
				return null;
			}
			panelObj = ResolveAddonWidgetParent(panelObj);
			if (panelObj == null) return null;
			
			// Create button
			GameObject buttonObj;
			if (_buttonPrefab != null) {
				buttonObj = Instantiate(_buttonPrefab, panelObj.transform);
				// Widget probes and theme roles key off Button_*; prefab asset names break empty-shell detection.
				buttonObj.name = $"Button_{label}";
				var prefabLabel = buttonObj.GetComponentInChildren<TextMeshProUGUI>(true);
				if (prefabLabel != null)
					prefabLabel.text = label;
			} else {
				// Create basic button if no prefab
				buttonObj = new GameObject($"Button_{label}");
				buttonObj.transform.SetParent(panelObj.transform, false);
				
				var rectTransform = buttonObj.AddComponent<RectTransform>();
				// Do not use panel_width for button preferredWidth — Nomad 400px blows up ribbon rows.
				const float btnW = 280f;
				rectTransform.sizeDelta = new Vector2(btnW, ProjectUiScale.Space(4) + 4f); // ~36
				var layoutElement = buttonObj.AddComponent<LayoutElement>();
				layoutElement.preferredHeight = ProjectUiScale.Space(4) + 4f;
				layoutElement.minHeight = ProjectUiScale.Space(4);
				layoutElement.preferredWidth = btnW;
				layoutElement.flexibleWidth = 1f;
				
				var image = buttonObj.AddComponent<Image>();
				if (image.sprite == null) {
					image.sprite = UiRuntimeSprites.SolidRect;
					image.type = Image.Type.Simple;
				}
				SpzUiThemeOps.ApplyRoundedControlSprite(image, markEligible: true);
				image.color = new Color(0.3f, 0.3f, 0.3f, 1f);
				image.raycastTarget = true;
				
				var button = buttonObj.AddComponent<Button>();
				button.targetGraphic = image;
				
				// Add text label
				var textObj = new GameObject("Text");
				textObj.transform.SetParent(buttonObj.transform, false);
				var textRect = textObj.AddComponent<RectTransform>();
				textRect.anchorMin = Vector2.zero;
				textRect.anchorMax = Vector2.one;
				textRect.sizeDelta = Vector2.zero;
				
				var text = textObj.AddComponent<TextMeshProUGUI>();
				text.text = label;
				text.fontSize = 14;
				text.alignment = TextAlignmentOptions.Center;
				text.color = Color.white;
				text.raycastTarget = false;
				ApplyRuntimeTmpFont(text);
			}
			
			// Set up button click handler
			var buttonComponent = buttonObj.GetComponent<Button>();
			if (buttonComponent != null) {
				string callbackId = $"{addonId}_{callbackName}";
				buttonComponent.onClick.AddListener(() => {
					if (_buttonCallbacks.ContainsKey(callbackId)) {
						_buttonCallbacks[callbackId]?.Invoke();
					} else {
						// Send callback to Python server
						SendCallbackToPython(addonId, callbackName);
					}
				});
				RegisterSpzGoNativeButtonCallbackIfNeeded(addonId, panelId, callbackName);
				RegisterNomadThemeNativeButtonCallbackIfNeeded(addonId, callbackName);
			}
			
			// Register with add-on
			if (_addonUIElements.ContainsKey(addonId)) {
				_addonUIElements[addonId].Add(buttonObj);
			}
			bool hasLineIcon = TryParseLineIcon(lineIconName, out StudioLineIcon lineIcon);
			if (compact || hasLineIcon)
				ApplyCompactSquareButton(buttonObj, compactSide);
			if (hasLineIcon) {
				ApplyButtonLineIcon(buttonObj, lineIcon, compactSide);
				if (string.IsNullOrWhiteSpace(tooltip))
					tooltip = label;
			}
			SpzUiThemeOps.ApplyToAddonUiRoot(buttonObj);
			AttachAddonTooltip(buttonObj, tooltip);

			string buttonId = buttonObj.GetInstanceID().ToString();
			if (buttonComponent != null) {
				_uiElementComponents[buttonId] = buttonComponent;
				_uiElementValues[buttonId] = label;
			}
			return buttonId;
		}

		const float DefaultCompactButtonSide = 28f;

		static void ApplyCompactSquareButton(GameObject buttonObj, float side) {
			side = Mathf.Clamp(side, 20f, 64f);
			var le = buttonObj.GetComponent<LayoutElement>();
			if (le == null)
				le = buttonObj.AddComponent<LayoutElement>();
			le.preferredWidth = side;
			le.preferredHeight = side;
			le.minWidth = side;
			le.minHeight = side;
			le.flexibleWidth = 0f;
			le.flexibleHeight = 0f;
			var rt = buttonObj.GetComponent<RectTransform>();
			if (rt != null)
				rt.sizeDelta = new Vector2(side, side);
			var tmp = buttonObj.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
			if (tmp != null) {
				// 28 px square keeps the 18 pt glyph; larger squares scale the glyph with them.
				tmp.fontSize = Mathf.Round(side * 18f / DefaultCompactButtonSide);
				tmp.alignment = TMPro.TextAlignmentOptions.Center;
			}
		}

		const string AddonButtonLineIconChild = "LineIcon";

		/// <summary>
		/// Icon-only compact button: hide the caption (tooltip still carries the name) and place a
		/// centered line glyph. Named <c>LineIcon</c> so Nomad <see cref="SpzUiThemeOps.ApplyToAddonUiRoot"/>
		/// tints it and Restore SPZ can snapshot/restore — not <see cref="SpzUiThemeOps.ApplyControlLineIcon"/>
		/// (that helper hides glyphs on builtin default).
		/// </summary>
		static void ApplyButtonLineIcon(GameObject buttonObj, StudioLineIcon icon, float side) {
			if (buttonObj == null)
				return;
			side = Mathf.Clamp(side, 20f, 64f);
			var tmps = buttonObj.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true);
			for (int i = 0; i < tmps.Length; i++) {
				var tmp = tmps[i];
				if (tmp == null)
					continue;
				tmp.text = "";
				tmp.enabled = false;
				tmp.raycastTarget = false;
			}
			Transform iconT = buttonObj.transform.Find(AddonButtonLineIconChild);
			if (iconT == null) {
				var go = new GameObject(AddonButtonLineIconChild, typeof(RectTransform));
				go.transform.SetParent(buttonObj.transform, false);
				iconT = go.transform;
				var imgNew = go.AddComponent<Image>();
				imgNew.raycastTarget = false;
				imgNew.preserveAspect = true;
			}
			var rt = iconT as RectTransform;
			if (rt != null) {
				float glyph = Mathf.Max(14f, side * 0.62f);
				rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
				rt.pivot = new Vector2(0.5f, 0.5f);
				rt.anchoredPosition = Vector2.zero;
				rt.sizeDelta = new Vector2(glyph, glyph);
			}
			var img = iconT.GetComponent<Image>();
			if (img != null) {
				img.sprite = UiRuntimeSprites.GetLineIcon(icon);
				img.color = new Color(1f, 1f, 1f, 0.92f);
				img.enabled = true;
				img.preserveAspect = true;
				img.raycastTarget = false;
			}
		}

		/// <summary>
		/// ART-list cells default 76×100. Cryptomatte preview matches ControlNet's
		/// left depth ImagesDisplay (<c>preferredWidth</c> 354).
		/// </summary>
		public const float ArtIconDefaultCellWidth = 76f;
		public const float ArtIconDefaultCellHeight = 100f;
		public const float DepthPreviewScreenSize = 354f;

		public string AddArtIconRow(string addonId, string panelId, float cellWidth = ArtIconDefaultCellWidth, float cellHeight = ArtIconDefaultCellHeight, int columns = 3) {
			GameObject panelObj = FindUIElement(panelId);
			if (panelObj == null) {
				UnityEngine.Debug.LogError($"[AddonUI_MGR] Panel {panelId} not found");
				return null;
			}
			panelObj = ResolveAddonWidgetParent(panelObj);
			if (panelObj == null) return null;
			Vector2 cell = ClampArtIconCell(cellWidth, cellHeight);
			int cols = Mathf.Clamp(columns, 1, 8);
			var row = new GameObject("ArtIconRow");
			row.transform.SetParent(panelObj.transform, false);
			var le = row.AddComponent<LayoutElement>();
			le.minHeight = cell.y;
			le.preferredHeight = cell.y + 8f;
			le.flexibleWidth = 1f;
			le.flexibleHeight = 0f;
			var grid = row.AddComponent<GridLayoutGroup>();
			grid.cellSize = cell;
			grid.spacing = new Vector2(6f, 8f);
			grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
			grid.constraintCount = cols;
			grid.childAlignment = (cols == 1 && cell.x >= 200f) ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
			grid.padding = new RectOffset(0, 0, 2, 2);
			RefreshArtIconRowLayout(row.transform);
			string elementId = row.GetInstanceID().ToString();
			_uiElementComponents[elementId] = grid;
			RememberAddonUiGameObject(addonId, row);
			SpzUiThemeOps.ApplyToAddonUiRoot(row);
			return elementId;
		}

		/// <summary>
		/// Square thumbnail + caption, like ART list icons. Click fires the same callback channel as buttons.
		/// <paramref name="lineIconName"/> is a <see cref="StudioLineIcon"/> name (placeholder until a PNG is set).
		/// </summary>
		public string AddArtIconButton(
			string addonId,
			string panelId,
			string label,
			string callbackName,
			string lineIconName,
			string faceColorHex,
			string tooltip = null,
			float cellWidth = ArtIconDefaultCellWidth,
			float cellHeight = ArtIconDefaultCellHeight) {
			GameObject panelObj = FindUIElement(panelId);
			if (panelObj == null) {
				UnityEngine.Debug.LogError($"[AddonUI_MGR] Panel {panelId} not found");
				return null;
			}
			panelObj = ResolveAddonWidgetParent(panelObj);
			if (panelObj == null) return null;
			if (string.IsNullOrEmpty(label))
				label = "Map";

			Vector2 cellSize = ClampArtIconCell(cellWidth, cellHeight);
			bool fillPreview = cellSize.x >= 200f || cellSize.y >= 200f;
			var cell = new GameObject($"ArtIcon_{label}");
			cell.transform.SetParent(panelObj.transform, false);
			var cellRt = cell.AddComponent<RectTransform>();
			cellRt.sizeDelta = cellSize;
			var cellLe = cell.AddComponent<LayoutElement>();
			cellLe.preferredWidth = cellSize.x;
			cellLe.preferredHeight = cellSize.y;
			cellLe.minHeight = cellSize.y;
			cellLe.minWidth = cellSize.x;
			cellLe.flexibleWidth = fillPreview ? 1f : 0f;
			var shell = cell.AddComponent<Image>();
			shell.sprite = UiRuntimeSprites.SolidRect;
			shell.type = Image.Type.Simple;
			shell.color = new Color(0.18f, 0.18f, 0.18f, 1f);
			shell.raycastTarget = true;
			SpzUiThemeOps.ApplyRoundedControlSprite(shell, markEligible: true);
			var button = cell.AddComponent<Button>();
			button.targetGraphic = shell;

			var faceGo = new GameObject(ArtIconFaceChild);
			faceGo.transform.SetParent(cell.transform, false);
			var faceRt = faceGo.AddComponent<RectTransform>();
			faceRt.anchorMin = fillPreview ? new Vector2(0.02f, 0.10f) : new Vector2(0.08f, 0.30f);
			faceRt.anchorMax = fillPreview ? new Vector2(0.98f, 0.98f) : new Vector2(0.92f, 0.94f);
			faceRt.offsetMin = Vector2.zero;
			faceRt.offsetMax = Vector2.zero;
			var face = faceGo.AddComponent<Image>();
			face.sprite = UiRuntimeSprites.SolidRect;
			face.type = Image.Type.Simple;
			face.color = ParseHtmlColorOr(faceColorHex, new Color(0.45f, 0.45f, 0.48f, 1f));
			face.raycastTarget = false;
			face.preserveAspect = true;
			var skip = faceGo.AddComponent<SpzUiThemeRoleTag>();
			skip.role = SpzUiThemeRole.Skip;

			var glyphGo = new GameObject(ArtIconGlyphChild);
			glyphGo.transform.SetParent(faceGo.transform, false);
			var glyphRt = glyphGo.AddComponent<RectTransform>();
			glyphRt.anchorMin = new Vector2(0.22f, 0.22f);
			glyphRt.anchorMax = new Vector2(0.78f, 0.78f);
			glyphRt.offsetMin = Vector2.zero;
			glyphRt.offsetMax = Vector2.zero;
			var glyph = glyphGo.AddComponent<Image>();
			glyph.raycastTarget = false;
			glyph.preserveAspect = true;
			glyph.color = new Color(1f, 1f, 1f, 0.92f);
			if (TryParseLineIcon(lineIconName, out StudioLineIcon lineIcon))
				glyph.sprite = UiRuntimeSprites.GetLineIcon(lineIcon);
			else
				glyph.sprite = UiRuntimeSprites.GetLineIcon(StudioLineIcon.Image);

			var labelGo = new GameObject(ArtIconLabelChild);
			labelGo.transform.SetParent(cell.transform, false);
			var labelRt = labelGo.AddComponent<RectTransform>();
			labelRt.anchorMin = fillPreview ? new Vector2(0.04f, 0.00f) : new Vector2(0.04f, 0.02f);
			labelRt.anchorMax = fillPreview ? new Vector2(0.96f, 0.10f) : new Vector2(0.96f, 0.28f);
			labelRt.offsetMin = Vector2.zero;
			labelRt.offsetMax = Vector2.zero;
			var tmp = labelGo.AddComponent<TextMeshProUGUI>();
			tmp.text = label;
			tmp.fontSize = fillPreview ? 13 : 11;
			tmp.alignment = TextAlignmentOptions.Center;
			tmp.color = Color.white;
			tmp.enableWordWrapping = true;
			tmp.overflowMode = TextOverflowModes.Ellipsis;
			tmp.raycastTarget = false;
			ApplyRuntimeTmpFont(tmp);
			var compact = labelGo.AddComponent<SpzUiThemeRoleTag>();
			compact.role = SpzUiThemeRole.ReadableBody;

			string callbackId = $"{addonId}_{callbackName}";
			button.onClick.AddListener(() => {
				if (_buttonCallbacks.ContainsKey(callbackId))
					_buttonCallbacks[callbackId]?.Invoke();
				else
					SendCallbackToPython(addonId, callbackName);
			});

			string elementId = cell.GetInstanceID().ToString();
			_uiElementComponents[elementId] = button;
			RememberAddonUiGameObject(addonId, cell);
			SpzUiThemeOps.ApplyToAddonUiRoot(cell);
			AttachAddonTooltip(cell, tooltip);
			RefreshArtIconRowLayout(panelObj.transform);
			return elementId;
		}

		/// <summary>Load a PNG onto an art-icon face (ART-list preview). Fails closed if the file is missing.</summary>
		public bool SetArtIconImage(string elementId, string imagePath) {
			if (string.IsNullOrEmpty(elementId) || string.IsNullOrEmpty(imagePath))
				return false;
			if (!_uiElementComponents.TryGetValue(elementId, out var component) || component == null)
				return false;
			Transform cell = component.transform;
			var faceT = cell.Find(ArtIconFaceChild);
			if (faceT == null)
				return false;
			var face = faceT.GetComponent<Image>();
			if (face == null)
				return false;
			if (!File.Exists(imagePath))
				return false;
			string ext = Path.GetExtension(imagePath);
			if (!ext.Equals(".png", StringComparison.OrdinalIgnoreCase)
				&& !ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
				&& !ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
				return false;
			byte[] bytes;
			try {
				bytes = File.ReadAllBytes(imagePath);
			} catch {
				return false;
			}
			var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
			if (!tex.LoadImage(bytes)) {
				DestroyOwned(tex);
				return false;
			}
			tex.filterMode = imagePath.IndexOf("cryptomatte", StringComparison.OrdinalIgnoreCase) >= 0
				? FilterMode.Point
				: FilterMode.Bilinear;
			tex.wrapMode = TextureWrapMode.Clamp;
			var sprite = Sprite.Create(
				tex,
				new Rect(0f, 0f, tex.width, tex.height),
				new Vector2(0.5f, 0.5f),
				100f);
			// A PNG replaces the live depth binding: drop its material, or the R-channel shader would draw the PNG wrong.
			ReleaseLiveDepth(elementId);
			ReleaseArtIconSprite(elementId);
			_artIconPreviewSprites[elementId] = sprite;
			face.sprite = sprite;
			face.color = Color.white;
			face.type = Image.Type.Simple;
			face.preserveAspect = true;
			var glyph = faceT.Find(ArtIconGlyphChild);
			if (glyph != null)
				glyph.gameObject.SetActive(false);
			return true;
		}

		public bool SetArtIconFaceColor(string elementId, string faceColorHex) {
			if (!_uiElementComponents.TryGetValue(elementId, out var component) || component == null)
				return false;
			var faceT = component.transform.Find(ArtIconFaceChild);
			if (faceT == null)
				return false;
			var face = faceT.GetComponent<Image>();
			if (face == null)
				return false;
			face.color = ParseHtmlColorOr(faceColorHex, face.color);
			var glyph = faceT.Find(ArtIconGlyphChild);
			if (glyph != null)
				glyph.gameObject.SetActive(false);
			var caption = component.transform.Find(ArtIconLabelChild);
			if (caption != null) {
				var tmp = caption.GetComponent<TMPro.TextMeshProUGUI>();
				if (tmp != null) {
					// Multi View Z style: the number sits centered on the colored face square
					// (was centered on the whole cell, so it drifted below the face).
					tmp.fontSize = 34;
					var captionRt = caption as RectTransform;
					var faceRt = faceT as RectTransform;
					if (captionRt != null && faceRt != null) {
						captionRt.anchorMin = faceRt.anchorMin;
						captionRt.anchorMax = faceRt.anchorMax;
						captionRt.offsetMin = Vector2.zero;
						captionRt.offsetMax = Vector2.zero;
					}
					else if (captionRt != null) {
						captionRt.anchorMin = new Vector2(0.08f, 0.30f);
						captionRt.anchorMax = new Vector2(0.92f, 0.94f);
					}
				}
			}
			return true;
		}

		static Vector2 ClampArtIconCell(float width, float height) {
			return new Vector2(
				Mathf.Clamp(width, 32f, 1024f),
				Mathf.Clamp(height, 32f, 1024f));
		}

		static void RefreshArtIconRowLayout(Transform host) {
			if (host == null) return;
			var grid = host.GetComponent<GridLayoutGroup>();
			var le = host.GetComponent<LayoutElement>();
			if (grid == null || le == null) return;
			int cols = Mathf.Max(1, grid.constraintCount);
			int n = host.childCount;
			int rows = Mathf.Max(1, (n + cols - 1) / cols);
			float h = grid.padding.top + grid.padding.bottom
				+ rows * grid.cellSize.y
				+ Mathf.Max(0, rows - 1) * grid.spacing.y;
			le.minHeight = grid.cellSize.y;
			le.preferredHeight = h;
			le.flexibleHeight = 0f;
			var rt = host as RectTransform;
			if (rt != null)
				rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h);
		}

		void ReleaseArtIconSprite(string elementId) {
			if (string.IsNullOrEmpty(elementId))
				return;
			if (!_artIconPreviewSprites.TryGetValue(elementId, out var sprite) || sprite == null) {
				_artIconPreviewSprites.Remove(elementId);
				return;
			}
			_artIconPreviewSprites.Remove(elementId);
			Texture tex = sprite.texture;
			DestroyOwned(sprite);
			if (tex != null)
				DestroyOwned(tex);
		}

		static void DestroyOwned(UnityEngine.Object obj) {
			if (obj == null) return;
			if (Application.isPlaying)
				Destroy(obj);
			else
				DestroyImmediate(obj);
		}

		static bool TryParseLineIcon(string name, out StudioLineIcon icon) {
			icon = StudioLineIcon.Image;
			if (string.IsNullOrWhiteSpace(name))
				return false;
			return Enum.TryParse(name.Trim(), true, out icon);
		}

		static Color ParseHtmlColorOr(string hex, Color fallback) {
			if (string.IsNullOrEmpty(hex))
				return fallback;
			if (!hex.StartsWith("#", StringComparison.Ordinal))
				hex = "#" + hex;
			if (ColorUtility.TryParseHtmlString(hex, out Color c))
				return c;
			return fallback;
		}

		/// <summary>
		/// Adds a checkbox-style toggle to a panel (rpc 1.14+). Value is bool via get/set_value.
		/// Optional <paramref name="callbackName"/> is invoked when the user toggles (same channel as buttons).
		/// </summary>
		public string AddToggle(string addonId, string panelId, string label, bool defaultOn, string callbackName = null, string tooltip = null) {
			GameObject panelObj = FindUIElement(panelId);
			if (panelObj == null) {
				UnityEngine.Debug.LogError($"[AddonUI_MGR] Panel {panelId} not found");
				return null;
			}
			panelObj = ResolveAddonWidgetParent(panelObj);
			if (panelObj == null) return null;

			if (string.Equals(addonId, StableProjectorzGoAddonId, StringComparison.Ordinal)) {
				if (string.Equals(label, ExportAxisSettings.FlipXLabel, StringComparison.Ordinal)) defaultOn = ExportAxisSettings.FlipX;
				else if (string.Equals(label, ExportAxisSettings.FlipYLabel, StringComparison.Ordinal)) defaultOn = ExportAxisSettings.FlipY;
				else if (string.Equals(label, ExportAxisSettings.FlipZLabel, StringComparison.Ordinal)) defaultOn = ExportAxisSettings.FlipZ;
			}

			GameObject toggleObj = new GameObject($"Toggle_{label}");
			toggleObj.transform.SetParent(panelObj.transform, false);
			var toggleRect = toggleObj.AddComponent<RectTransform>();
			const float rowW = 280f;
			toggleRect.sizeDelta = new Vector2(rowW, 32);
			var layoutElement = toggleObj.AddComponent<LayoutElement>();
			layoutElement.preferredHeight = 32f;
			layoutElement.minHeight = 28f;
			layoutElement.preferredWidth = rowW;
			layoutElement.flexibleWidth = 1f;

			var bg = toggleObj.AddComponent<Image>();
			if (bg.sprite == null) {
				bg.sprite = UiRuntimeSprites.SolidRect;
				bg.type = Image.Type.Simple;
			}
			SpzUiThemeOps.ApplyRoundedControlSprite(bg, markEligible: true);
			bg.color = new Color(0.3f, 0.3f, 0.3f, 1f);
			bg.raycastTarget = true;

			var toggle = toggleObj.AddComponent<Toggle>();
			toggle.targetGraphic = bg;

			var checkGo = new GameObject("Checkmark");
			checkGo.transform.SetParent(toggleObj.transform, false);
			var checkRt = checkGo.AddComponent<RectTransform>();
			checkRt.anchorMin = new Vector2(0f, 0.2f);
			checkRt.anchorMax = new Vector2(0.18f, 0.8f);
			checkRt.offsetMin = Vector2.zero;
			checkRt.offsetMax = Vector2.zero;
			var checkImg = checkGo.AddComponent<Image>();
			// Null sprite = invisible ON; match Manager dial/ribbon checkmarks.
			checkImg.sprite = UiRuntimeSprites.CircleFilled;
			checkImg.type = Image.Type.Simple;
			checkImg.preserveAspect = true;
			checkImg.color = new Color(0.3f, 0.6f, 1f, 1f);
			checkImg.raycastTarget = false;
			// Assign graphic before BoundChrome; never solid-square the ON glyph (IsToggleCheckmarkGraphic).
			toggle.graphic = checkImg;
			// Set isOn only now that the checkmark exists, then sync its alpha by hand. Toggle.graphic is a
			// plain UGUI field (no refresh on assign), Toggle.OnEnable already ran its PlayEffect while the
			// graphic was still null, and Set() early-returns when the value is unchanged — so without this
			// the checkmark keeps its as-created full alpha and EVERY toggle renders ON whatever its state.
			// Must stay above the onValueChanged registration so restoring state does not fire a change RPC.
			toggle.isOn = defaultOn;
			checkImg.canvasRenderer.SetAlpha(defaultOn ? 1f : 0f);

			var labelGo = new GameObject("Label");
			labelGo.transform.SetParent(toggleObj.transform, false);
			var labelRt = labelGo.AddComponent<RectTransform>();
			labelRt.anchorMin = new Vector2(0.2f, 0f);
			labelRt.anchorMax = new Vector2(1f, 1f);
			labelRt.offsetMin = Vector2.zero;
			labelRt.offsetMax = Vector2.zero;
			var labelTmp = labelGo.AddComponent<TextMeshProUGUI>();
			labelTmp.text = label ?? "Toggle";
			labelTmp.fontSize = 14;
			labelTmp.alignment = TextAlignmentOptions.Left;
			labelTmp.color = Color.white;
			labelTmp.raycastTarget = false;
			ApplyRuntimeTmpFont(labelTmp);

			string elementId = toggleObj.GetInstanceID().ToString();
			_uiElementValues[elementId] = defaultOn;
			_uiElementComponents[elementId] = toggle;
			toggle.onValueChanged.AddListener(isOn => {
				_uiElementValues[elementId] = isOn;
				PersistSpzGoExportToggleIfNeeded(addonId, label, isOn);
				SendValueChangeToPython(addonId, elementId, "toggle", isOn);
				if (!string.IsNullOrEmpty(callbackName)) {
					string callbackId = $"{addonId}_{callbackName}";
					if (_buttonCallbacks.ContainsKey(callbackId))
						_buttonCallbacks[callbackId]?.Invoke();
					else
						SendCallbackToPython(addonId, callbackName);
				}
				// BoundChrome selection fill is ThemeChanged-only without this retint.
				SpzUiThemeOps.ApplyToAddonUiRoot(toggleObj);
			});

			if (_addonUIElements.ContainsKey(addonId))
				_addonUIElements[addonId].Add(toggleObj);
			SpzUiThemeOps.ApplyToAddonUiRoot(toggleObj);
			AttachAddonTooltip(toggleObj, tooltip);
			return elementId;
		}

		static void PersistSpzGoExportToggleIfNeeded(string addonId, string label, bool isOn) {
			if (!string.Equals(addonId, StableProjectorzGoAddonId, StringComparison.Ordinal)) return;
			if (string.Equals(label, ExportAxisSettings.FlipXLabel, StringComparison.Ordinal))
				ExportAxisSettings.FlipX = isOn;
			else if (string.Equals(label, ExportAxisSettings.FlipYLabel, StringComparison.Ordinal))
				ExportAxisSettings.FlipY = isOn;
			else if (string.Equals(label, ExportAxisSettings.FlipZLabel, StringComparison.Ordinal))
				ExportAxisSettings.FlipZ = isOn;
		}
		
		/// <summary>
		/// SPZ GO Import/Export must work when FastAPI is up but the add-on is registered in-Unity; HTTP /invoke_callback can fail
		/// (Python module key mismatch) or be unreachable. In-process handlers read the same TMP fields the Python path uses.
		/// </summary>
		void RegisterSpzGoNativeButtonCallbackIfNeeded(string addonId, string panelId, string qualifiedCallbackName) {
			if (!string.Equals(addonId, StableProjectorzGoAddonId, StringComparison.Ordinal))
				return;
			// Three host sections each own an "Autofill paths" button, so the callback names carry the
			// host as a suffix — otherwise the last section registered would answer for all of them.
			// The registry key stays the qualified name; only the dispatch below reads the base action.
			string callbackName = qualifiedCallbackName;
			string hostId = SpzGoHostSection.HostIdFromCallback(qualifiedCallbackName);
			callbackName = SpzGoHostSection.BaseCallbackName(qualifiedCallbackName);
			if (string.Equals(callbackName, "do_import_from_path", StringComparison.Ordinal)) {
				RegisterButtonCallback(addonId, qualifiedCallbackName, () => SpzGoRunHeadlessImportOrExportFromPanel(addonId, panelId, qualifiedCallbackName, isImport: true));
			} else if (string.Equals(callbackName, "do_export_to_path", StringComparison.Ordinal)) {
				RegisterButtonCallback(addonId, qualifiedCallbackName, () => SpzGoRunHeadlessImportOrExportFromPanel(addonId, panelId, qualifiedCallbackName, isImport: false));
			} else if (string.Equals(callbackName, "do_install_blender_addon_force", StringComparison.Ordinal)) {
				RegisterButtonCallback(addonId, qualifiedCallbackName, () => SpzGoNativeInstallBlenderBridge(panelId));
			} else if (string.Equals(callbackName, "do_install_zbrush_bridge", StringComparison.Ordinal)) {
				RegisterButtonCallback(addonId, qualifiedCallbackName, () => SpzGoNativeInstallCopyBridge(SpzGoHosts.ZBrushId, panelId));
			} else if (string.Equals(callbackName, "do_install_painter_bridge", StringComparison.Ordinal)) {
				RegisterButtonCallback(addonId, qualifiedCallbackName, () => SpzGoNativeInstallCopyBridge(SpzGoHosts.PainterId, panelId));
			} else if (string.Equals(callbackName, "do_autofill_mesh_paths", StringComparison.Ordinal)) {
				RegisterButtonCallback(addonId, qualifiedCallbackName, () => SpzGoNativeAutofillPaths(panelId, hostId));
			} else if (string.Equals(callbackName, "do_refresh_blender_path", StringComparison.Ordinal)) {
				RegisterButtonCallback(addonId, qualifiedCallbackName, () => SpzGoNativeRefreshBlenderPath(panelId));
			} else if (string.Equals(callbackName, "do_export_interactive", StringComparison.Ordinal)) {
				RegisterButtonCallback(addonId, qualifiedCallbackName, () => SpzGoNativeExportInteractive());
			} else if (string.Equals(callbackName, "do_show_data_dir", StringComparison.Ordinal)) {
				RegisterButtonCallback(addonId, qualifiedCallbackName, () => SpzGoNativeShowDataDir());
			}
		}

		void SpzGoNativeAutofillPaths(string panelId, string hostId = null) {
			var fp = FastPath_API.instance;
			string dataDir = fp != null ? fp.GetProjectDataDirOrSession() : null;
			if (string.IsNullOrEmpty(dataDir)) {
				SpzGoStatusLine("No data_dir yet — save a project or retry", false);
				return;
			}
			SpzGoDefaultExchangePaths(dataDir, hostId, out string importPath, out string exportPath);
			bool okImport = SpzGoSetTextInputByNameContains(panelId, "Import path", importPath);
			bool okExport = SpzGoSetTextInputByNameContains(panelId, "Export path", exportPath);
			// The fields are filled without notifying, so nothing else writes these back to prefs.
			if (hostId != null) {
				if (okImport) SpzGoHostPrefs.SetPath(hostId, import: true, value: importPath);
				if (okExport) SpzGoHostPrefs.SetPath(hostId, import: false, value: exportPath);
			}
			if (okImport || okExport)
				SpzGoStatusLine("Paths autofilled", true);
			else
				SpzGoStatusLine("Could not set path fields", false);
		}

		void SpzGoNativeRefreshBlenderPath(string panelId) {
			string blender = FastPath_API.FindBlenderExecutable() ?? "";
			if (SpzGoSetTextInputByNameContains(panelId, "Blender", blender))
				SpzGoStatusLine(string.IsNullOrEmpty(blender) ? "Blender not found — set manually" : "Blender path refreshed", !string.IsNullOrEmpty(blender));
			else
				SpzGoStatusLine(string.IsNullOrEmpty(blender) ? "Blender not found" : TruncateStatus(blender), !string.IsNullOrEmpty(blender));
		}

		void SpzGoNativeExportInteractive() {
			var fp = FastPath_API.instance;
			if (fp == null) {
				SpzGoStatusLine("3D / API not ready", false);
				return;
			}
			bool ok = fp.Export3DWithTextures();
			SpzGoStatusLine(ok ? "Export dialog opened" : "Export could not start (busy?)", ok);
		}

		void SpzGoNativeShowDataDir() {
			var fp = FastPath_API.instance;
			string d = fp != null ? fp.GetProjectDataDirOrSession() : null;
			if (string.IsNullOrEmpty(d))
				SpzGoStatusLine("No project data_dir — session unavailable", false);
			else
				SpzGoStatusLine(TruncateStatus("data_dir: " + d), true);
		}

		bool SpzGoSetTextInputByNameContains(string panelId, string nameContains, string value) {
			var panel = FindUIElement(panelId);
			if (panel == null) return false;
			var allT = panel.transform.GetComponentsInChildren<Transform>(true);
			for (int i = 0; i < allT.Length; i++) {
				var t = allT[i];
				if (t == null || t.name == null) continue;
				if (!t.name.StartsWith("TextInput_", StringComparison.Ordinal)) continue;
				if (t.name.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) < 0) continue;
				var inf = t.GetComponentInChildren<TMP_InputField>(true);
				if (inf == null) continue;
				inf.SetTextWithoutNotify(value ?? "");
				return true;
			}
			return false;
		}

		void SpzGoNativeInstallBlenderBridge(string panelId) {
			if (_spzGoBlenderInstallBusy) {
				SpzGoStatusLine("Blender install already running…", true);
				return;
			}
			StartCoroutine(CoSpzGoNativeInstallBlenderBridge(panelId));
		}

		bool _spzGoBlenderInstallBusy;

		IEnumerator CoSpzGoNativeInstallBlenderBridge(string panelId) {
			if (_spzGoBlenderInstallBusy)
				yield break;
			_spzGoBlenderInstallBusy = true;
			try {
				string blender = SpzGoReadBlenderExeFromPanel(panelId);
				if (string.IsNullOrEmpty(blender))
					blender = FastPath_API.FindBlenderExecutable();
				var fp = FastPath_API.instance;
				if (fp == null) {
					SpzGoStatusLine("3D / API not ready", false);
					yield break;
				}
				SpzGoStatusLine("Installing Blender add-on…", true);
				string message = null;
				bool ok = false;
				string blenderCopy = blender;
				var worker = new System.Threading.Thread(() => {
					try {
						ok = fp.TryInstallSpzGoBlenderBridge(blenderCopy, force: true, out message);
					} catch (Exception ex) {
						ok = false;
						message = ex.Message;
					}
				});
				worker.IsBackground = true;
				worker.Name = "SpzGoBlenderInstall";
				worker.Start();
				while (worker.IsAlive)
					yield return null;
				UnityEngine.Debug.Log($"[AddonUI_MGR] SPZ GO Blender install: ok={ok} {message}");
				if (ok && message != null && message.StartsWith("SPZ_GO_INSTALL_SKIP", StringComparison.Ordinal))
					SpzGoStatusLine("Blender add-on up to date", true);
				else if (ok)
					SpzGoStatusLine("Blender add-on installed", true);
				else
					SpzGoStatusLine(string.IsNullOrEmpty(message) ? "Blender install failed" : TruncateStatus(message), false);
			} finally {
				_spzGoBlenderInstallBusy = false;
			}
		}

		static string TruncateStatus(string message) {
			if (string.IsNullOrEmpty(message)) return message;
			const int max = 120;
			return message.Length <= max ? message : message.Substring(0, max - 1) + "…";
		}

		/// <summary>
		/// Install a copy-based host bridge (ZBrush / Substance Painter): copy the ship files into a
		/// user-writable DCC folder and record the marker so the logo lights up. No DCC subprocess, so
		/// this runs inline; a rebuild of the host section reflects the new readiness on next open.
		/// </summary>
		void SpzGoNativeInstallCopyBridge(string hostId, string panelId) {
			var fp = FastPath_API.instance;
			if (fp == null) {
				SpzGoStatusLine("3D / API not ready", false);
				return;
			}
			var host = SpzGoHosts.Get(hostId);
			string display = host != null ? host.DisplayName : hostId;
			string message;
			bool ok;
			if (string.Equals(hostId, SpzGoHosts.ZBrushId, StringComparison.Ordinal)) {
				ok = fp.TryInstallSpzGoZBrushBridge(out message);
			} else if (string.Equals(hostId, SpzGoHosts.PainterId, StringComparison.Ordinal)) {
				ok = fp.TryInstallSpzGoPainterBridge(out message);
			} else {
				// A mistyped / future host id used to fall through to the Painter installer and could
				// mark Painter ready while the user thought they installed something else.
				ok = false;
				message = "no copy-install path for host '" + hostId + "'";
			}
			UnityEngine.Debug.Log($"[AddonUI_MGR] SPZ GO {display} install: ok={ok} {message}");
			if (ok) {
				if (string.Equals(hostId, SpzGoHosts.ZBrushId, StringComparison.Ordinal))
					SpzGoStatusLine("ZBrush bridge installed — quit ZBrush and open it again; SPZ GO is under Tool and ZPlugin", true);
				else
					SpzGoStatusLine($"{display} bridge installed — logo is now active", true);
				SpzGoRefreshHostReadiness(panelId, hostId);
			} else {
				SpzGoStatusLine(string.IsNullOrEmpty(message) ? $"{display} install failed" : TruncateStatus(message), false);
			}
		}

		/// <summary>Repaint a host logo after its bridge is installed so it stops reading as not-ready.</summary>
		void SpzGoRefreshHostReadiness(string panelId, string hostId) {
			var panel = FindUIElement(panelId);
			if (panel == null) return;
			string logoName = SpzGoHostSection.LogoName(hostId);
			// The Install button lives under the Settings foldout *content*, and the logo is a sibling of
			// that foldout under the host section — so searching below the button never reaches it. Climb
			// to the host section (else the topmost ancestor) and search down from there.
			Transform searchRoot = null;
			string sectionName = SpzGoHostSection.SectionName(hostId);
			for (var t = panel.transform; t != null; t = t.parent) {
				if (string.Equals(t.name, sectionName, StringComparison.Ordinal)) {
					searchRoot = t;
					break;
				}
				searchRoot = t;
			}
			if (searchRoot == null) return;
			var logoT = searchRoot.Find(logoName);
			if (logoT == null) {
				foreach (var t in searchRoot.GetComponentsInChildren<Transform>(true)) {
					if (t != null && string.Equals(t.name, logoName, StringComparison.Ordinal)) {
						logoT = t;
						break;
					}
				}
			}
			if (logoT == null) return;
			var img = logoT.GetComponent<Image>();
			if (img != null && SpzGoHosts.IsBridgeReady(hostId))
				img.color = new Color(0.30f, 0.34f, 0.40f, 1f);
		}

		string SpzGoReadBlenderExeFromPanel(string panelId) {
			var panel = FindUIElement(panelId);
			if (panel == null) return "";
			var allT = panel.transform.GetComponentsInChildren<Transform>(true);
			for (int i = 0; i < allT.Length; i++) {
				var t = allT[i];
				if (t == null || t.name == null) continue;
				if (!t.name.StartsWith("TextInput_", StringComparison.Ordinal)) continue;
				if (t.name.IndexOf("Blender", StringComparison.OrdinalIgnoreCase) < 0) continue;
				var inf = t.GetComponentInChildren<TMP_InputField>(true);
				if (inf == null) continue;
				string path = (inf.text ?? "").Trim().Trim('"');
				if (string.IsNullOrEmpty(path))
					break; // empty Blender field — fall back to FindBlenderExecutable
				try { return Path.GetFullPath(path); } catch { return path; }
			}
			return "";
		}

		/// <summary>
		/// Nomad Theme Apply/Restore/scales must work even when Python HTTP /invoke_callback is down or the module is not loaded.
		/// Mirrors the SPZ GO in-process button pattern so ribbon clicks are not dead.
		/// </summary>
		void RegisterNomadThemeNativeButtonCallbackIfNeeded(string addonId, string callbackName) {
			if (!string.Equals(addonId, NomadThemeAddonId, StringComparison.Ordinal))
				return;
			if (string.Equals(callbackName, "apply_nomad_palette", StringComparison.Ordinal)) {
				RegisterButtonCallback(addonId, callbackName, ApplyNomadThemeNative);
			} else if (string.Equals(callbackName, "restore_stableprojectorz_palette", StringComparison.Ordinal)) {
				RegisterButtonCallback(addonId, callbackName, RestoreSpzThemeNative);
			} else if (string.Equals(callbackName, "apply_nomad_scales", StringComparison.Ordinal)) {
				RegisterButtonCallback(addonId, callbackName, ApplyNomadScalesNative);
			} else if (string.Equals(callbackName, "refresh_nomad_theme_status", StringComparison.Ordinal)) {
				RegisterButtonCallback(addonId, callbackName, RefreshNomadThemeStatusNative);
			}
		}

		float ReadNomadSliderOrDefault(string elementId, float fallback) {
			if (string.IsNullOrEmpty(elementId))
				return fallback;
			object raw = GetUIElementValue(elementId);
			if (raw is float f)
				return f;
			if (raw is double d)
				return (float)d;
			if (raw != null && float.TryParse(raw.ToString(), out float parsed))
				return parsed;
			return fallback;
		}

		void CaptureNomadSkyboxIfNeeded() {
			if (_nomadSkyboxCaptured)
				return;
			var skybox = SkyboxBackground_MGR.instance;
			if (skybox == null) {
				// Do not mark captured with Color.clear — Restore would wipe the live skybox once mgr exists.
				return;
			}
			_nomadSkyboxTopBefore = skybox.GetTopColor();
			_nomadSkyboxBottomBefore = skybox.GetBottomColor();
			_nomadSkyboxCaptured = true;
		}

		void ComposeNomadSkyboxNative() {
			CaptureNomadSkyboxIfNeeded();
			var fastPath = FastPath_API.instance;
			if (fastPath == null) {
				UnityEngine.Debug.LogWarning("[AddonUI_MGR] Nomad skybox compose skipped — FastPath_API missing.");
				return;
			}
			bool okTop = fastPath.SetSkyboxColor(true, NomadSkyboxTop.r, NomadSkyboxTop.g, NomadSkyboxTop.b, NomadSkyboxTop.a);
			bool okBot = fastPath.SetSkyboxColor(false, NomadSkyboxBottom.r, NomadSkyboxBottom.g, NomadSkyboxBottom.b, NomadSkyboxBottom.a);
			if (!okTop || !okBot)
				UnityEngine.Debug.LogWarning($"[AddonUI_MGR] Nomad skybox compose partial failure (top={okTop}, bottom={okBot}).");
		}

		void RestoreNomadSkyboxNative() {
			if (!_nomadSkyboxCaptured) {
				// Never captured — do not wipe the live skybox to Color.clear.
				return;
			}
			var fastPath = FastPath_API.instance;
			Color top = _nomadSkyboxTopBefore;
			Color bottom = _nomadSkyboxBottomBefore;
			_nomadSkyboxCaptured = false;
			if (fastPath == null) {
				UnityEngine.Debug.LogWarning("[AddonUI_MGR] Nomad skybox restore skipped — FastPath_API missing.");
				return;
			}
			fastPath.SetSkyboxColor(true, top.r, top.g, top.b, top.a);
			fastPath.SetSkyboxColor(false, bottom.r, bottom.g, bottom.b, bottom.a);
		}

		void ApplyNomadThemeNative() {
			MaybeBindNomadSlidersFromExistingPanel();
			float fontScale = ReadNomadSliderOrDefault(_nomadFontScaleSliderId, NomadDefaultFontScale);
			float spacingScale = ReadNomadSliderOrDefault(_nomadSpacingScaleSliderId, NomadDefaultSpacingScale);
			var tokens = BuildNomadThemeTokens(fontScale, spacingScale);
			if (!SpzUiThemeOps.TryRegisterTheme(NomadThemeId, NomadThemeLabel, tokens, NomadThemeAddonId, out string error)) {
				UnityEngine.Debug.LogWarning($"[AddonUI_MGR] Nomad register_theme failed: {error}");
				ShowAddonButtonStatus($"Nomad theme register failed: {error}", false);
				return;
			}
			if (!SpzUiThemeOps.TryApplyTheme(NomadThemeId, null, "replace", out error)) {
				UnityEngine.Debug.LogWarning($"[AddonUI_MGR] Nomad apply_theme failed: {error}");
				ShowAddonButtonStatus($"Nomad theme apply failed: {error}", false);
				return;
			}
			// Keep SPZ viewport/skybox gradient — Nomad is chrome only (do not paint charcoal over SPZ BG).
			ComposeNomadStripIconsNative();
			UnityEngine.Debug.Log($"[AddonUI_MGR] Applied native Nomad theme '{NomadThemeId}' (font={fontScale:F2}, spacing={spacingScale:F2}) + strip icons (SPZ skybox kept)");
			ShowAddonButtonStatus("Pro-Studio Nomad palette applied", true);
		}

		void ComposeNomadStripIconsNative() {
			// Specific needles first — bare "Art" would also hit "art bg list".
			var pairs = new (string tab, string icon)[] {
				("Paint", "Brush"),
				("art bg", "Layers"),
				("Art BG", "Layers"),
				("art list", "Image"),
				("Control", "Grid"),
				("CTRL", "Grid"),
				("controlnet", "Grid"),
				("Mesh", "Mesh"),
				("3D", "Mesh"),
				("Obj", "Mesh"),
				("Nomad", "Settings"),
			};
			int ok = 0;
			foreach (var pair in pairs) {
				if (SpzUiThemeOps.TrySetStripTabLineIcon(pair.tab, pair.icon, out _))
					ok++;
			}
			UnityEngine.Debug.Log($"[AddonUI_MGR] Nomad strip line icons applied ({ok}/{pairs.Length} matches)");
		}

		void RestoreSpzThemeNative() {
			SpzUiThemeOps.ResetTheme();
			RestoreNomadSkyboxNative();
			UnityEngine.Debug.Log("[AddonUI_MGR] Restored StableProjectorz default palette + skybox (native)");
			ShowAddonButtonStatus("StableProjectorz palette restored", true);
		}

		void ApplyNomadScalesNative() {
			if (!string.Equals(SpzUiThemeOps.ActiveThemeId, NomadThemeId, StringComparison.Ordinal)) {
				UnityEngine.Debug.LogWarning("[AddonUI_MGR] apply_nomad_scales refused — Nomad theme not active.");
				ShowAddonButtonStatus("Apply Nomad Palette first", false);
				return;
			}
			MaybeBindNomadSlidersFromExistingPanel();
			float fontScale = ReadNomadSliderOrDefault(_nomadFontScaleSliderId, NomadDefaultFontScale);
			float spacingScale = ReadNomadSliderOrDefault(_nomadSpacingScaleSliderId, NomadDefaultSpacingScale);
			var patch = new JObject {
				["font_scale"] = fontScale,
				["spacing_scale"] = spacingScale,
			};
			if (!SpzUiThemeOps.TryApplyTheme(NomadThemeId, patch, "patch", out string error)) {
				UnityEngine.Debug.LogWarning($"[AddonUI_MGR] Nomad scale patch failed: {error}");
				ShowAddonButtonStatus($"Nomad scale patch failed: {error}", false);
				return;
			}
			UnityEngine.Debug.Log($"[AddonUI_MGR] Patched Nomad scales font={fontScale:F3} spacing={spacingScale:F3}");
			ShowAddonButtonStatus($"Scales applied ({fontScale:F2}/{spacingScale:F2})", true);
		}

		void RefreshNomadThemeStatusNative() {
			var theme = SpzUiThemeOps.GetThemeResult();
			var catalog = SpzUiThemeOps.ListThemesResult();
			var surfaces = theme["surfaces"] as JArray;
			int bound = 0;
			int total = surfaces != null ? surfaces.Count : 0;
			if (surfaces != null) {
				foreach (var s in surfaces) {
					if (s is JObject jo && jo["bound"] != null && jo["bound"].Type == JTokenType.Boolean && (bool)jo["bound"])
						bound++;
				}
			}
			string msg =
				$"theme={theme["theme_id"]} bound={bound}/{total} registered={catalog["registered_count"]}";
			UnityEngine.Debug.Log($"[AddonUI_MGR] Nomad theme status: {msg}");
			ShowAddonButtonStatus(msg, true);
		}

		/// <summary>
		/// When Python created the panel first, native apply still needs slider instance ids.
		/// </summary>
		void MaybeBindNomadSlidersFromExistingPanel() {
			if (IsLiveNomadSliderId(_nomadFontScaleSliderId) && IsLiveNomadSliderId(_nomadSpacingScaleSliderId))
				return;
			if (!IsLiveNomadSliderId(_nomadFontScaleSliderId))
				_nomadFontScaleSliderId = null;
			if (!IsLiveNomadSliderId(_nomadSpacingScaleSliderId))
				_nomadSpacingScaleSliderId = null;
			if (!_addonUIElements.TryGetValue(NomadThemeAddonId, out var list) || list == null)
				return;
			foreach (var go in list) {
				if (go == null) continue;
				// Sliders are panel children (Slider_*), not the panel root — scan descendants too.
				var transforms = go.GetComponentsInChildren<Transform>(true);
				for (int i = 0; i < transforms.Length; i++) {
					var t = transforms[i];
					if (t == null || t.name == null) continue;
					if (string.IsNullOrEmpty(_nomadFontScaleSliderId)
					    && t.name.StartsWith("Slider_Font scale", StringComparison.Ordinal)
					    && t.GetComponentInChildren<Slider>(true) != null)
						_nomadFontScaleSliderId = t.gameObject.GetInstanceID().ToString();
					else if (string.IsNullOrEmpty(_nomadSpacingScaleSliderId)
					         && t.name.StartsWith("Slider_Spacing scale", StringComparison.Ordinal)
					         && t.GetComponentInChildren<Slider>(true) != null)
						_nomadSpacingScaleSliderId = t.gameObject.GetInstanceID().ToString();
				}
			}
		}

		bool IsLiveNomadSliderId(string elementId) {
			if (string.IsNullOrEmpty(elementId))
				return false;
			if (!_uiElementComponents.TryGetValue(elementId, out var c) || !IsLiveUiComponent(c))
				return false;
			return c is Slider;
		}

		static void ShowAddonButtonStatus(string message, bool ok) {
			if (Viewport_StatusText.instance != null)
				Viewport_StatusText.instance?.ShowStatusText(message, false, ok ? 3.5f : 5f, false);
		}
		
		/// <summary>
		/// Resolve Import/Export path fields by label name (not sibling index) so demoting Blender.exe
		/// or reordering rows cannot wire the wrong TMP field.
		/// </summary>
		static TMP_InputField FindSpzGoPathField(List<Transform> textRowRoots, bool isImport) {
			if (textRowRoots == null || textRowRoots.Count == 0)
				return null;
			string needle = isImport ? "Import" : "Export";
			for (int i = 0; i < textRowRoots.Count; i++) {
				var t = textRowRoots[i];
				if (t == null || t.name == null) continue;
				// Skip optional Blender row even if it somehow matched.
				if (t.name.IndexOf("Blender", StringComparison.OrdinalIgnoreCase) >= 0)
					continue;
				if (t.name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
					return t.GetComponentInChildren<TMP_InputField>(true);
			}
			// Legacy fallback: Blender, Import, Export (old register order) OR Import, Export, Blender.
			var fields = new List<TMP_InputField>(3);
			for (int i = 0; i < textRowRoots.Count; i++) {
				var inf = textRowRoots[i].GetComponentInChildren<TMP_InputField>(true);
				if (inf != null) fields.Add(inf);
			}
			if (fields.Count >= 3) {
				// Prefer indices 0/1 when first row is Import; else 1/2 for Blender-first.
				string n0 = textRowRoots[0] != null ? textRowRoots[0].name : "";
				if (!string.IsNullOrEmpty(n0) && n0.IndexOf("Import", StringComparison.OrdinalIgnoreCase) >= 0)
					return fields[isImport ? 0 : 1];
				return fields[isImport ? 1 : 2];
			}
			if (fields.Count >= 2)
				return fields[isImport ? 0 : 1];
			return null;
		}

		/// <summary>Path fields are resolved by name (Import / Export); Blender.exe is optional and demoted.</summary>
		void SpzGoRunHeadlessImportOrExportFromPanel(string addonId, string panelId, string callbackName, bool isImport) {
			string hostId = SpzGoHostSection.HostIdFromCallback(callbackName)
			                ?? SpzGoHostSection.HostIdForWidget(FindUIElement(panelId)?.transform);
			bool okNative = TrySpzGoRunHeadlessImportOrExportFromPanel(panelId, isImport, hostId);
			if (okNative) {
				return;
			}
			// Host sections qualify the callback with the host id (do_export_to_path__zbrush). Unity
			// invents that suffix, so no Python handler of that name can exist — posting it only
			// replaces the specific reason the native run already put on the status line ("path is
			// empty", "panel not ready") with a generic add-on failure.
			if (SpzGoHostSection.HostIdFromCallback(callbackName) != null) {
				UnityEngine.Debug.LogWarning($"[AddonUI_MGR] SPZ GO native {(isImport ? "import" : "export")} failed for {callbackName}; host-qualified callbacks have no Python handler, so the native reason stands.");
				return;
			}
			UnityEngine.Debug.LogWarning($"[AddonUI_MGR] SPZ GO native {(isImport ? "import" : "export")} failed; falling back to Python callback {addonId}.{callbackName}.");
			SendCallbackToPython(addonId, callbackName);
		}

		bool TrySpzGoRunHeadlessImportOrExportFromPanel(string panelId, bool isImport, string hostId = null) {
			var panel = FindUIElement(panelId);
			if (panel == null) {
				UnityEngine.Debug.LogWarning($"[AddonUI_MGR] SPZ GO: panel {panelId} not found for headless {(isImport ? "import" : "export")}.");
				SpzGoStatusLine(isImport ? "Import: panel not ready" : "Export: panel not ready", false);
				return false;
			}
			// Do not only scan immediate children: a panel prefab can wrap the stack (Title / Content) so
			// TextInput_* are nested; depth-first order matches add_text_input call order in register().
			var tr = panel.transform;
			var allT = tr.GetComponentsInChildren<Transform>(true);
			var textRowRoots = new List<Transform>(3);
			for (int i = 0; i < allT.Length; i++) {
				var t = allT[i];
				if (t == null || t == tr) continue;
				if (t.name == null) continue;
				if (t.name.StartsWith("TextInput_", StringComparison.Ordinal))
					textRowRoots.Add(t);
			}
			var field = FindSpzGoPathField(textRowRoots, isImport);
			if (field == null) {
				UnityEngine.Debug.LogWarning("[AddonUI_MGR] SPZ GO: Import/Export path field not found (got " + textRowRoots.Count + " text rows).");
				SpzGoStatusLine("Set Import/Export paths in the add-on panel", false);
				return false;
			}
			string path = field.text ?? "";
			path = path.Trim().Trim('"');
			if (!string.IsNullOrWhiteSpace(path)) {
				try {
					path = Path.GetFullPath(path);
				} catch (Exception e) {
					UnityEngine.Debug.LogWarning("[AddonUI_MGR] SPZ GO path: " + e.Message);
					SpzGoStatusLine("Invalid path", false);
					return false;
				}
			}
			var fp = FastPath_API.instance;
			if (fp == null) {
				SpzGoStatusLine("3D / API not ready", false);
				return false;
			}
			// The DCC watcher follows live project info, not a path saved from another project.
			string dataDir = fp.GetProjectDataDirOrSession();
			SpzGoDefaultExchangePaths(dataDir, hostId, out string importDefault, out string exportDefault);
			string live = isImport ? importDefault : exportDefault;
			string coerced = SpzGoHostPrefs.CoerceToDataDir(path, live, dataDir);
			bool retargeted = string.IsNullOrWhiteSpace(path) && !string.IsNullOrEmpty(coerced);
			if (!retargeted) {
				try {
					retargeted = !string.IsNullOrEmpty(coerced)
						&& !string.Equals(Path.GetFullPath(coerced), path, StringComparison.OrdinalIgnoreCase);
				} catch (Exception e) {
					UnityEngine.Debug.LogWarning("[AddonUI_MGR] SPZ GO live exchange path: " + e.Message);
				}
			}
			if (retargeted) {
				bool fieldWasBlank = string.IsNullOrWhiteSpace(path);
				try {
					path = Path.GetFullPath(coerced);
				} catch (Exception e) {
					UnityEngine.Debug.LogWarning("[AddonUI_MGR] SPZ GO live exchange path: " + e.Message);
					SpzGoStatusLine("Invalid path", false);
					return false;
				}
				field.SetTextWithoutNotify(path);
				if (!string.IsNullOrEmpty(hostId))
					SpzGoHostPrefs.SetPath(hostId, isImport, path);
				UnityEngine.Debug.Log("[AddonUI_MGR] SPZ GO path was outside the live data_dir; using " + path);
				SpzGoStatusLine(
					fieldWasBlank
						? (isImport ? "Import" : "Export") + ": using the current exchange folder"
						: (isImport ? "Import" : "Export") + ": path was from another project — using the current exchange folder",
					true);
			}
			if (string.IsNullOrWhiteSpace(path)) {
				SpzGoStatusLine(isImport ? "Import: path is empty" : "Export: path is empty", false);
				return false;
			}
			if (isImport) {
				if (!File.Exists(path)) {
					SpzGoStatusLine("Import: file not found", false);
					return false;
				}
			} else {
				if (string.IsNullOrEmpty(Path.GetFileName(path))) {
					SpzGoStatusLine("Export: set a file path (e.g. from_spz.fbx)", false);
					return false;
				}
			}
			if (isImport) {
				bool importStarted = fp.Import3DModelFromFile(path, hostId);
				if (!importStarted) {
					SpzGoStatusLine("Import failed (see log)", false);
					return false;
				}
				StartCoroutine(CoSpzGoFinishImportWhenIdle());
				return true;
			}
			// Mesh write is sync; albedo/AO encode continues under Save_MGR._isSaving.
			// Returning true here only means "started" — do not fall back to Python mid-write.
			bool exportStarted = fp.Export3DWithTexturesToPath(path, hostId);
			if (!exportStarted) {
				SpzGoStatusLine("Export failed (valid path / API ready?)", false);
				return false;
			}
			StartCoroutine(CoSpzGoFinishExportWhenSaveIdle(path, hostId));
			return true;
		}

		/// <summary>
		/// After native headless export starts, wait for texture pipeline before claiming success
		/// (same contract as deferred TCP <c>export_3d_with_textures_to_path</c>).
		/// </summary>
		IEnumerator CoSpzGoFinishExportWhenSaveIdle(string exportMeshPath, string hostId = null) {
			SpzGoStatusLine("Export: writing textures…", true);
			const float timeoutSec = 300f;
			float elapsed = 0f;
			var sm = Save_MGR.instance;
			while (sm != null && sm._isSaving && elapsed < timeoutSec) {
				elapsed += Time.unscaledDeltaTime;
				yield return null;
				sm = Save_MGR.instance;
			}
			// sm == null must not count as success (previously treated null Save_MGR as idle).
			bool saveIdle = sm != null && !sm._isSaving;
			if (sm == null)
				UnityEngine.Debug.LogWarning("[AddonUI_MGR] SPZ GO native export: Save_MGR unavailable during texture write.");
			else if (!saveIdle)
				UnityEngine.Debug.LogWarning("[AddonUI_MGR] SPZ GO native export: texture write still in progress after timeout.");

			bool stampOk = false;
			if (saveIdle) {
				stampOk = Save_MGR.SpzGoExchangeReadyStampExists(exportMeshPath);
				if (!stampOk)
					UnityEngine.Debug.LogWarning("[AddonUI_MGR] SPZ GO native export: ready stamp missing — DCC auto-import will not fire.");
			}

			var host = SpzGoHosts.Get(hostId);
			string hostName = host != null ? host.DisplayName : "the DCC";
			bool ok = saveIdle && stampOk;
			// ZBrush has no exchange watcher. "can auto-import" there is the same false success
			// Import already avoids: the mesh sits until Import from SPZ is pressed in ZPlugin.
			bool autoImport = host == null || host.AnswersPullAutomatically;
			string status;
			if (ok && autoImport)
				status = $"Export OK — {hostName} can auto-import";
			else if (ok)
				status = $"Export OK — press Import from SPZ in {hostName}";
			else if (saveIdle && !stampOk)
				// The stamp is written only after textures land. Saying "mesh/textures" here told the
				// user the maps existed on the path where they were deliberately left off.
				status = host != null && !host.AnswersPullAutomatically
					? $"Export wrote the mesh; textures were not marked ready — Import from SPZ in {hostName} will not load this one"
					: $"Export wrote the mesh; ready stamp missing ({hostName} will not auto-import)";
			else
				status = "Export failed (texture write timeout)";
			SpzGoStatusLine(status, ok);
		}

		IEnumerator CoSpzGoFinishImportWhenIdle() {
			SpzGoStatusLine("Import: loading mesh…", true);
			const float timeoutSec = 300f;
			float elapsed = 0f;
			var mh = ModelsHandler_3D.instance;
			while (mh != null && mh._isImportingModel && elapsed < timeoutSec) {
				elapsed += Time.unscaledDeltaTime;
				yield return null;
				mh = ModelsHandler_3D.instance;
			}
			bool ok = mh != null && !mh._isImportingModel && mh._lastImportSucceeded;
			if (mh == null)
				UnityEngine.Debug.LogWarning("[AddonUI_MGR] SPZ GO native import: ModelsHandler unavailable during load.");
			else if (mh._isImportingModel)
				UnityEngine.Debug.LogWarning("[AddonUI_MGR] SPZ GO native import: still importing after timeout.");
			SpzGoStatusLine(ok ? "Import OK" : "Import failed (see log)", ok);
		}
		
		void SpzGoStatusLine(string text, bool ok, float durationSec = -1f) {
			if (Viewport_StatusText.instance != null) {
				float dur = durationSec > 0f ? durationSec : (ok ? 4f : 5f);
				Viewport_StatusText.instance?.ShowStatusText(text, false, dur, false);
			}
		}
		
		/// <summary>
		/// Registers a callback function for a button
		/// </summary>
		public void RegisterButtonCallback(string addonId, string callbackName, Action callback) {
			string callbackId = $"{addonId}_{callbackName}";
			_buttonCallbacks[callbackId] = callback;
		}
		
		/// <summary>
		/// Sends a callback event to the Python server (HTTP POST /invoke_callback). Runs the addon's function by name.
		/// </summary>
		void SendCallbackToPython(string addonId, string callbackName) {
			if (Addon_MGR.IsAddonApiShuttingDown()) {
				UnityEngine.Debug.Log($"[AddonUI_MGR] Skipping callback during shutdown: {addonId}.{callbackName}");
				return;
			}
			UnityEngine.Debug.Log($"[AddonUI_MGR] Invoking addon callback: {addonId}.{callbackName}");
			StartCoroutine(SendCallbackToPythonCrtn(addonId, callbackName));
		}

		IEnumerator SendCallbackToPythonCrtn(string addonId, string callbackName) {
			if (Addon_MGR.IsAddonApiShuttingDown())
				yield break;
			int port = Addon_MGR.instance != null ? Addon_MGR.instance.GetHttpServerPort() : 5557;
			string url = $"http://127.0.0.1:{port}/invoke_callback";
			string body = $"{{\"addon_id\":\"{JsonEscape(addonId)}\",\"callback\":\"{JsonEscape(callbackName)}\"}}";
			using (var req = new UnityWebRequest(url, "POST")) {
				req.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(body));
				req.downloadHandler = new DownloadHandlerBuffer();
				req.SetRequestHeader("Content-Type", "application/json");
				// Remote Forge probe + shim bind can exceed 8s; false-fail looks like a broken Connect.
				req.timeout = (addonId == "CloudInferenceSPZ" && callbackName == "connect_cloud") ? 25 : 8;
				yield return req.SendWebRequest();
				if (req.result != UnityWebRequest.Result.Success) {
					UnityEngine.Debug.LogWarning($"[AddonUI_MGR] invoke_callback failed: {req.error}");
					ShowAddonButtonStatus($"Add-on action failed (HTTP): {addonId}.{callbackName}", false);
					yield break;
				}
				bool callbackSucceeded = false;
				try {
					var json = JObject.Parse(req.downloadHandler?.text ?? "{}");
					callbackSucceeded = json["success"]?.Value<bool>() ?? false;
				} catch {
					// Response not valid JSON or missing success
				}
				if (callbackSucceeded)
					UnityEngine.Debug.Log($"[AddonUI_MGR] Callback invoked: {addonId}.{callbackName}");
				else {
					UnityEngine.Debug.LogWarning($"[AddonUI_MGR] Addon callback failed or not found: {addonId}.{callbackName}");
					ShowAddonButtonStatus($"Add-on action failed: {addonId}.{callbackName}", false);
				}
			}
		}
		
		static string JsonEscape(string s) {
			if (string.IsNullOrEmpty(s)) return "";
			return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
		}
		
		/// <summary>
		/// AddonPanel_* widgets must land in a ScrollRect content root. Foldouts / art-icon rows
		/// keep their own host so nested Add* still parent correctly.
		/// </summary>
		GameObject ResolveAddonWidgetParent(GameObject host) {
			if (host == null) return null;
			if (!host.name.StartsWith("AddonPanel_", StringComparison.Ordinal))
				return host;
			if (IsSpzGoAddonPanel(host))
				return host;
			EnsureGenericAddonPanelScroll(host);
			Transform content = host.transform.Find(GenericScrollViewName + "/Viewport/" + GenericScrollContentName);
			return content != null ? content.gameObject : host;
		}

		/// <summary>
		/// Texture Synthesis (and any tall add-on) overflows the ribbon body. Wheel-only clipping
		/// hid Generate-all / map icons — ScrollRect + bar, Title stays pinned.
		/// </summary>
		void EnsureAddonPanelScrollForCreate(string addonId, GameObject panel) {
			if (panel == null) return;
			if (string.Equals(addonId, StableProjectorzGoAddonId, StringComparison.Ordinal)
				|| IsSpzGoAddonPanel(panel)) {
				EnsureSpzGoPanelScroll(panel);
				return;
			}
			EnsureGenericAddonPanelScroll(panel);
		}

		static bool IsSpzGoAddonPanel(GameObject panel) {
			if (panel == null) return false;
			string n = panel.name;
			if (!string.IsNullOrEmpty(n)
				&& n.StartsWith("AddonPanel_" + StableProjectorzGoAddonId, StringComparison.Ordinal))
				return true;
			return panel.transform.Find(SpzGoScrollViewName) != null;
		}

		void RetireGenericAddonScrollIfPresent(GameObject panel) {
			if (panel == null) return;
			Transform generic = panel.transform.Find(GenericScrollViewName);
			if (generic == null) return;
			UnityEngine.Object.DestroyImmediate(generic.gameObject);
		}

		void EnsureGenericAddonPanelScroll(GameObject panel) {
			if (panel == null) return;
			if (IsSpzGoAddonPanel(panel))
				return;

			bool createdScroll = panel.transform.Find(GenericScrollViewName) == null;

			// PreferredSize on the panel shrinks the mask to the first rows (Subject + LoRA) and
			// leaves the rest of the ribbon body empty — same stub-window bug SPZ GO already fixed.
			var panelCsf = panel.GetComponent<ContentSizeFitter>();
			if (panelCsf != null) {
				panelCsf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
				panelCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
				panelCsf.enabled = false;
			}

			var panelRt = panel.transform as RectTransform;
			if (panelRt != null) {
				panelRt.anchorMin = Vector2.zero;
				panelRt.anchorMax = Vector2.one;
				panelRt.pivot = new Vector2(0.5f, 0.5f);
				panelRt.sizeDelta = Vector2.zero;
				panelRt.anchoredPosition = Vector2.zero;
			}
			var panelLe = panel.GetComponent<LayoutElement>();
			if (panelLe == null)
				panelLe = panel.AddComponent<LayoutElement>();
			panelLe.flexibleWidth = 1f;
			panelLe.flexibleHeight = 1f;
			panelLe.minHeight = 80f;
			panelLe.preferredHeight = -1f;

			var panelVlg = panel.GetComponent<VerticalLayoutGroup>();
			if (panelVlg != null) {
				panelVlg.childControlWidth = true;
				panelVlg.childControlHeight = true;
				panelVlg.childForceExpandWidth = true;
				// false: force-expand gives every row flexible=1 and stretches Subject/LoRA
				// across the tab. Only AddonScrollView (flexibleHeight 1) should take leftover.
				panelVlg.childForceExpandHeight = false;
			}
			for (int i = 0; i < panel.transform.childCount; i++) {
				var ch = panel.transform.GetChild(i);
				if (ch == null || !string.Equals(ch.name, "Title", StringComparison.Ordinal)) continue;
				var titleLe = ch.GetComponent<LayoutElement>();
				if (titleLe == null) titleLe = ch.gameObject.AddComponent<LayoutElement>();
				if (titleLe.preferredHeight < 1f)
					titleLe.preferredHeight = ProjectUiScale.Space(3);
				titleLe.flexibleHeight = 0f;
				titleLe.flexibleWidth = 1f;
				titleLe.minHeight = ProjectUiScale.Space(2);
			}

			Transform scrollT = panel.transform.Find(GenericScrollViewName);
			ScrollRect scroll;
			RectTransform contentRt;
			if (scrollT == null) {
				var scrollGo = new GameObject(GenericScrollViewName, typeof(RectTransform));
				scrollGo.layer = panel.layer;
				scrollGo.transform.SetParent(panel.transform, false);
				scrollGo.transform.SetAsLastSibling();
				scrollT = scrollGo.transform;

				var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
				viewportGo.layer = panel.layer;
				viewportGo.transform.SetParent(scrollGo.transform, false);
				var viewportRt = (RectTransform)viewportGo.transform;
				viewportRt.anchorMin = Vector2.zero;
				viewportRt.anchorMax = Vector2.one;
				viewportRt.sizeDelta = Vector2.zero;
				viewportRt.offsetMin = Vector2.zero;
				viewportRt.offsetMax = new Vector2(-GenericScrollbarWidth, 0f);
				var viewportImg = viewportGo.GetComponent<Image>();
				viewportImg.color = new Color(1f, 1f, 1f, 0.02f);
				viewportImg.raycastTarget = true;

				var contentGo = NewStackContainer(GenericScrollContentName, viewportGo.transform, spacing: 6f);
				contentRt = contentGo.GetComponent<RectTransform>();
				contentRt.anchorMin = new Vector2(0f, 1f);
				contentRt.anchorMax = new Vector2(1f, 1f);
				contentRt.pivot = new Vector2(0.5f, 1f);
				contentRt.anchoredPosition = Vector2.zero;
				contentRt.sizeDelta = new Vector2(0f, 0f);
				ApplyGenericScrollContentLayout(contentRt);

				scroll = scrollGo.AddComponent<ScrollRect>();
				scroll.content = contentRt;
				scroll.viewport = viewportRt;
				scroll.horizontal = false;
				scroll.vertical = true;
				scroll.movementType = ScrollRect.MovementType.Clamped;
				scroll.scrollSensitivity = 24f;
			} else {
				scroll = scrollT.GetComponent<ScrollRect>();
				contentRt = scrollT.Find("Viewport/" + GenericScrollContentName) as RectTransform;
				if (contentRt == null && scroll != null)
					contentRt = scroll.content;
				ApplyGenericScrollContentLayout(contentRt);
			}

			var scrollRt = scrollT as RectTransform;
			if (scrollRt != null) {
				// Top-anchored; full vertical stretch under VLG clips/collapses (SPZ GO contract).
				scrollRt.anchorMin = new Vector2(0f, 1f);
				scrollRt.anchorMax = new Vector2(1f, 1f);
				scrollRt.pivot = new Vector2(0.5f, 1f);
				scrollRt.anchoredPosition = Vector2.zero;
				scrollRt.sizeDelta = new Vector2(0f, scrollRt.sizeDelta.y);
			}
			var scrollLe = scrollT.GetComponent<LayoutElement>();
			if (scrollLe == null)
				scrollLe = scrollT.gameObject.AddComponent<LayoutElement>();
			scrollLe.flexibleHeight = 1f;
			scrollLe.flexibleWidth = 1f;
			scrollLe.minHeight = 120f;
			scrollLe.preferredHeight = -1f;

			if (contentRt != null) {
				var toMove = new List<Transform>();
				for (int i = 0; i < panel.transform.childCount; i++) {
					var ch = panel.transform.GetChild(i);
					if (ch == null) continue;
					if (string.Equals(ch.name, "Title", StringComparison.Ordinal)) continue;
					if (string.Equals(ch.name, GenericScrollViewName, StringComparison.Ordinal)) continue;
					if (string.Equals(ch.name, SpzGoScrollViewName, StringComparison.Ordinal)) continue;
					toMove.Add(ch);
				}
				for (int i = 0; i < toMove.Count; i++)
					toMove[i].SetParent(contentRt, false);
			}

			if (scroll != null) {
				Scrollbar bar = scroll.verticalScrollbar;
				if (bar == null) {
					Transform existing = scroll.transform.Find(GenericScrollbarName);
					bar = existing != null ? existing.GetComponent<Scrollbar>() : null;
				}
				if (bar == null)
					bar = BuildNamedVerticalScrollbar(scroll.transform, GenericScrollbarName);
				if (bar != null && bar.handleRect != null) {
					scroll.verticalScrollbar = bar;
					scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
					scroll.verticalScrollbarSpacing = 0f;
				}
			}
			if (contentRt != null)
				RebuildLayoutChain(contentRt);
			RebuildLayoutChain(panel.transform);
			SizeGenericAddonScrollToFillPanel(panel);
			QueueGenericAddonScrollFill();
			// Nomad must tint AddonScrollbar after it exists; CreatePanel applied before the first Add*.
			if (createdScroll)
				SpzUiThemeOps.ApplyToAddonUiRoot(panel);
		}

		void SizeGenericAddonScrollToFillPanel(GameObject panel) {
			SizeNamedAddonScrollToFillPanel(panel, GenericScrollViewName, GenericScrollbarWidth);
		}

		/// <summary>
		/// Scroll content must apply LayoutElement heights. childControlHeight false leaves the
		/// art-icon row at a zero rect while its preferred height claims three rows — maps overlap
		/// Generate all or get clipped.
		/// </summary>
		static void ApplyGenericScrollContentLayout(RectTransform contentRt) {
			if (contentRt == null) return;
			var contentVlg = contentRt.GetComponent<VerticalLayoutGroup>();
			if (contentVlg == null) return;
			contentVlg.childControlWidth = true;
			contentVlg.childControlHeight = true;
			contentVlg.childForceExpandWidth = true;
			contentVlg.childForceExpandHeight = false;
		}

		/// <summary>
		/// Ribbon shells use a VLG that does not expand children. AddonPanel_* then stays content-tall
		/// (Subject + LoRA) while the tab body is empty. Stretch + preferredHeight = shell rect.
		/// </summary>
		void ExpandAddonPanelToFillShell(GameObject panel) {
			if (panel == null) return;
			var panelRt = panel.transform as RectTransform;
			if (panelRt == null) return;
			var shellRt = panelRt.parent as RectTransform;
			if (shellRt == null) return;

			var shellVlg = shellRt.GetComponent<VerticalLayoutGroup>();
			if (shellVlg != null) {
				shellVlg.childControlWidth = true;
				shellVlg.childControlHeight = true;
				shellVlg.childForceExpandWidth = true;
				shellVlg.childForceExpandHeight = true;
			}

			panelRt.anchorMin = Vector2.zero;
			panelRt.anchorMax = Vector2.one;
			panelRt.pivot = new Vector2(0.5f, 0.5f);
			panelRt.sizeDelta = Vector2.zero;
			panelRt.offsetMin = Vector2.zero;
			panelRt.offsetMax = Vector2.zero;
			panelRt.anchoredPosition = Vector2.zero;

			var panelCsf = panel.GetComponent<ContentSizeFitter>();
			if (panelCsf != null) {
				panelCsf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
				panelCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
				panelCsf.enabled = false;
			}

			float shellH = shellRt.rect.height;
			float shellW = shellRt.rect.width;
			if (shellH < 1f || shellW < 1f) {
				LayoutRebuilder.ForceRebuildLayoutImmediate(shellRt);
				shellH = shellRt.rect.height;
				shellW = shellRt.rect.width;
			}
			if (shellH < 1f) return;

			float padV = shellVlg != null ? shellVlg.padding.vertical : 0f;
			float padH = shellVlg != null ? shellVlg.padding.horizontal : 0f;
			float innerH = shellH - padV;
			float innerW = shellW - padH;
			if (innerH < 80f)
				innerH = shellH;

			var le = panel.GetComponent<LayoutElement>();
			if (le == null)
				le = panel.AddComponent<LayoutElement>();
			le.minHeight = 80f;
			le.preferredHeight = innerH;
			le.flexibleHeight = 1f;
			le.flexibleWidth = 1f;
			// Height fill is shared. Width: Nomad panel_width is a Texture Synthesis column.
			// SPZ GO is the multi-host shell and must use the live ribbon inner width.
			if (innerW > 1f && IsSpzGoAddonPanel(panel))
				le.preferredWidth = innerW;

			panelRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, innerH);
			if (innerW > 1f)
				panelRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, innerW);
		}

		/// <summary>
		/// Pins a named add-on ScrollRect to the remaining panel rect below Title. Stretch-fill
		/// anchors under a VLG collapse to a stub (Subject + LoRA visible, maps clipped).
		/// </summary>
		void SizeNamedAddonScrollToFillPanel(GameObject panel, string scrollViewName, float scrollbarWidth) {
			if (panel == null || string.IsNullOrEmpty(scrollViewName)) return;
			// Texture Synthesis and SPZ GO share this: AddonPanel stays content-tall unless the
			// ribbon shell VLG expands it. Stretch first, then pin the named ScrollRect below Title.
			ExpandAddonPanelToFillShell(panel);
			var panelRt = panel.transform as RectTransform;
			var scrollT = panel.transform.Find(scrollViewName);
			var scrollRt = scrollT as RectTransform;
			if (panelRt == null || scrollRt == null) return;

			float panelH = panelRt.rect.height;
			float panelW = panelRt.rect.width;
			if (panelH < 1f || panelW < 1f) {
				var parentRt = panelRt.parent as RectTransform;
				if (parentRt != null && parentRt.rect.height > 1f) {
					panelRt.anchorMin = Vector2.zero;
					panelRt.anchorMax = Vector2.one;
					panelRt.sizeDelta = Vector2.zero;
					panelRt.offsetMin = Vector2.zero;
					panelRt.offsetMax = Vector2.zero;
					LayoutRebuilder.ForceRebuildLayoutImmediate(parentRt);
					LayoutRebuilder.ForceRebuildLayoutImmediate(panelRt);
					panelH = panelRt.rect.height;
					panelW = panelRt.rect.width;
				}
			}
			if (panelH < 1f) return;

			float titleH = 0f;
			var title = panel.transform.Find("Title") as RectTransform;
			if (title != null) {
				titleH = title.rect.height;
				if (titleH < 1f)
					titleH = LayoutUtility.GetPreferredHeight(title);
			}

			var vlg = panel.GetComponent<VerticalLayoutGroup>();
			float pad = 0f;
			float spacing = 0f;
			if (vlg != null) {
				pad = vlg.padding.vertical;
				spacing = vlg.spacing;
			}

			float available = panelH - titleH - pad - spacing;
			if (available < 120f) available = Mathf.Max(120f, panelH * 0.75f);

			scrollRt.anchorMin = new Vector2(0f, 1f);
			scrollRt.anchorMax = new Vector2(1f, 1f);
			scrollRt.pivot = new Vector2(0.5f, 1f);
			scrollRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, available);
			scrollRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(0f, panelW - (vlg != null ? vlg.padding.horizontal : 0f)));

			var scrollLe = scrollT.GetComponent<LayoutElement>();
			if (scrollLe == null)
				scrollLe = scrollT.gameObject.AddComponent<LayoutElement>();
			scrollLe.minHeight = Mathf.Min(120f, available);
			scrollLe.preferredHeight = available;
			scrollLe.flexibleHeight = 1f;
			scrollLe.flexibleWidth = 1f;

			var viewport = scrollT.Find("Viewport") as RectTransform;
			if (viewport != null) {
				viewport.anchorMin = Vector2.zero;
				viewport.anchorMax = Vector2.one;
				// sizeDelta on a stretch rect clears offsets. Assign it first, then inset the
				// right edge, or the scrollbar is drawn on top of the controls.
				viewport.sizeDelta = Vector2.zero;
				viewport.offsetMin = Vector2.zero;
				viewport.offsetMax = new Vector2(-scrollbarWidth, 0f);
			}

			LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRt);
			LayoutRebuilder.ForceRebuildLayoutImmediate(panelRt);
		}

		void QueueGenericAddonScrollFill() {
			if (!isActiveAndEnabled) return;
			if (_genericScrollFillQueued) return;
			_genericScrollFillQueued = true;
			StartCoroutine(CoRefreshGenericAddonScrollEndOfFrame());
		}

		IEnumerator CoRefreshGenericAddonScrollEndOfFrame() {
			yield return null;
			_genericScrollFillQueued = false;
			if (_addonUIElements == null) yield break;
			foreach (var pair in _addonUIElements) {
				if (pair.Value == null) continue;
				for (int i = 0; i < pair.Value.Count; i++) {
					GameObject go = pair.Value[i];
					if (go == null || !go.name.StartsWith("AddonPanel_", StringComparison.Ordinal))
						continue;
					if (IsSpzGoAddonPanel(go))
						continue;
					if (go.transform.Find(GenericScrollViewName) == null)
						continue;
					SizeGenericAddonScrollToFillPanel(go);
					RebuildLayoutChain(go.transform);
				}
			}
		}

		/// <summary>
		/// Finds a UI element by its ID
		/// </summary>
		GameObject FindUIElement(string elementId) {
			if (string.IsNullOrEmpty(elementId)) return null;
			if (_uiElementComponents.TryGetValue(elementId, out var comp) && comp != null)
				return comp.gameObject;
			int instanceId;
			if (int.TryParse(elementId, out instanceId)) {
				foreach (var elements in _addonUIElements.Values) {
					foreach (var element in elements) {
						if (element != null && element.GetInstanceID() == instanceId) {
							return element;
						}
					}
				}
			}
			return null;
		}

		void RememberAddonUiGameObject(string addonId, GameObject go) {
			if (go == null || string.IsNullOrEmpty(addonId)) return;
			if (!_addonUIElements.TryGetValue(addonId, out var list) || list == null) {
				list = new List<GameObject>();
				_addonUIElements[addonId] = list;
			}
			if (!list.Contains(go))
				list.Add(go);
		}
		
		/// <summary>
		/// Adds a slider to a panel
		/// </summary>
		public string AddSlider(string addonId, string panelId, string label, float min, float max, float defaultValue, string tooltip = null) {
			GameObject panelObj = FindUIElement(panelId);
			if (panelObj == null) {
				UnityEngine.Debug.LogError($"[AddonUI_MGR] Panel {panelId} not found");
				return null;
			}
			panelObj = ResolveAddonWidgetParent(panelObj);
			if (panelObj == null) return null;
			
			// Create slider container
			GameObject sliderObj = new GameObject($"Slider_{label}");
			sliderObj.transform.SetParent(panelObj.transform, false);
			
			var sliderRect = sliderObj.AddComponent<RectTransform>();
			sliderRect.sizeDelta = new Vector2(280, 48);
			var sliderLe = sliderObj.AddComponent<LayoutElement>();
			sliderLe.preferredHeight = 48f;
			sliderLe.minHeight = 40f;
			sliderLe.preferredWidth = 280f;
			sliderLe.flexibleWidth = 1f;
			
			// Add label
			var labelObj = new GameObject("Label");
			labelObj.transform.SetParent(sliderObj.transform, false);
			var labelRect = labelObj.AddComponent<RectTransform>();
			labelRect.anchorMin = new Vector2(0, 0);
			labelRect.anchorMax = new Vector2(1, 0.5f);
			labelRect.sizeDelta = Vector2.zero;
			var labelText = labelObj.AddComponent<TextMeshProUGUI>();
			labelText.text = label;
			labelText.fontSize = 12;
			labelText.color = Color.white;
			labelText.enableWordWrapping = false;
			labelText.overflowMode = TextOverflowModes.Ellipsis;
			labelText.raycastTarget = false;
			ApplyRuntimeTmpFont(labelText);
			
			// Add slider
			var sliderObj2 = new GameObject("Slider");
			sliderObj2.transform.SetParent(sliderObj.transform, false);
			var sliderRect2 = sliderObj2.AddComponent<RectTransform>();
			sliderRect2.anchorMin = new Vector2(0, 0.5f);
			sliderRect2.anchorMax = new Vector2(1, 1);
			sliderRect2.sizeDelta = Vector2.zero;
			
			var sliderBg = sliderObj2.AddComponent<Image>();
			sliderBg.sprite = UiRuntimeSprites.SolidRect;
			sliderBg.type = Image.Type.Simple;
			sliderBg.color = new Color(0.2f, 0.2f, 0.2f, 1f);
			SpzUiThemeOps.ApplyRoundedControlSprite(sliderBg, markEligible: true);
			
			var sliderFill = new GameObject("Fill");
			sliderFill.transform.SetParent(sliderObj2.transform, false);
			var fillRect = sliderFill.AddComponent<RectTransform>();
			fillRect.anchorMin = Vector2.zero;
			fillRect.anchorMax = new Vector2(0.5f, 1);
			fillRect.sizeDelta = Vector2.zero;
			var fillImage = sliderFill.AddComponent<Image>();
			fillImage.sprite = UiRuntimeSprites.SolidRect;
			fillImage.type = Image.Type.Simple;
			fillImage.color = new Color(0.3f, 0.6f, 1f, 1f);
			
			var sliderHandle = new GameObject("Handle");
			sliderHandle.transform.SetParent(sliderObj2.transform, false);
			var handleRect = sliderHandle.AddComponent<RectTransform>();
			handleRect.anchorMin = new Vector2(0.5f, 0);
			handleRect.anchorMax = new Vector2(0.5f, 1);
			handleRect.sizeDelta = new Vector2(20, 0);
			var handleImage = sliderHandle.AddComponent<Image>();
			handleImage.sprite = UiRuntimeSprites.SolidRect;
			handleImage.type = Image.Type.Simple;
			handleImage.color = Color.white;
			
			var slider = sliderObj2.AddComponent<Slider>();
			slider.minValue = min;
			slider.maxValue = max;
			slider.value = defaultValue;
			slider.fillRect = fillRect;
			slider.handleRect = handleRect;
			slider.targetGraphic = handleImage;
			bool whole = Mathf.Approximately(min, Mathf.Round(min))
				&& Mathf.Approximately(max, Mathf.Round(max))
				&& Mathf.Approximately(defaultValue, Mathf.Round(defaultValue));
			slider.wholeNumbers = whole;
			
			// Add value text
			var valueObj = new GameObject("Value");
			valueObj.transform.SetParent(sliderObj.transform, false);
			var valueRect = valueObj.AddComponent<RectTransform>();
			valueRect.anchorMin = new Vector2(0.7f, 0.5f);
			valueRect.anchorMax = new Vector2(1, 1);
			valueRect.sizeDelta = Vector2.zero;
			var valueText = valueObj.AddComponent<TextMeshProUGUI>();
			valueText.text = FormatAddonSliderValue(defaultValue, whole);
			valueText.fontSize = 12;
			valueText.color = Color.white;
			valueText.alignment = TextAlignmentOptions.Right;
			valueText.raycastTarget = false;
			ApplyRuntimeTmpFont(valueText);
			
			// Update value text when slider changes
			slider.onValueChanged.AddListener((value) => {
				valueText.text = FormatAddonSliderValue(value, slider.wholeNumbers);
				string elementId = sliderObj.GetInstanceID().ToString();
				_uiElementValues[elementId] = value;
				SendValueChangeToPython(addonId, elementId, "slider", value);
			});
			
			// Register
			string elementId = sliderObj.GetInstanceID().ToString();
			_uiElementValues[elementId] = defaultValue;
			_uiElementComponents[elementId] = slider;
			
			if (_addonUIElements.ContainsKey(addonId)) {
				_addonUIElements[addonId].Add(sliderObj);
			}
			SpzUiThemeOps.ApplyToAddonUiRoot(sliderObj);
			AttachAddonTooltip(sliderObj, tooltip);

			if (string.Equals(addonId, NomadThemeAddonId, StringComparison.Ordinal)) {
				if (string.Equals(label, "Font scale", StringComparison.Ordinal))
					_nomadFontScaleSliderId = elementId;
				else if (string.Equals(label, "Spacing scale", StringComparison.Ordinal))
					_nomadSpacingScaleSliderId = elementId;
			}
			
			return elementId;
		}

		static string FormatAddonSliderValue(float value, bool whole) =>
			whole ? Mathf.RoundToInt(value).ToString() : value.ToString("F2");
		
		static bool LooksLikeUrlField(string label) {
			if (string.IsNullOrEmpty(label))
				return false;
			return label.IndexOf("URL", StringComparison.OrdinalIgnoreCase) >= 0
				|| label.IndexOf("http", StringComparison.OrdinalIgnoreCase) >= 0;
		}

		/// <summary>
		/// Adds a text input field to a panel
		/// </summary>
		public string AddTextInput(string addonId, string panelId, string label, string defaultValue, bool readOnly = false, bool grow = false, string tooltip = null) {
			GameObject panelObj = FindUIElement(panelId);
			if (panelObj == null) {
				UnityEngine.Debug.LogError($"[AddonUI_MGR] Panel {panelId} not found");
				return null;
			}
			panelObj = ResolveAddonWidgetParent(panelObj);
			if (panelObj == null) return null;
			
			// Stacked label-above-field (full width) — side-by-side 30/70 clipped long SPZ GO path labels.
			// Create with RectTransform already attached. Parenting a plain Transform under a
			// RectTransform converts it, after which AddComponent returns null and sizeDelta throws.
			GameObject inputObj = new GameObject($"TextInput_{label}", typeof(RectTransform));
			inputObj.transform.SetParent(panelObj.transform, false);
			
			var inputRect = (RectTransform)inputObj.transform;
			float rowH = ProjectUiScale.Space(2) + (grow ? Mathf.Max(ProjectUiScale.Space(4) + 4f, 72f) : ProjectUiScale.Space(4) + 4f) + (grow ? 20f : 0f);
			inputRect.sizeDelta = new Vector2(0f, rowH);
			var rowLe = inputObj.AddComponent<LayoutElement>();
			rowLe.preferredHeight = rowH;
			rowLe.minHeight = rowH;
			rowLe.flexibleWidth = 1f;

			var rowLayout = inputObj.AddComponent<VerticalLayoutGroup>();
			rowLayout.spacing = 0f;
			rowLayout.padding = new RectOffset(0, 0, 0, 0);
			// Must control child heights or LayoutElement on Label/InputField is ignored and rows collapse to 0.
			rowLayout.childControlHeight = true;
			rowLayout.childControlWidth = true;
			rowLayout.childForceExpandHeight = false;
			rowLayout.childForceExpandWidth = true;
			
			// Label (full width, above field)
			var labelObj = new GameObject("Label", typeof(RectTransform));
			labelObj.transform.SetParent(inputObj.transform, false);
			var labelRt = (RectTransform)labelObj.transform;
			labelRt.sizeDelta = new Vector2(0f, ProjectUiScale.Space(2));
			var labelLe = labelObj.AddComponent<LayoutElement>();
			labelLe.preferredHeight = ProjectUiScale.Space(2);
			labelLe.minHeight = ProjectUiScale.Space(2);
			labelLe.flexibleWidth = 1f;
			labelLe.flexibleHeight = 0f;
			var labelText = labelObj.AddComponent<TextMeshProUGUI>();
			labelText.text = label;
			labelText.fontSize = 12;
			labelText.color = Color.white;
			labelText.raycastTarget = false;
			labelText.enableWordWrapping = false;
			labelText.overflowMode = TextOverflowModes.Ellipsis;
			ApplyRuntimeTmpFont(labelText);
			
			// Input field (full width)
			var fieldObj = new GameObject("InputField", typeof(RectTransform));
			fieldObj.transform.SetParent(inputObj.transform, false);
			float fieldH = ProjectUiScale.Space(4) + 4f;
			float growMin = Mathf.Max(fieldH * 2.4f, 72f);
			// Read-only notes (Before Generate) may be dragged much taller so the user can read the whole list.
			float growMax = (grow && readOnly) ? 1400f : 480f;
			if (grow)
				fieldH = growMin;
			var fieldRt = (RectTransform)fieldObj.transform;
			fieldRt.sizeDelta = new Vector2(0f, fieldH);
			var fieldLe = fieldObj.AddComponent<LayoutElement>();
			fieldLe.preferredHeight = fieldH;
			fieldLe.minHeight = fieldH;
			fieldLe.flexibleWidth = 1f;
			fieldLe.flexibleHeight = 0f;
			
			var fieldBg = fieldObj.AddComponent<Image>();
			if (fieldBg.sprite == null) {
				fieldBg.sprite = UiRuntimeSprites.SolidRect;
				fieldBg.type = Image.Type.Simple;
			}
			SpzUiThemeOps.ApplyRoundedControlSprite(fieldBg, markEligible: true);
			fieldBg.color = new Color(0.15f, 0.15f, 0.15f, 1f);

			// Viewport + RectMask2D clips long paths inside the dark field (Overflow without a mask paints past the panel).
			var textAreaObj = new GameObject("Text Area");
			textAreaObj.transform.SetParent(fieldObj.transform, false);
			var textAreaRect = textAreaObj.AddComponent<RectTransform>();
			textAreaRect.anchorMin = Vector2.zero;
			textAreaRect.anchorMax = Vector2.one;
			textAreaRect.sizeDelta = Vector2.zero;
			textAreaRect.offsetMin = new Vector2(ProjectUiScale.Space(1), 2);
			textAreaRect.offsetMax = new Vector2(-ProjectUiScale.Space(1), -2);
			textAreaObj.AddComponent<RectMask2D>();

			var textObj = new GameObject("Text");
			textObj.transform.SetParent(textAreaObj.transform, false);
			var textRect = textObj.AddComponent<RectTransform>();
			textRect.anchorMin = Vector2.zero;
			textRect.anchorMax = Vector2.one;
			textRect.sizeDelta = Vector2.zero;
			textRect.offsetMin = Vector2.zero;
			textRect.offsetMax = Vector2.zero;
			var text = textObj.AddComponent<TextMeshProUGUI>();
			text.text = defaultValue;
			text.fontSize = 12;
			text.color = Color.white;
			// Do not use Ellipsis on the editable component — long paths must remain fully editable/selectable.
			text.overflowMode = TextOverflowModes.Overflow;
			text.enableWordWrapping = grow;
			text.maskable = true;
			if (grow)
				text.alignment = TextAlignmentOptions.TopLeft;
			// Read-only notes: tighten line gaps between bullet lines.
			if (grow && readOnly)
				text.lineSpacing = -10f;
			ApplyRuntimeTmpFont(text);

			var placeholderObj = new GameObject("Placeholder");
			placeholderObj.transform.SetParent(textAreaObj.transform, false);
			var placeholderRect = placeholderObj.AddComponent<RectTransform>();
			placeholderRect.anchorMin = Vector2.zero;
			placeholderRect.anchorMax = Vector2.one;
			placeholderRect.sizeDelta = Vector2.zero;
			placeholderRect.offsetMin = Vector2.zero;
			placeholderRect.offsetMax = Vector2.zero;
			var placeholder = placeholderObj.AddComponent<TextMeshProUGUI>();
			placeholder.text = readOnly ? "" : (grow ? "Prompt\u2026" : (LooksLikeUrlField(label) ? "https://\u2026" : "Path\u2026"));
			placeholder.fontSize = 12;
			placeholder.color = new Color(0.5f, 0.5f, 0.5f, 1f);
			placeholder.maskable = true;
			if (grow)
				placeholder.alignment = TextAlignmentOptions.TopLeft;
			placeholder.gameObject.SetActive(!readOnly && string.IsNullOrEmpty(defaultValue));
			ApplyRuntimeTmpFont(placeholder);

			var inputField = fieldObj.AddComponent<TMP_InputField>();
			inputField.textViewport = textAreaRect;
			inputField.textComponent = text;
			inputField.placeholder = placeholder;
			inputField.lineType = grow
				? TMP_InputField.LineType.MultiLineNewline
				: TMP_InputField.LineType.SingleLine;
			inputField.text = defaultValue;
			inputField.readOnly = readOnly;
			if (readOnly)
				inputField.caretWidth = 0;

			AddonGrowTextField growField = null;
			if (grow) {
				const float pullGripH = 20f;
				var gripObj = new GameObject("ResizeGrip", typeof(RectTransform));
				gripObj.transform.SetParent(inputObj.transform, false);
				var gripLe = gripObj.AddComponent<LayoutElement>();
				gripLe.preferredHeight = pullGripH;
				gripLe.minHeight = pullGripH;
				gripLe.flexibleWidth = 1f;
				gripLe.flexibleHeight = 0f;
				var gripImg = gripObj.AddComponent<Image>();
				gripImg.sprite = UiRuntimeSprites.SolidRect;
				gripImg.type = Image.Type.Simple;
				gripImg.color = new Color(0.32f, 0.32f, 0.32f, 1f);
				gripImg.raycastTarget = true;
				var barGo = new GameObject("PullBar", typeof(RectTransform), typeof(Image));
				barGo.transform.SetParent(gripObj.transform, false);
				var barRt = (RectTransform)barGo.transform;
				barRt.anchorMin = new Vector2(0.5f, 0.5f);
				barRt.anchorMax = new Vector2(0.5f, 0.5f);
				barRt.pivot = new Vector2(0.5f, 0.5f);
				barRt.sizeDelta = new Vector2(64f, 4f);
				barRt.anchoredPosition = Vector2.zero;
				var barImg = barGo.GetComponent<Image>();
				barImg.sprite = UiRuntimeSprites.SolidRect;
				barImg.type = Image.Type.Simple;
				barImg.color = new Color(1f, 1f, 1f, 0.55f);
				barImg.raycastTarget = false;
				growField = gripObj.AddComponent<AddonGrowTextField>();
				growField.rowLe = rowLe;
				growField.fieldLe = fieldLe;
				growField.field = inputField;
				growField.labelHeight = ProjectUiScale.Space(2);
				growField.gripHeight = pullGripH;
				growField.minFieldHeight = growMin;
				growField.maxFieldHeight = growMax;
				growField.startCompact = readOnly;
				growField.persistKey = "spz.addon.growHeight." + addonId + "." + label;
				fieldLe.minHeight = growMin;
			}
			
			// Update value when text changes
			inputField.onValueChanged.AddListener((value) => {
				string changedId = inputObj.GetInstanceID().ToString();
				_uiElementValues[changedId] = value;
				PersistSpzGoHostPathIfNeeded(addonId, inputObj.transform, label, value);
				QueueTextValueNotify(addonId, changedId);
				if (growField != null)
					growField.Refit();
			});
			if (growField != null) {
				growField.Refit();
				if (Application.isPlaying && isActiveAndEnabled)
					StartCoroutine(CoRefitGrowField(growField));
			}
			
			// Register
			string elementId = inputObj.GetInstanceID().ToString();
			_uiElementValues[elementId] = defaultValue;
			_uiElementComponents[elementId] = inputField;
			
			if (_addonUIElements.ContainsKey(addonId)) {
				_addonUIElements[addonId].Add(inputObj);
			}
			SpzUiThemeOps.ApplyToAddonUiRoot(inputObj);
			if (growField != null) {
				var gripImg = growField.GetComponent<Image>();
				if (gripImg != null)
					gripImg.raycastTarget = true;
				growField.Refit();
			}
			AttachAddonTooltip(inputObj, tooltip);
			
			return elementId;
		}

		System.Collections.IEnumerator CoRefitGrowField(AddonGrowTextField sizer) {
			// The row has no width on the create frame, so one Refit leaves the saved prompt clipped.
			for (int i = 0; i < 8 && sizer != null; i++) {
				yield return null;
				sizer.Refit();
				if (sizer.HasLayoutWidth())
					yield break;
			}
		}
		
		/// <summary>
		/// Adds a dropdown to a panel
		/// </summary>
		public string AddDropdown(string addonId, string panelId, string label, List<string> options, int defaultIndex, string tooltip = null) {
			GameObject panelObj = FindUIElement(panelId);
			if (panelObj == null) {
				UnityEngine.Debug.LogError($"[AddonUI_MGR] Panel {panelId} not found");
				return null;
			}
			panelObj = ResolveAddonWidgetParent(panelObj);
			if (panelObj == null) return null;
			
			// Edge case: Empty or null options
			if (options == null || options.Count == 0) {
				UnityEngine.Debug.LogError($"[AddonUI_MGR] Dropdown requires at least one option");
				return null;
			}
			if (string.Equals(addonId, StableProjectorzGoAddonId, StringComparison.Ordinal)) {
				// Inside a host section the axis controls show that host's stored basis; outside one
				// (a pre-section panel) they still show the shared export basis.
				string hostId = SpzGoHostSection.HostIdForWidget(panelObj.transform);
				if (string.Equals(label, ExportAxisSettings.AxisOrderLabel, StringComparison.Ordinal))
					defaultIndex = hostId != null
						? SpzGoHostPrefs.GetAxisOrderIndex(hostId)
						: ExportAxisSettings.AxisOrderIndex;
				else if (string.Equals(label, ExportAxisSettings.FlipLabel, StringComparison.Ordinal))
					defaultIndex = hostId != null
						? SpzGoHostPrefs.GetFlipIndex(hostId)
						: ExportAxisSettings.FlipIndex;
			}
			
			// Edge case: Invalid default index - clamp to valid range
			if (defaultIndex < 0 || defaultIndex >= options.Count) {
				UnityEngine.Debug.LogWarning($"[AddonUI_MGR] Default index {defaultIndex} out of range, clamping to 0");
				defaultIndex = 0;
			}
			
			// Create dropdown container
			GameObject dropdownObj = new GameObject($"Dropdown_{label}", typeof(RectTransform));
			dropdownObj.transform.SetParent(panelObj.transform, false);
			
			var dropdownRect = (RectTransform)dropdownObj.transform;
			dropdownRect.sizeDelta = new Vector2(280, 48);
			var dropdownLe = dropdownObj.AddComponent<LayoutElement>();
			dropdownLe.preferredHeight = 48f;
			dropdownLe.minHeight = 40f;
			dropdownLe.preferredWidth = 280f;
			dropdownLe.flexibleWidth = 1f;
			// Ensure entire row can receive pointer events (not only inner field).
			// Null sprite Images often fail raycasts — assign SolidRect with near-clear alpha.
			var rowBg = dropdownObj.AddComponent<Image>();
			rowBg.sprite = UiRuntimeSprites.SolidRect;
			rowBg.type = Image.Type.Simple;
			rowBg.color = new Color(0f, 0f, 0f, 0.001f);
			rowBg.raycastTarget = true;
			
			// Add label (stacked top band — side 30% clipped long Nomad labels).
			var labelObj = new GameObject("Label", typeof(RectTransform));
			labelObj.transform.SetParent(dropdownObj.transform, false);
			var labelRect = (RectTransform)labelObj.transform;
			labelRect.anchorMin = new Vector2(0, 0.5f);
			labelRect.anchorMax = new Vector2(1, 1);
			labelRect.sizeDelta = Vector2.zero;
			var labelText = labelObj.AddComponent<TextMeshProUGUI>();
			labelText.text = label;
			labelText.fontSize = 12;
			labelText.color = Color.white;
			labelText.enableWordWrapping = false;
			labelText.overflowMode = TextOverflowModes.Ellipsis;
			labelText.raycastTarget = false;
			ApplyRuntimeTmpFont(labelText);
			
			// Add dropdown
			var fieldObj = new GameObject("Dropdown", typeof(RectTransform));
			fieldObj.transform.SetParent(dropdownObj.transform, false);
			var fieldRect = (RectTransform)fieldObj.transform;
			fieldRect.anchorMin = new Vector2(0, 0);
			fieldRect.anchorMax = new Vector2(1, 0.5f);
			fieldRect.sizeDelta = Vector2.zero;
			
			var fieldBg = fieldObj.AddComponent<Image>();
			fieldBg.sprite = UiRuntimeSprites.SolidRect;
			fieldBg.type = Image.Type.Simple;
			fieldBg.color = new Color(0.15f, 0.15f, 0.15f, 1f);
			SpzUiThemeOps.ApplyRoundedControlSprite(fieldBg, markEligible: true);
			
			var labelObj2 = new GameObject("Label", typeof(RectTransform));
			labelObj2.transform.SetParent(fieldObj.transform, false);
			var labelRect2 = (RectTransform)labelObj2.transform;
			labelRect2.anchorMin = Vector2.zero;
			labelRect2.anchorMax = Vector2.one;
			labelRect2.sizeDelta = Vector2.zero;
			labelRect2.offsetMin = new Vector2(10, 2);
			labelRect2.offsetMax = new Vector2(-25, -2);
			var labelText2 = labelObj2.AddComponent<TextMeshProUGUI>();
			labelText2.text = options.Count > defaultIndex ? options[defaultIndex] : "";
			labelText2.fontSize = 12;
			labelText2.color = Color.white;
			labelText2.raycastTarget = false;
			ApplyRuntimeTmpFont(labelText2);
			
			var arrowObj = new GameObject("Arrow", typeof(RectTransform));
			arrowObj.transform.SetParent(fieldObj.transform, false);
			var arrowRect = (RectTransform)arrowObj.transform;
			arrowRect.anchorMin = new Vector2(1, 0);
			arrowRect.anchorMax = new Vector2(1, 1);
			arrowRect.sizeDelta = new Vector2(20, 0);
			arrowRect.anchoredPosition = new Vector2(-10, 0);
			var arrowText = arrowObj.AddComponent<TextMeshProUGUI>();
			arrowText.text = "▼";
			arrowText.fontSize = 10;
			arrowText.color = Color.white;
			arrowText.alignment = TextAlignmentOptions.Center;
			arrowText.raycastTarget = false;
			ApplyRuntimeTmpFont(arrowText);
			
			var dropdown = fieldObj.AddComponent<TMP_Dropdown>();
			dropdown.captionText = labelText2;
			BuildDropdownListTemplate(fieldObj, dropdown, options.Count);
			dropdown.options = new List<TMP_Dropdown.OptionData>();
			foreach (var option in options) {
				dropdown.options.Add(new TMP_Dropdown.OptionData(option));
			}
			dropdown.value = defaultIndex;
			dropdown.RefreshShownValue();

			// Clicking the label band (the top half of the row) opens the same list as clicking the
			// field. Note this Button lives on the ROW, not on the field: a second Selectable beside
			// TMP_Dropdown on one GameObject is unsupported and made both fight over the click.
			var rowBtn = dropdownObj.GetComponent<Button>();
			if (rowBtn == null) rowBtn = dropdownObj.AddComponent<Button>();
			rowBtn.targetGraphic = rowBg;
			rowBtn.onClick.AddListener(() => dropdown.Show());
			
			// Update value when selection changes
			dropdown.onValueChanged.AddListener((index) => {
				string elementId = dropdownObj.GetInstanceID().ToString();
				_uiElementValues[elementId] = index;
				if (index >= 0 && index < dropdown.options.Count) {
					labelText2.text = dropdown.options[index].text;
				}
				PersistSpzGoExportAxisOrderIfNeeded(addonId, dropdownObj.transform, label, index);
				SendValueChangeToPython(addonId, elementId, "dropdown", index);
			});
			
			// Register
			string elementId = dropdownObj.GetInstanceID().ToString();
			_uiElementValues[elementId] = defaultIndex;
			_uiElementComponents[elementId] = dropdown;
			
			if (_addonUIElements.ContainsKey(addonId)) {
				_addonUIElements[addonId].Add(dropdownObj);
			}
			SpzUiThemeOps.ApplyToAddonUiRoot(dropdownObj);
			AttachAddonTooltip(dropdownObj, tooltip);
			
			return elementId;
		}

		/// <summary>
		/// Replace a live dropdown's options (saved Multi View Z presets, etc.).
		/// Always keeps at least one entry so TMP_Dropdown has a valid list.
		/// </summary>
		public bool SetDropdownOptions(string elementId, List<string> options, int selectIndex = 0) {
			if (string.IsNullOrEmpty(elementId)) return false;
			TMP_Dropdown dropdown = null;
			if (_uiElementComponents.TryGetValue(elementId, out var registered)) {
				dropdown = registered as TMP_Dropdown;
				if (dropdown != null && !IsLiveUiComponent(dropdown)) {
					_uiElementComponents.Remove(elementId);
					_uiElementValues.Remove(elementId);
					dropdown = null;
				}
			}
			if (dropdown == null) {
				GameObject go = FindUIElement(elementId);
				if (go == null) return false;
				dropdown = go.GetComponent<TMP_Dropdown>();
				if (dropdown == null)
					dropdown = go.GetComponentInChildren<TMP_Dropdown>(true);
			}
			if (dropdown == null) return false;
			if (options == null)
				options = new List<string>();
			var cleaned = new List<string>();
			for (int i = 0; i < options.Count; i++) {
				string s = options[i] != null ? options[i].Trim() : "";
				if (!string.IsNullOrEmpty(s))
					cleaned.Add(s);
			}
			if (cleaned.Count == 0)
				cleaned.Add("(none)");
			dropdown.Hide();
			var field = dropdown.gameObject;
			dropdown.ClearOptions();
			dropdown.AddOptions(cleaned);
			if (dropdown.template == null)
				BuildDropdownListTemplate(field, dropdown, cleaned.Count);
			else
				ResizeDropdownListTemplate(dropdown.template, cleaned.Count);
			// Older refreshes could leave extra inactive Templates (Find skipped them).
			DestroyOrphanDropdownTemplates(field.transform, dropdown.template);
			if (selectIndex < 0 || selectIndex >= cleaned.Count)
				selectIndex = 0;
			dropdown.SetValueWithoutNotify(selectIndex);
			dropdown.RefreshShownValue();
			_uiElementValues[elementId] = selectIndex;
			if (dropdown.captionText != null && selectIndex >= 0 && selectIndex < cleaned.Count)
				dropdown.captionText.text = cleaned[selectIndex];
			return true;
		}

		const float DropdownItemHeight = 26f;
		const float DropdownMaxListHeight = 208f;

		static void ResizeDropdownListTemplate(RectTransform templateRt, int optionCount) {
			if (templateRt == null) return;
			Vector2 size = templateRt.sizeDelta;
			size.y = Mathf.Min(DropdownMaxListHeight, Mathf.Max(1, optionCount) * DropdownItemHeight + 4f);
			templateRt.sizeDelta = size;
		}

		static void DestroyOrphanDropdownTemplates(Transform parent, RectTransform keep) {
			if (parent == null) return;
			for (int i = parent.childCount - 1; i >= 0; i--) {
				Transform c = parent.GetChild(i);
				if (c == null || c.name != "Template") continue;
				if (keep != null && c == keep) continue;
				UnityEngine.Object.DestroyImmediate(c.gameObject);
			}
		}

		/// <summary>
		/// Builds the popup list a <see cref="TMP_Dropdown"/> needs in order to actually be a dropdown.
		/// TMP validates the template strictly — it must contain a child <see cref="Toggle"/> that is not
		/// the template root, whose parent is a RectTransform, with the item label parented under that
		/// toggle — and refuses to open (logging an error on every click) when any of that is missing.
		/// Runtime add-on panels build their widgets in code, so nothing supplies this by default.
		/// </summary>
		void BuildDropdownListTemplate(GameObject fieldObj, TMP_Dropdown dropdown, int optionCount) {
			const float ItemHeight = DropdownItemHeight;
			const float MaxListHeight = DropdownMaxListHeight;

			var templateObj = new GameObject("Template");
			templateObj.transform.SetParent(fieldObj.transform, false);
			var templateRt = templateObj.AddComponent<RectTransform>();
			templateRt.anchorMin = new Vector2(0f, 0f);
			templateRt.anchorMax = new Vector2(1f, 0f);
			templateRt.pivot = new Vector2(0.5f, 1f);
			templateRt.anchoredPosition = new Vector2(0f, 2f);
			templateRt.sizeDelta = new Vector2(0f, Mathf.Min(MaxListHeight, Mathf.Max(1, optionCount) * ItemHeight + 4f));
			var templateBg = templateObj.AddComponent<Image>();
			templateBg.sprite = UiRuntimeSprites.SolidRect;
			templateBg.type = Image.Type.Simple;
			templateBg.color = new Color(0.11f, 0.11f, 0.11f, 1f);

			var viewportObj = new GameObject("Viewport");
			viewportObj.transform.SetParent(templateObj.transform, false);
			var viewportRt = viewportObj.AddComponent<RectTransform>();
			viewportRt.anchorMin = Vector2.zero;
			viewportRt.anchorMax = Vector2.one;
			viewportRt.pivot = new Vector2(0f, 1f);
			viewportRt.sizeDelta = Vector2.zero;
			var viewportImg = viewportObj.AddComponent<Image>();
			viewportImg.sprite = UiRuntimeSprites.SolidRect;
			viewportImg.type = Image.Type.Simple;
			viewportImg.color = new Color(0f, 0f, 0f, 0.004f);
			var viewportMask = viewportObj.AddComponent<Mask>();
			viewportMask.showMaskGraphic = false;

			var contentObj = new GameObject("Content");
			contentObj.transform.SetParent(viewportObj.transform, false);
			var contentRt = contentObj.AddComponent<RectTransform>();
			contentRt.anchorMin = new Vector2(0f, 1f);
			contentRt.anchorMax = new Vector2(1f, 1f);
			contentRt.pivot = new Vector2(0.5f, 1f);
			contentRt.anchoredPosition = Vector2.zero;
			contentRt.sizeDelta = new Vector2(0f, ItemHeight);

			var itemObj = new GameObject("Item");
			itemObj.transform.SetParent(contentObj.transform, false);
			var itemRt = itemObj.AddComponent<RectTransform>();
			itemRt.anchorMin = new Vector2(0f, 0.5f);
			itemRt.anchorMax = new Vector2(1f, 0.5f);
			itemRt.pivot = new Vector2(0.5f, 0.5f);
			itemRt.sizeDelta = new Vector2(0f, ItemHeight);
			var itemToggle = itemObj.AddComponent<Toggle>();

			var itemBgObj = new GameObject("Item Background");
			itemBgObj.transform.SetParent(itemObj.transform, false);
			var itemBgRt = itemBgObj.AddComponent<RectTransform>();
			itemBgRt.anchorMin = Vector2.zero;
			itemBgRt.anchorMax = Vector2.one;
			itemBgRt.sizeDelta = Vector2.zero;
			var itemBgImg = itemBgObj.AddComponent<Image>();
			itemBgImg.sprite = UiRuntimeSprites.SolidRect;
			itemBgImg.type = Image.Type.Simple;
			itemBgImg.color = new Color(0.15f, 0.15f, 0.15f, 1f);

			var itemCheckObj = new GameObject("Item Checkmark");
			itemCheckObj.transform.SetParent(itemObj.transform, false);
			var itemCheckRt = itemCheckObj.AddComponent<RectTransform>();
			itemCheckRt.anchorMin = Vector2.zero;
			itemCheckRt.anchorMax = Vector2.one;
			itemCheckRt.sizeDelta = Vector2.zero;
			var itemCheckImg = itemCheckObj.AddComponent<Image>();
			itemCheckImg.sprite = UiRuntimeSprites.SolidRect;
			itemCheckImg.type = Image.Type.Simple;
			itemCheckImg.color = new Color(0.20f, 0.40f, 0.70f, 1f);

			// Label last so it draws over the selection fill.
			var itemLabelObj = new GameObject("Item Label");
			itemLabelObj.transform.SetParent(itemObj.transform, false);
			var itemLabelRt = itemLabelObj.AddComponent<RectTransform>();
			itemLabelRt.anchorMin = Vector2.zero;
			itemLabelRt.anchorMax = Vector2.one;
			itemLabelRt.sizeDelta = Vector2.zero;
			itemLabelRt.offsetMin = new Vector2(10f, 1f);
			itemLabelRt.offsetMax = new Vector2(-10f, -1f);
			var itemLabelTmp = itemLabelObj.AddComponent<TextMeshProUGUI>();
			itemLabelTmp.text = "Option";
			itemLabelTmp.fontSize = 12;
			itemLabelTmp.color = Color.white;
			itemLabelTmp.alignment = TextAlignmentOptions.Left;
			itemLabelTmp.raycastTarget = false;
			ApplyRuntimeTmpFont(itemLabelTmp);

			// graphic before isOn, so the fill's alpha matches the state it is given (see AddToggle).
			itemToggle.targetGraphic = itemBgImg;
			itemToggle.graphic = itemCheckImg;
			itemToggle.isOn = false;
			itemCheckImg.canvasRenderer.SetAlpha(0f);

			var scroll = templateObj.AddComponent<ScrollRect>();
			scroll.content = contentRt;
			scroll.viewport = viewportRt;
			scroll.horizontal = false;
			scroll.vertical = true;
			scroll.movementType = ScrollRect.MovementType.Clamped;
			scroll.scrollSensitivity = 18f;

			// TMP re-activates the template while it builds the popup and hides it again afterwards;
			// leaving it active here would park an empty list box permanently under the field.
			templateObj.SetActive(false);

			dropdown.template = templateRt;
			dropdown.itemText = itemLabelTmp;
			dropdown.itemImage = null;
		}

		/// <summary>
		/// Axis picks inside a host section belong to that host (spz-go-multi-dcc R15) and are pushed
		/// into the shared basis only when that host actually runs a transfer. A pick made on a panel
		/// with no sections is still the shared basis, so older layouts keep working.
		/// </summary>
		static void PersistSpzGoExportAxisOrderIfNeeded(string addonId, Transform widget, string label, int index) {
			if (!string.Equals(addonId, StableProjectorzGoAddonId, StringComparison.Ordinal)) return;
			string hostId = SpzGoHostSection.HostIdForWidget(widget);
			if (string.Equals(label, ExportAxisSettings.AxisOrderLabel, StringComparison.Ordinal)) {
				if (hostId != null) SpzGoHostPrefs.SetAxisOrderIndex(hostId, index);
				else ExportAxisSettings.SetAxisOrderIndex(index);
			} else if (string.Equals(label, ExportAxisSettings.FlipLabel, StringComparison.Ordinal)) {
				if (hostId != null) SpzGoHostPrefs.SetFlipIndex(hostId, index);
				else ExportAxisSettings.SetFlipIndex(index);
			}
		}
		
		/// <summary>
		/// Gets the value of a UI element
		/// </summary>
		public object GetUIElementValue(string elementId) {
			if (string.IsNullOrEmpty(elementId))
				return null;
			Component component = null;
			if (_uiElementComponents.TryGetValue(elementId, out component) && !IsLiveUiComponent(component)) {
				_uiElementComponents.Remove(elementId);
				_uiElementValues.Remove(elementId);
				component = null;
			}
			// Live widget is source of truth — cache can lag IME / SetIsOnWithoutNotify / scroll reparent.
			if (component is Slider slider)
				return slider.value;
			if (component is TMP_InputField inputField)
				return inputField.text ?? "";
			if (component is Toggle toggle)
				return toggle.isOn;
			if (component is TMP_Dropdown dropdown)
				return dropdown.value;
			if (component is Button) {
				var tmp = component.GetComponentInChildren<TextMeshProUGUI>(true);
				if (tmp != null)
					return tmp.text ?? "";
			}
			if (_uiElementValues.TryGetValue(elementId, out var cached))
				return cached;
			return null;
		}
		
		/// <summary>
		/// Sets a panel text row created as <c>TextInput_{label}</c> (Cryptomatte Object IDs while packing).
		/// </summary>
		public bool TrySetTextInputByLabel(string addonId, string label, string text) {
			if (string.IsNullOrEmpty(addonId) || string.IsNullOrEmpty(label) || text == null) return false;
			string goName = "TextInput_" + label;
			TMP_InputField field = null;
			if (_addonUIElements.TryGetValue(addonId, out var list) && list != null) {
				for (int i = 0; i < list.Count; i++) {
					GameObject go = list[i];
					if (go == null) continue;
					Transform[] all = go.GetComponentsInChildren<Transform>(true);
					for (int t = 0; t < all.Length; t++) {
						if (all[t] == null || all[t].name != goName) continue;
						field = all[t].GetComponentInChildren<TMP_InputField>(true);
						if (field != null) break;
					}
					if (field != null) break;
				}
			}
			if (field == null) {
				GameObject panel = FindUIElement(addonId);
				if (panel != null) {
					Transform[] all = panel.GetComponentsInChildren<Transform>(true);
					for (int t = 0; t < all.Length; t++) {
						if (all[t] == null || all[t].name != goName) continue;
						field = all[t].GetComponentInChildren<TMP_InputField>(true);
						if (field != null) break;
					}
				}
			}
			if (field == null) return false;
			field.text = text;
			var grow = field.GetComponentInParent<AddonGrowTextField>();
			if (grow != null)
				grow.Refit();
			foreach (var kv in _uiElementComponents) {
				if (!ReferenceEquals(kv.Value, field)) continue;
				_uiElementValues[kv.Key] = text;
				break;
			}
			return true;
		}

		/// <summary>
		/// Sets the value of a UI element (with type safety)
		/// </summary>
		public bool SetUIElementValue(string elementId, object value) {
			if (string.IsNullOrEmpty(elementId) || !_uiElementComponents.ContainsKey(elementId)) return false;
			if (value == null) return false;
			
			var component = _uiElementComponents[elementId];
			if (!IsLiveUiComponent(component)) {
				_uiElementComponents.Remove(elementId);
				_uiElementValues.Remove(elementId);
				return false;
			}
			
			try {
				if (component is Slider slider) {
					// Type safety: Only accept numeric types
					if (!(value is float || value is int || value is double)) {
						UnityEngine.Debug.LogWarning($"[AddonUI_MGR] Cannot set non-numeric value to slider: {value.GetType()}");
						return false;
					}
					float floatValue = Convert.ToSingle(value);
					// Clamp to slider's min/max range
					floatValue = Mathf.Clamp(floatValue, slider.minValue, slider.maxValue);
					slider.value = floatValue;
					_uiElementValues[elementId] = slider.value;
					return true;
				} else if (component is TMP_InputField inputField) {
					// Type safety: Convert to string
					inputField.text = value.ToString();
					_uiElementValues[elementId] = inputField.text;
					return true;
				} else if (component is TMP_Dropdown dropdown) {
					// Type safety: integer index (also accept whole-number floats from JSON leftovers).
					int intValue;
					if (value is int || value is short || value is byte)
						intValue = Convert.ToInt32(value);
					else if (value is float f && Mathf.Approximately(f, Mathf.Round(f)))
						intValue = Mathf.RoundToInt(f);
					else if (value is double d && Math.Abs(d - Math.Round(d)) < 1e-6)
						intValue = (int)Math.Round(d);
					else {
						UnityEngine.Debug.LogWarning($"[AddonUI_MGR] Cannot set non-integer value to dropdown: {value.GetType()}");
						return false;
					}
					// Edge case: out-of-range must fail (not clamp) — clamping looked like success to Python set_value.
					if (dropdown.options == null || dropdown.options.Count == 0) {
						UnityEngine.Debug.LogWarning($"[AddonUI_MGR] Dropdown has no options; rejecting index {intValue}");
						return false;
					}
					if (intValue < 0 || intValue >= dropdown.options.Count) {
						UnityEngine.Debug.LogWarning($"[AddonUI_MGR] Dropdown index {intValue} out of range [0-{dropdown.options.Count-1}], rejecting");
						return false;
					}
					dropdown.value = intValue;
					_uiElementValues[elementId] = dropdown.value;
					return true;
				} else if (component is Button) {
					var tmp = component.GetComponentInChildren<TextMeshProUGUI>(true);
					if (tmp == null)
						return false;
					tmp.text = value.ToString();
					_uiElementValues[elementId] = tmp.text;
					return true;
				} else if (component is Toggle toggle) {
					// Accept bool, int, whole-number float/double 0/1 (JSON leftovers), or parseable string.
					bool on;
					if (value is bool b)
						on = b;
					else if (value is int i)
						on = i != 0;
					else if (value is float f && Mathf.Approximately(f, Mathf.Round(f)))
						on = Mathf.RoundToInt(f) != 0;
					else if (value is double d && Math.Abs(d - Math.Round(d)) < 1e-6)
						on = (int)Math.Round(d) != 0;
					else if (!bool.TryParse(value.ToString(), out on)) {
						UnityEngine.Debug.LogWarning($"[AddonUI_MGR] Cannot set non-bool value to toggle: {value.GetType()}");
						return false;
					}
					toggle.isOn = on;
					_uiElementValues[elementId] = toggle.isOn;
					return true;
				}
			} catch (Exception e) {
				UnityEngine.Debug.LogError($"[AddonUI_MGR] Error setting UI element value: {e.Message}");
				return false;
			}
			
			return false;
		}
		
		/// <summary>
		/// Builds POST body for /notify_value_change (Unity widget → Python).
		/// </summary>
		public static string BuildNotifyValueChangeRequestBody(string addonId, string elementId, string elementType, object value) {
			string valueJson = JsonConvert.SerializeObject(value);
			return $"{{\"addon_id\":\"{JsonEscape(addonId)}\",\"element_id\":\"{JsonEscape(elementId)}\",\"element_type\":\"{JsonEscape(elementType)}\",\"value\":{valueJson}}}";
		}

		/// <summary>
		/// Text fields notify after typing pauses. Each character used to open an 8s HTTP
		/// call, and a long Subject filled the add-on server so map clicks timed out.
		/// The value itself is already in <see cref="_uiElementValues"/> for the next read.
		/// </summary>
		void QueueTextValueNotify(string addonId, string elementId) {
			if (!Application.isPlaying || !isActiveAndEnabled) {
				_uiElementValues.TryGetValue(elementId, out object immediate);
				SendValueChangeToPython(addonId, elementId, "text", immediate);
				return;
			}
			if (_textNotifyDebounce.TryGetValue(elementId, out Coroutine running) && running != null)
				StopCoroutine(running);
			_textNotifyDebounce[elementId] = StartCoroutine(CoDebouncedTextNotify(addonId, elementId));
		}

		IEnumerator CoDebouncedTextNotify(string addonId, string elementId) {
			yield return new WaitForSecondsRealtime(TextNotifyDebounceSeconds);
			_textNotifyDebounce.Remove(elementId);
			if (Addon_MGR.IsAddonApiShuttingDown())
				yield break;
			if (!_uiElementValues.TryGetValue(elementId, out object value))
				yield break;
			SendValueChangeToPython(addonId, elementId, "text", value);
		}

		void CancelTextNotify(string elementId) {
			if (string.IsNullOrEmpty(elementId)) return;
			if (!_textNotifyDebounce.TryGetValue(elementId, out Coroutine running))
				return;
			if (running != null)
				StopCoroutine(running);
			_textNotifyDebounce.Remove(elementId);
		}

		void SendValueChangeToPython(string addonId, string elementId, string elementType, object value) {
			if (Addon_MGR.IsAddonApiShuttingDown()) {
				UnityEngine.Debug.Log($"[AddonUI_MGR] Skipping value change during shutdown: {addonId}.{elementId}");
				return;
			}
			StartCoroutine(SendValueChangeToPythonCrtn(addonId, elementId, elementType, value));
		}

		IEnumerator SendValueChangeToPythonCrtn(string addonId, string elementId, string elementType, object value) {
			if (Addon_MGR.IsAddonApiShuttingDown())
				yield break;
			int port = Addon_MGR.instance != null ? Addon_MGR.instance.GetHttpServerPort() : 5557;
			string url = $"http://127.0.0.1:{port}/notify_value_change";
			string body = BuildNotifyValueChangeRequestBody(addonId, elementId, elementType, value);
			using (var req = new UnityWebRequest(url, "POST")) {
				req.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(body));
				req.downloadHandler = new DownloadHandlerBuffer();
				req.SetRequestHeader("Content-Type", "application/json");
				req.timeout = 8;
				yield return req.SendWebRequest();
				if (req.result != UnityWebRequest.Result.Success) {
					UnityEngine.Debug.LogWarning($"[AddonUI_MGR] notify_value_change failed: {req.error} ({addonId}.{elementId})");
					yield break;
				}
				bool ok = false;
				try {
					var json = JObject.Parse(req.downloadHandler?.text ?? "{}");
					ok = json["success"]?.Value<bool>() ?? false;
				} catch {
					// Response not valid JSON or missing success
				}
				if (!ok)
					UnityEngine.Debug.LogWarning($"[AddonUI_MGR] notify_value_change rejected: {addonId}.{elementId}");
			}
		}

		/// <summary>
		/// Destroys all UI elements for an add-on
		/// </summary>
		public void DestroyAddonUI(string addonId) {
			if (string.IsNullOrEmpty(addonId)) return;
			// Match Python NomadThemeSPZ.unregister(): drop active/orphan preset when the owner unloads.
			CleanupNomadThemeOwnershipIfNeeded(addonId);
			// Drop parking-lot bookkeeping first so migrate cannot reparent a dying panel.
			for (int i = _parkedForRibbon.Count - 1; i >= 0; i--) {
				ParkedPanel parked = _parkedForRibbon[i];
				if (parked == null
				    || string.Equals(parked.addonId, addonId, StringComparison.Ordinal)
				    || parked.panel == null) {
					_parkedForRibbon.RemoveAt(i);
				}
			}
			DestroyOrphanFallbackPanelsForAddon(addonId);

			// Always strip this add-on's callbacks, even if panel roots were already gone.
			var keysToRemove = new List<string>();
			foreach (var key in _buttonCallbacks.Keys) {
				if (IsCallbackOwnedByAddon(key, addonId))
					keysToRemove.Add(key);
			}
			foreach (var key in keysToRemove)
				_buttonCallbacks.Remove(key);

			if (!_addonUIElements.ContainsKey(addonId)) return;
			
			foreach (var element in _addonUIElements[addonId]) {
				if (element != null) {
					// Remove cached values/components for this element and all descendants.
					var transforms = element.GetComponentsInChildren<Transform>(true);
					for (int i = 0; i < transforms.Length; i++) {
						var t = transforms[i];
						if (t == null) continue;
						string id = t.gameObject.GetInstanceID().ToString();
						CancelTextNotify(id);
						_uiElementValues.Remove(id);
						_uiElementComponents.Remove(id);
						ReleaseArtIconSprite(id);
						ReleaseLiveDepth(id);
					}
					Destroy(element);
				}
			}
			
			_addonUIElements.Remove(addonId);
		}

		/// <summary>
		/// Native Apply can leave <c>nomad-inspired</c> registered/active after HTTP unregister never runs.
		/// </summary>
		void CleanupNomadThemeOwnershipIfNeeded(string addonId) {
			if (!string.Equals(addonId, NomadThemeAddonId, StringComparison.Ordinal))
				return;
			if (string.Equals(SpzUiThemeOps.ActiveThemeId, NomadThemeId, StringComparison.Ordinal)) {
				SpzUiThemeOps.ResetTheme();
				RestoreNomadSkyboxNative();
			} else if (_nomadSkyboxCaptured) {
				// Theme already reset elsewhere; still undo compose if we had captured.
				RestoreNomadSkyboxNative();
			}
			SpzUiThemeOps.TryUnregisterTheme(NomadThemeId, out _);
			_nomadFontScaleSliderId = null;
			_nomadSpacingScaleSliderId = null;
		}

		/// <summary>
		/// Callback ids are <c>{addonId}_{callbackName}</c>. A naive StartsWith(addonId+"_")
		/// also matches longer ids (e.g. addon <c>X</c> vs <c>X_Extra</c>).
		/// </summary>
		bool IsCallbackOwnedByAddon(string callbackId, string addonId) {
			if (string.IsNullOrEmpty(callbackId) || string.IsNullOrEmpty(addonId))
				return false;
			if (!callbackId.StartsWith(addonId + "_", StringComparison.Ordinal))
				return false;
			foreach (var otherId in _addonUIElements.Keys) {
				if (string.IsNullOrEmpty(otherId) || otherId.Length <= addonId.Length)
					continue;
				if (callbackId.StartsWith(otherId + "_", StringComparison.Ordinal))
					return false;
			}
			if (Addon_MGR.instance != null) {
				foreach (var kvp in Addon_MGR.instance.GetAddons()) {
					string otherId = kvp.Key;
					if (string.IsNullOrEmpty(otherId) || otherId.Length <= addonId.Length)
						continue;
					if (callbackId.StartsWith(otherId + "_", StringComparison.Ordinal))
						return false;
				}
			}
			return true;
		}

		/// <summary>
		/// True when <paramref name="goName"/> is this addon's panel for <paramref name="title"/>
		/// (exact name or longest-prefix parse). Does not treat <c>Foo</c> as matching <c>Foo_Bar</c>.
		/// </summary>
		bool IsExactAddonPanelChild(string goName, string addonId, string title, string expectedPanelName) {
			if (string.IsNullOrEmpty(goName) || string.IsNullOrEmpty(addonId)) return false;
			if (string.Equals(goName, expectedPanelName, StringComparison.Ordinal)
			    || string.Equals(goName, "AddonPanel_" + addonId, StringComparison.Ordinal))
				return true;
			if (!TryParseAddonPanelName(goName, out string parsedId, out string parsedTitle))
				return false;
			return string.Equals(parsedId, addonId, StringComparison.Ordinal)
			       && string.Equals(parsedTitle, title, StringComparison.Ordinal);
		}

		/// <summary>True if <paramref name="goName"/> is any panel belonging to <paramref name="addonId"/> (longest-prefix safe).</summary>
		public bool IsAddonPanelOwnedBy(string goName, string addonId) {
			if (string.IsNullOrEmpty(goName) || string.IsNullOrEmpty(addonId)) return false;
			if (string.Equals(goName, "AddonPanel_" + addonId, StringComparison.Ordinal))
				return true;
			return TryParseAddonPanelName(goName, out string parsedId, out _)
			       && string.Equals(parsedId, addonId, StringComparison.Ordinal);
		}

		/// <summary>
		/// Reload/adopt: drop leftover widgets (and value-map ids) then restore a Title so
		/// Python register() can re-add Subject/LoRA from current settings.json.
		/// </summary>
		void RecycleAddonPanelForPythonRebuild(GameObject go, string title) {
			if (go == null) return;
			ClearAddonPanelChildren(go.transform);
			var reuseTitle = go.GetComponentInChildren<TextMeshProUGUI>(true);
			if (reuseTitle != null) {
				reuseTitle.text = title;
				if (reuseTitle.GetComponent<LayoutElement>() == null) {
					var titleLe = reuseTitle.gameObject.AddComponent<LayoutElement>();
					titleLe.preferredHeight = ProjectUiScale.Space(3);
					titleLe.minHeight = ProjectUiScale.Space(2);
					titleLe.flexibleWidth = 1f;
				}
			} else {
				var titleObj = new GameObject("Title");
				titleObj.transform.SetParent(go.transform, false);
				var titleLe = titleObj.AddComponent<LayoutElement>();
				titleLe.preferredHeight = ProjectUiScale.Space(3);
				titleLe.minHeight = ProjectUiScale.Space(2);
				titleLe.flexibleWidth = 1f;
				reuseTitle = titleObj.AddComponent<TextMeshProUGUI>();
				reuseTitle.text = title;
				reuseTitle.fontSize = 18;
				reuseTitle.overflowMode = TextOverflowModes.Ellipsis;
				ApplyRuntimeTmpFont(reuseTitle);
			}
		}

		/// <summary>
		/// Destroys panel widgets for reload/reuse and drops their get/set_value map entries.
		/// Without the map scrub, Python still reads ghost values and set_value can hit destroyed components.
		/// </summary>
		void ClearAddonPanelChildren(Transform panelRoot) {
			if (panelRoot == null) return;
			for (int i = panelRoot.childCount - 1; i >= 0; i--) {
				var c = panelRoot.GetChild(i);
				if (c == null) continue;
				PurgeUiElementMapsUnder(c);
				// DestroyImmediate so same-frame create_panel/add_* does not see leftover Title/widgets.
				UnityEngine.Object.DestroyImmediate(c.gameObject);
			}
		}

		void PurgeUiElementMapsUnder(Transform root) {
			if (root == null) return;
			var transforms = root.GetComponentsInChildren<Transform>(true);
			for (int i = 0; i < transforms.Length; i++) {
				var t = transforms[i];
				if (t == null) continue;
				string id = t.gameObject.GetInstanceID().ToString();
				CancelTextNotify(id);
				_uiElementValues.Remove(id);
				_uiElementComponents.Remove(id);
				ReleaseArtIconSprite(id);
				ReleaseLiveDepth(id);
				if (string.Equals(id, _nomadFontScaleSliderId, StringComparison.Ordinal))
					_nomadFontScaleSliderId = null;
				if (string.Equals(id, _nomadSpacingScaleSliderId, StringComparison.Ordinal))
					_nomadSpacingScaleSliderId = null;
			}
		}

		static bool IsLiveUiComponent(Component c) {
			return c != null && !ReferenceEquals(c, null) && c;
		}

		/// <summary>Panels parented to the floating fallback root (when the command ribbon was unavailable at create time) are not always in <see cref="CommandRibbon_UI"/> maps; remove strays when unloading.</summary>
		void DestroyOrphanFallbackPanelsForAddon(string addonId) {
			DestroyAddonPanelChildrenForId(_addonPanelsParent, addonId);
			// Parking may differ from the current _addonPanelsParent if the ribbon later took over the field.
			var parkingGo = GameObject.Find("AddonPanelsParking");
			if (parkingGo != null) {
				var parkingRt = parkingGo.transform as RectTransform;
				if (parkingRt != null && parkingRt != _addonPanelsParent)
					DestroyAddonPanelChildrenForId(parkingRt, addonId);
			}
		}

		void DestroyAddonPanelChildrenForId(RectTransform parent, string addonId) {
			if (parent == null || string.IsNullOrEmpty(addonId)) return;
			for (int i = parent.childCount - 1; i >= 0; i--) {
				var c = parent.GetChild(i);
				if (c == null) continue;
				bool match = string.Equals(c.name, "AddonPanel_" + addonId, StringComparison.Ordinal);
				if (!match && TryParseAddonPanelName(c.name, out string parsedId, out _)
				    && string.Equals(parsedId, addonId, StringComparison.Ordinal))
					match = true;
				if (match)
					Destroy(c.gameObject);
			}
		}
	}
}
