using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace spz {

	/// <summary>
	/// Validated runtime theme tokens for add-on UI (colors + scale multipliers).
	/// Core UI may opt in by reading tokens or subscribing to <see cref="ThemeChanged"/>;
	/// this class never scans arbitrary scene UI.
	/// </summary>
	public static partial class SpzUiThemeOps {

		public const string DefaultThemeId = "stableprojectorz-default";
		public const string ThemeApiVersion = "1.18";
		const int kMaxThemeIdChars = 64;
		const int kMaxLabelChars = 128;
		const int kMaxRegisteredThemes = 32;
		public const float ScaleTokenMin = 0.75f;
		public const float ScaleTokenMax = 1.5f;
		public const float CornerRadiusMin = 0f;
		public const float CornerRadiusMax = 12f;
		public const float DefaultCornerRadius = 6f;
		public const float PanelWidthMin = 180f;
		public const float PanelWidthMax = 400f;
		public const float DefaultPanelWidth = 220f;
		public const float PanelAlphaMin = 0.5f;
		public const float PanelAlphaMax = 1f;
		public const float DefaultPanelAlpha = 1f;
		public const float RibbonIconOnlyMin = 0f;
		public const float RibbonIconOnlyMax = 1f;
		public const float DefaultRibbonIconOnly = 0f;
		/// <summary>Add-on scroll track stays see-through so it does not hide the panel behind it.</summary>
		public const float AddonScrollbarTrackAlpha = 0.32f;
		/// <summary>Thumb stays grabbable while the controls beside it stay readable.</summary>
		public const float AddonScrollbarHandleAlpha = 0.55f;

		const string PrefsActiveThemeId = "SpzUiTheme.ActiveThemeId";
		const string PrefsActiveTokensJson = "SpzUiTheme.ActiveTokensJson";
		static bool _suppressPersist;

		static readonly string[] ReservedTokenNames = { };

		sealed class ThemePreset {
			public string id;
			public string label;
			public string owner;
			public ThemeTokens tokens;
		}

		public sealed class ThemeTokens {
			public Color panelBg;
			public Color controlBg;
			public Color fieldBg;
			public Color accent;
			public Color textPrimary;
			public Color textMuted;
			public Color handle;
			public Color success;
			public Color danger;
			public Color border;
			public Color tabActive;
			public Color selection;
			public Color iconTint;
			public float fontScale = 1f;
			public float spacingScale = 1f;
			public float cornerRadius = DefaultCornerRadius;
			public float panelWidth = DefaultPanelWidth;
			public float panelAlpha = DefaultPanelAlpha;
			public float ribbonIconOnly = DefaultRibbonIconOnly;

			public ThemeTokens Clone() {
				return (ThemeTokens)MemberwiseClone();
			}
		}

		static readonly ThemeTokens Defaults = new ThemeTokens {
			panelBg = new Color(0.2f, 0.2f, 0.2f, 0.8f),
			controlBg = new Color(0.3f, 0.3f, 0.3f, 1f),
			fieldBg = new Color(0.15f, 0.15f, 0.15f, 1f),
			accent = new Color(0.3f, 0.6f, 1f, 1f),
			textPrimary = Color.white,
			textMuted = new Color(0.5f, 0.5f, 0.5f, 1f),
			handle = Color.white,
			success = new Color(0.133f, 0.773f, 0.369f, 1f),   // #22C55E
			danger = new Color(0.937f, 0.267f, 0.267f, 1f),    // #EF4444
			border = new Color(1f, 1f, 1f, 0.08f),             // #FFFFFF14
			tabActive = new Color(0.329f, 0.329f, 0.329f, 1f), // #545454
			selection = new Color(0.231f, 0.510f, 0.965f, 1f), // #3B82F6
			iconTint = new Color(0.5f, 0.5f, 0.5f, 1f),
			fontScale = 1f,
			spacingScale = 1f,
			cornerRadius = DefaultCornerRadius,
			panelWidth = DefaultPanelWidth,
			panelAlpha = DefaultPanelAlpha,
			ribbonIconOnly = DefaultRibbonIconOnly,
		};

		static ThemeTokens _active = Defaults.Clone();
		static string _activeThemeId = DefaultThemeId;
		static readonly Dictionary<string, ThemePreset> RegisteredThemes =
			new Dictionary<string, ThemePreset>(StringComparer.Ordinal);

		public static event Action ThemeChanged;

		public static string ActiveThemeId => _activeThemeId;
		public static ThemeTokens Active => _active.Clone();

		/// <summary>True when the builtin SPZ palette id is active.</summary>
		public static bool IsBuiltinDefaultActive =>
			string.Equals(_activeThemeId, DefaultThemeId, StringComparison.Ordinal);

		/// <summary>
		/// Bound core chrome may retint only when a non-builtin theme is active.
		/// Authored SPZ colors stay until Nomad/custom Apply — addon theme vs permanent UI boundary.
		/// <para><b>Silo contract:</b> every chrome mutator must no-op or restore when this is false;
		/// snapshot authored fields <i>before</i> first Nomad write; leave via <see cref="RestoreBoundChromeUnder"/>.
		/// Regression: <c>NomadThemeSiloContractTests</c> + <c>.cursor/rules/nomad-theme-silo.mdc</c>.</para>
		/// </summary>
		public static bool ShouldRecolorBoundChrome => !IsBuiltinDefaultActive;

		/// <summary>True when <c>ribbon_icon_only</c> ≥ 0.5 (CommandRibbon strip hides labels, enlarges line icons).</summary>
		public static bool RibbonIconOnlyActive =>
			_active.ribbonIconOnly >= 0.5f;

		static readonly Dictionary<int, Color> AuthoredGraphicColors =
			new Dictionary<int, Color>();
		static readonly Dictionary<int, ColorBlock> AuthoredColorBlocks =
			new Dictionary<int, ColorBlock>();
		static readonly Dictionary<int, float> AuthoredPixelsPerUnit =
			new Dictionary<int, float>();
		static readonly Dictionary<int, bool> AuthoredGraphicRaycasts =
			new Dictionary<int, bool>();
		/// <summary>
		/// Prefab Selectables often ship <c>targetGraphic == null</c>. EnsureHitFace wires a face;
		/// leave must restore the authored reference (including null) after destroying synthetics.
		/// </summary>
		static readonly Dictionary<int, Graphic> AuthoredTargetGraphics =
			new Dictionary<int, Graphic>();

		/// <summary>Domain art (RawImage / art-icon preview) — do not snapshot or restore BoundChrome.</summary>
		static bool IsSkipThemedGraphic(Graphic graphic) {
			if (graphic == null) return false;
			var tag = graphic.GetComponent<SpzUiThemeRoleTag>();
			return tag != null && tag.role == SpzUiThemeRole.Skip;
		}

		static void SnapshotAuthoredGraphic(Graphic graphic) {
			if (graphic == null) return;
			int id = graphic.GetInstanceID();
			if (!AuthoredGraphicColors.ContainsKey(id))
				AuthoredGraphicColors[id] = graphic.color;
			if (!AuthoredGraphicRaycasts.ContainsKey(id))
				AuthoredGraphicRaycasts[id] = graphic.raycastTarget;
		}

		/// <summary>Public snapshot so ClearStrip / launcher paths can unwind Image raycasts on Restore SPZ.</summary>
		public static void SnapshotAuthoredGraphicForTheme(Graphic graphic) => SnapshotAuthoredGraphic(graphic);

		/// <summary>
		/// Overwrite BoundChrome leave color (first-write snapshot only is wrong when leave recolors
		/// runtime docks that were snapshotted under Nomad, e.g. FULL/SRN → Gen Art black).
		/// </summary>
		public static void ResnapshotAuthoredGraphicColor(Graphic graphic) {
			if (graphic == null) return;
			AuthoredGraphicColors[graphic.GetInstanceID()] = graphic.color;
		}

		/// <summary>Read first-write authored color when present (e.g. Gen Art peach before Nomad grey).</summary>
		public static bool TryGetAuthoredGraphicColor(Graphic graphic, out Color color) {
			color = default;
			if (graphic == null) return false;
			return AuthoredGraphicColors.TryGetValue(graphic.GetInstanceID(), out color);
		}

		static void SnapshotAuthoredPixelsPerUnit(Image image) {
			if (image == null) return;
			int id = image.GetInstanceID();
			if (!AuthoredPixelsPerUnit.ContainsKey(id))
				AuthoredPixelsPerUnit[id] = image.pixelsPerUnitMultiplier;
		}

		/// <summary>Snapshots Selectable ColorBlock once so Restore SPZ can unwind accent hover/press tints.</summary>
		public static void SnapshotAuthoredColorBlock(Selectable selectable) {
			if (selectable == null) return;
			int id = selectable.GetInstanceID();
			if (!AuthoredColorBlocks.ContainsKey(id))
				AuthoredColorBlocks[id] = selectable.colors;
		}

		/// <summary>Restores a graphic's pre-theme color when snapshotted; no-op otherwise.</summary>
		public static void RestoreAuthoredGraphic(Graphic graphic) {
			if (graphic == null) return;
			int id = graphic.GetInstanceID();
			if (AuthoredGraphicColors.TryGetValue(id, out Color c))
				graphic.color = c;
			if (AuthoredGraphicRaycasts.TryGetValue(id, out bool ray))
				graphic.raycastTarget = ray;
			if (graphic is Image img && AuthoredPixelsPerUnit.TryGetValue(id, out float ppu))
				img.pixelsPerUnitMultiplier = ppu;
			if (graphic is TMP_Text tmp)
				RestoreNomadTypography(tmp);
		}

		/// <summary>Restores Selectable ColorBlock snapshotted before Nomad accent tinting.</summary>
		public static void RestoreAuthoredColorBlock(Selectable selectable) {
			if (selectable == null) return;
			if (AuthoredColorBlocks.TryGetValue(selectable.GetInstanceID(), out ColorBlock block))
				selectable.colors = block;
		}

		/// <summary>
		/// First-call snapshot of Selectable.targetGraphic (may be null) before Nomad wiring.
		/// Self-silos: capturing while builtin default is active would record a synthetic Nomad
		/// HitFace as the "authored" graphic, and that baked value then survives Restore SPZ.
		/// Both call paths already run under Nomad only; this is the hard backstop.
		/// </summary>
		public static void SnapshotAuthoredTargetGraphic(Selectable selectable) {
			if (selectable == null) return;
			if (!ShouldRecolorBoundChrome) return;
			int id = selectable.GetInstanceID();
			if (!AuthoredTargetGraphics.ContainsKey(id))
				AuthoredTargetGraphics[id] = selectable.targetGraphic;
		}

		/// <summary>Restores authored targetGraphic after synthetic HitFace teardown (null is valid).</summary>
		public static void RestoreAuthoredTargetGraphic(Selectable selectable) {
			if (selectable == null) return;
			if (AuthoredTargetGraphics.TryGetValue(selectable.GetInstanceID(), out Graphic g))
				selectable.targetGraphic = g;
		}

		/// <summary>
		/// Full BoundChrome unwind under a root (line icons, rounded/flat sprites, colors, ColorBlocks, slider thumbs).
		/// Call from ThemeChanged leave paths so Restore SPZ does not leave Nomad holdovers.
		/// </summary>
		public static void RestoreBoundChromeUnder(Transform root) {
			if (root == null) return;
			RestoreControlLineIconsUnder(root);
			RestoreRoundedControlSpritesUnder(root);
			RestoreSliderHandleLayoutsUnder(root);
			RestoreToolFaceLayoutsUnder(root);
			RestorePanelWidthsUnder(root);
			RemoveSyntheticHitFacesUnder(root);
			foreach (var g in root.GetComponentsInChildren<Graphic>(true)) {
				if (IsSkipThemedGraphic(g))
					continue;
				RestoreAuthoredGraphic(g);
			}
			foreach (var s in root.GetComponentsInChildren<Selectable>(true))
				RestoreAuthoredColorBlock(s);
			foreach (var tmp in root.GetComponentsInChildren<TMP_Text>(true)) {
				if (tmp == null) continue;
				// Typography unwind is also invoked via RestoreAuthoredGraphic above; call again so
				// labels that never snapshotted Graphic color still drop Nomad tracking/font/outline.
				RestoreNomadTypography(tmp);
				var fontTag = tmp.GetComponent<SpzUiThemeDesignFontPt>();
				if (fontTag != null && fontTag.designPt > 0.05f)
					tmp.fontSize = fontTag.designPt;
			}
			// Spacing/padding scale must unwind with Restore SPZ (shape/align litmus — not tint alone).
			RefreshScaledLayoutGroupsUnder(root);
		}

		/// <summary>
		/// Destroy runtime-only <c>BoundChromeHitFace</c> / strip <c>TabBg</c> faces tagged as synthetic.
		/// Leave must not keep invisible hit planes after Restore SPZ (gen dials / ribbon tabs litmus).
		/// </summary>
		static void RemoveSyntheticHitFacesUnder(Transform root) {
			if (root == null) return;
			var tags = root.GetComponentsInChildren<SpzUiThemeSyntheticHitFace>(true);
			for (int i = tags.Length - 1; i >= 0; i--) {
				var tag = tags[i];
				if (tag == null) continue;
				var face = tag.GetComponent<Graphic>();
				var sel = tag.GetComponentInParent<Selectable>(true);
				if (sel != null && face != null && ReferenceEquals(sel.targetGraphic, face)) {
					// Do not leave targetGraphic=null forever — restore authored (often null for TMP-hit tabs).
					RestoreAuthoredTargetGraphic(sel);
					if (ReferenceEquals(sel.targetGraphic, face))
						sel.targetGraphic = null;
				}
				var go = tag.gameObject;
				if (Application.isPlaying)
					UnityEngine.Object.Destroy(go);
				else
					UnityEngine.Object.DestroyImmediate(go);
			}
		}

		/// <summary>
		/// Settings-style checkbox: flat face + keep Toggle.graphic glyph (tinted success).
		/// Use for menus / ON-OFF rows. Tool cells that use bevel plates as selection should hide separately.
		/// </summary>
		public static void ThemeCheckboxToggle(Toggle toggle, Color face, Color accent, Color checkSuccess) {
			if (toggle == null)
				return;
			// Ensure only under Nomad — leave/builtin must not leave synthetic hit faces sticky.
			if (!ShouldRecolorBoundChrome) {
				RestoreBoundChromeUnder(toggle.transform);
				return;
			}
			EnsureSelectableHitFace(toggle);
			if (toggle.targetGraphic == null)
				return;
			ApplyBoundChromeSelectable(toggle, face, accent);
			if (toggle.graphic != null) {
				// Solid-square name-hide can disable a Checkmark child before we tint it — force ON glyph back.
				toggle.graphic.enabled = true;
				var hidden = toggle.graphic.GetComponent<SpzUiThemeHiddenGraphic>();
				if (hidden != null) {
					if (Application.isPlaying)
						UnityEngine.Object.Destroy(hidden);
					else
						UnityEngine.Object.DestroyImmediate(hidden);
				}
				ApplyBoundChromeGraphic(toggle.graphic, checkSuccess);
			}
		}

		/// <summary>
		/// Tool-radio / Soft-Tileable / Point-Bilinear cells: flat fill + hide bevel Checkmark plate.
		/// Selection = face color only (Brush/Multiview parity). Do not use for real ✓ checkboxes.
		/// </summary>
		public static void ThemeFlatToolToggle(Toggle toggle, Color face, Color accent, Color labelColor) {
			if (toggle == null)
				return;
			if (!ShouldRecolorBoundChrome) {
				RestoreBoundChromeUnder(toggle.transform);
				return;
			}
			EnsureSelectableHitFace(toggle);
			if (toggle.targetGraphic == null)
				return;
			ApplyBoundChromeSelectable(toggle, face, accent);
			SnapshotAuthoredColorBlock(toggle);
			// Selection = face color only: the ColorBlock must carry the on/off face, not white. A white
			// normal overwrites targetGraphic.color on every hover/press, so the on state never showed.
			var cb = toggle.colors;
			cb.normalColor = face;
			cb.highlightedColor = Color.Lerp(face, Color.white, 0.14f);
			cb.pressedColor = Color.Lerp(face, Color.black, 0.18f);
			cb.selectedColor = face;
			cb.disabledColor = new Color(face.r, face.g, face.b, 0.4f);
			cb.colorMultiplier = 1f;
			toggle.colors = cb;
			if (toggle.targetGraphic is Image faceImg)
				faceImg.color = face;
			if (toggle.targetGraphic is Image bg) {
				ApplyRoundedControlSprite(bg, markEligible: true);
				bg.preserveAspect = false;
				bg.raycastTarget = true;
			}
			if (toggle.graphic is Image check && check != toggle.targetGraphic) {
				SnapshotAuthoredGraphic(check);
				check.raycastTarget = false;
				HideAuthoredGraphicForTheme(check);
			}
			foreach (var img in toggle.GetComponentsInChildren<Image>(true)) {
				if (img == null || img == toggle.targetGraphic) continue;
				string n = img.gameObject.name ?? "";
				if (n == ControlLineIconChildName || n == "MonolithActiveBar")
					continue;
				if (n.Equals("Checkmark", StringComparison.OrdinalIgnoreCase)
				    || n.IndexOf("pressed", StringComparison.OrdinalIgnoreCase) >= 0
				    || n.Equals("tick", StringComparison.OrdinalIgnoreCase)) {
					SnapshotAuthoredGraphic(img);
					img.raycastTarget = false;
					HideAuthoredGraphicForTheme(img);
				}
			}
			foreach (var tmp in toggle.GetComponentsInChildren<TMP_Text>(true)) {
				if (tmp == null) continue;
				string raw = tmp.text ?? "";
				// Soft/Tileable fit Compact; multi-word radios ("Follow stroke") truncate to FOLLOW ST□.
				bool useReadable = raw.IndexOf(' ') >= 0 || raw.Length >= 10;
				if (useReadable) {
					ApplyBoundChromeTmp(tmp, labelColor, 11f);
					tmp.fontStyle = FontStyles.Normal;
					if (tmp is TextMeshProUGUI ugui) {
						ugui.enableWordWrapping = false;
						ugui.overflowMode = TextOverflowModes.Ellipsis;
						ugui.characterSpacing = 0f;
						ugui.maxVisibleCharacters = int.MaxValue;
					}
				} else {
					// Soft/Tileable/Ignore: strip tracking wraps SOFT out of the selected face (SOF / T spill).
					ApplyBoundChromeCompactToolLabelTmp(tmp, labelColor, 11f);
				}
			}
			ClearNonFaceRaycastsForTheme(toggle);
		}

		/// <summary>
		/// After BoundChrome hide-Checkmark / flat fill: only <see cref="Selectable.targetGraphic"/> receives hits.
		/// Snapshots authored raycasts so <see cref="RestoreBoundChromeUnder"/> can unwind (Pass9 litmus).
		/// No-op when face is missing — never mass-clear (that kills prefab tabs/tools that clicked via TMP).
		/// </summary>
		public static void ClearNonFaceRaycastsForTheme(Selectable selectable) {
			if (selectable == null) return;
			if (!ShouldRecolorBoundChrome) {
				RestoreBoundChromeUnder(selectable.transform);
				return;
			}
			Graphic face = selectable.targetGraphic;
			// Prefab CommandRibbon / SAVE+/- / tools with null targetGraphic relied on child TMP hits.
			// Mass-clearing here leaves zero hittable graphics after Nomad label raycast clears.
			if (face == null)
				return;
			SnapshotAuthoredGraphic(face);
			face.raycastTarget = true;
			foreach (var g in selectable.GetComponentsInChildren<Graphic>(true)) {
				if (g == null) continue;
				if (ReferenceEquals(g, face)) continue;
				// Nested Button/Toggle/Dropdown faces must stay hittable when parent is themed.
				var owner = g.GetComponentInParent<Selectable>(true);
				if (owner != null && !ReferenceEquals(owner, selectable))
					continue;
				SnapshotAuthoredGraphic(g);
				g.raycastTarget = false;
			}
		}

		/// <summary>
		/// Prefab Selectables often ship with null <see cref="Selectable.targetGraphic"/>.
		/// Wire an existing Image or create an invisible stretch <c>BoundChromeHitFace</c> so
		/// BoundChrome label clears cannot leave the control unclickable (CommandRibbon litmus).
		/// Snapshots authored raycast <b>before</b> forcing true so Restore SPZ can unwind
		/// faces that shipped raycastTarget=false (workflow / ControlNet / Multiview leave litmus).
		/// </summary>
		public static Image EnsureSelectableHitFace(Selectable selectable) {
			if (selectable == null) return null;
			// Leave/builtin litmus: never inject sticky BoundChromeHitFace (poisons Restore SPZ).
			// Callers under Nomad already gate ApplyTheme; this is the hard backstop for direct Ensure.
			if (!ShouldRecolorBoundChrome)
				return selectable.targetGraphic as Image;
			SnapshotAuthoredTargetGraphic(selectable);
			if (selectable.targetGraphic is Image wired) {
				SnapshotAuthoredGraphic(wired);
				wired.raycastTarget = true;
				return wired;
			}
			var onSelf = selectable.GetComponent<Image>();
			if (onSelf != null) {
				SnapshotAuthoredGraphic(onSelf);
				selectable.targetGraphic = onSelf;
				onSelf.raycastTarget = true;
				return onSelf;
			}
			Transform existing = FindDirectChildIncludingInactive(selectable.transform, "TabBg")
				?? FindDirectChildIncludingInactive(selectable.transform, "BoundChromeHitFace");
			if (existing != null) {
				var face = existing.GetComponent<Image>();
				if (face != null) {
					SnapshotAuthoredGraphic(face);
					selectable.targetGraphic = face;
					face.raycastTarget = true;
					return face;
				}
			}
			var go = new GameObject("BoundChromeHitFace", typeof(RectTransform));
			go.transform.SetParent(selectable.transform, false);
			go.transform.SetAsFirstSibling();
			go.AddComponent<SpzUiThemeSyntheticHitFace>();
			var rt = go.GetComponent<RectTransform>();
			rt.anchorMin = Vector2.zero;
			rt.anchorMax = Vector2.one;
			rt.pivot = new Vector2(0.5f, 0.5f);
			rt.anchoredPosition = Vector2.zero;
			rt.sizeDelta = Vector2.zero;
			rt.offsetMin = Vector2.zero;
			rt.offsetMax = Vector2.zero;
			var created = go.AddComponent<Image>();
			created.color = new Color(1f, 1f, 1f, 0f);
			created.raycastTarget = true;
			created.sprite = UiRuntimeSprites.SolidRect;
			created.type = Image.Type.Simple;
			created.preserveAspect = false;
			selectable.targetGraphic = created;
			return created;
		}

		/// <summary>
		/// Prompt-header preset / web-find cells: hard Nomad square (not SPZ sliced round chip),
		/// equal W×H layout, emboss plates hidden. Selection = fill color only.
		/// </summary>
		public static void ThemePromptPresetSquareCell(Selectable selectable, Color fill, Color accent) {
			if (selectable == null)
				return;
			// Leave litmus: full unwind (SolidRect + LE square lock + hidden emboss) — not a no-op.
			if (!ShouldRecolorBoundChrome) {
				RestoreBoundChromeUnder(selectable.transform);
				// Parent HLG spacing is outside the cell root — unwind Nomad preset gaps.
				EnsurePromptPresetRowGaps(selectable.transform);
				return;
			}
			EnsureSelectableHitFace(selectable);
			if (selectable.targetGraphic == null)
				return;
			SnapshotAuthoredColorBlock(selectable);
			ApplySolidSquareChrome(selectable, fill, accent);
			var cb = selectable.colors;
			cb.normalColor = Color.white;
			cb.highlightedColor = Color.white;
			cb.pressedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
			cb.selectedColor = Color.white;
			cb.disabledColor = new Color(1f, 1f, 1f, 0.4f);
			cb.colorMultiplier = 1f;
			selectable.colors = cb;
			if (selectable.targetGraphic is Image face
			    && !IsToggleCheckmarkGraphic(face)
			    && !IsUiMaskGraphic(face)) {
				face.sprite = UiRuntimeSprites.SolidRect;
				face.type = Image.Type.Simple;
				face.preserveAspect = false;
				face.pixelsPerUnitMultiplier = 1f;
				face.fillCenter = true;
				face.raycastTarget = true;
			}
			EnsureSquareLayoutElement(selectable.GetComponent<LayoutElement>());
			if (selectable is Toggle toggle) {
				if (toggle.graphic is Image press && press != toggle.targetGraphic)
					HideAuthoredGraphicForTheme(press);
				foreach (var img in toggle.GetComponentsInChildren<Image>(true)) {
					if (img == null || img == toggle.targetGraphic) continue;
					string n = img.gameObject.name ?? "";
					if (n.IndexOf("pressed", StringComparison.OrdinalIgnoreCase) >= 0
					    || n.Equals("tick", StringComparison.OrdinalIgnoreCase)
					    || n.Equals("Checkmark", StringComparison.OrdinalIgnoreCase)) {
						SnapshotAuthoredGraphic(img);
						img.raycastTarget = false;
						HideAuthoredGraphicForTheme(img);
					}
				}
			}
			EnsurePromptPresetRowGaps(selectable.transform);
			ClearNonFaceRaycastsForTheme(selectable);
		}

		/// <summary>Force LayoutElement preferred/min height to match width so chips read as squares.</summary>
		public static void EnsureSquareLayoutElement(LayoutElement le) {
			if (le == null) return;
			if (!ShouldRecolorBoundChrome) {
				RestorePanelWidthsUnder(le.transform);
				return;
			}
			SnapshotLayoutElementSizes(le);
			float side = le.preferredWidth > 0.5f ? le.preferredWidth
				: (le.minWidth > 0.5f ? le.minWidth : 30f);
			le.preferredWidth = side;
			le.preferredHeight = side;
			if (le.minWidth < 0.5f)
				le.minWidth = side;
			le.minHeight = side;
		}

		/// <summary>
		/// Art/icon options CircleSliders sit in ChildForceExpand HLGs. Nomad hides Simple outer plates
		/// (<c>enabled=false</c>), collapsing ILayoutElement preferred size so Filled roots (HUE) steal
		/// the row and stretch into ellipses. Lock a square LayoutElement before hide.
		/// </summary>
		public static void EnsureCircleDialSquareLayout(Component dial) {
			if (dial == null) return;
			if (!ShouldRecolorBoundChrome) {
				RestorePanelWidthsUnder(dial.transform);
				return;
			}
			var le = dial.GetComponent<LayoutElement>();
			if (le == null)
				le = dial.gameObject.AddComponent<LayoutElement>();
			SnapshotLayoutElementSizes(le);

			float side = 48f;
			var img = dial.GetComponent<Image>();
			if (img != null && img.sprite != null) {
				float pw = img.preferredWidth;
				float ph = img.preferredHeight;
				if (pw > 1f && ph > 1f)
					side = Mathf.Min(pw, ph);
				else if (pw > 1f)
					side = pw;
				else if (ph > 1f)
					side = ph;
			}
			if (le.preferredWidth > 0.5f && le.preferredHeight > 0.5f)
				side = Mathf.Min(le.preferredWidth, le.preferredHeight);
			else if (le.preferredWidth > 0.5f)
				side = le.preferredWidth;
			else if (le.preferredHeight > 0.5f)
				side = le.preferredHeight;

			side = Mathf.Clamp(side, 28f, 56f);

			// Brush size (and similar): CircleSlider lives on a tall holder that also owns the
			// "size" caption band (authored preferredHeight ~85). Squashing to a square pins
			// the caption onto the dial's bottom border (weird spacing litmus).
			var snap = le.GetComponent<SpzUiThemeDesignLayoutElement>();
			if (snap != null && snap.hasSnapshot
			    && snap.preferredHeight > side + 10f
			    && snap.preferredHeight > snap.preferredWidth + 8f) {
				le.preferredHeight = snap.preferredHeight;
				le.minHeight = snap.minHeight > 0.5f ? snap.minHeight : snap.preferredHeight;
				le.flexibleHeight = snap.flexibleHeight;
				// Keep width from crushing the column; do not force a square on tall holders.
				if (snap.preferredWidth > 0.5f)
					le.preferredWidth = snap.preferredWidth;
				if (snap.minWidth > 0.5f)
					le.minWidth = snap.minWidth;
				le.flexibleWidth = snap.flexibleWidth;
				return;
			}

			le.preferredWidth = side;
			le.preferredHeight = side;
			le.minWidth = side;
			le.minHeight = side;
			le.flexibleWidth = 0f;
			le.flexibleHeight = 0f;
		}

		/// <summary>
		/// Visible break between glued prompt preset chips (authored HLG spacing is often 0).
		/// Call after <see cref="ApplyScaledLayoutGroup"/> so spacing is not wiped back to 0.
		/// </summary>
		public static void EnsurePromptPresetRowGaps(Transform cell) {
			if (cell == null) return;
			var hlg = cell.GetComponentInParent<HorizontalLayoutGroup>(true);
			if (hlg == null) return;
			bool hasPreset = false;
			foreach (var t in hlg.GetComponentsInChildren<Toggle>(true)) {
				if (t == null) continue;
				string n = t.gameObject.name ?? "";
				if (n.IndexOf("preset", StringComparison.OrdinalIgnoreCase) >= 0) {
					hasPreset = true;
					break;
				}
			}
			if (!hasPreset) return;
			if (!ShouldRecolorBoundChrome) {
				// Parent HLG is outside RestoreBoundChromeUnder(cell) — unwind Nomad Min(3) gap.
				ApplyScaledLayoutGroup(hlg);
				return;
			}
			var tag = hlg.GetComponent<SpzUiThemeDesignLayoutGroup>();
			if (tag == null) {
				tag = hlg.gameObject.AddComponent<SpzUiThemeDesignLayoutGroup>();
				tag.spacing = hlg.spacing;
				tag.padL = hlg.padding.left;
				tag.padR = hlg.padding.right;
				tag.padT = hlg.padding.top;
				tag.padB = hlg.padding.bottom;
			}
			float scaled = tag.spacing * _active.spacingScale;
			hlg.spacing = Mathf.Max(scaled, 3f);
		}

		static void SnapshotLayoutElementSizes(LayoutElement layout) {
			if (layout == null) return;
			var tag = layout.GetComponent<SpzUiThemeDesignLayoutElement>();
			if (tag == null) {
				tag = layout.gameObject.AddComponent<SpzUiThemeDesignLayoutElement>();
				tag.preferredWidth = layout.preferredWidth;
				tag.minWidth = layout.minWidth;
				tag.preferredHeight = layout.preferredHeight;
				tag.minHeight = layout.minHeight;
				tag.flexibleWidth = layout.flexibleWidth;
				tag.flexibleHeight = layout.flexibleHeight;
				tag.hasSnapshot = true;
			}
			else if (!tag.hasSnapshot) {
				tag.preferredWidth = layout.preferredWidth;
				tag.minWidth = layout.minWidth;
				tag.preferredHeight = layout.preferredHeight;
				tag.minHeight = layout.minHeight;
				tag.flexibleWidth = layout.flexibleWidth;
				tag.flexibleHeight = layout.flexibleHeight;
				tag.hasSnapshot = true;
			}
		}

		/// <summary>
		/// Public first-call LE snapshot for callers that mutate preferred/min sizes under Nomad.
		/// Self-silos: capturing while builtin default is active would record whatever sizes are
		/// currently on the LE as the "authored" baseline — including Nomad leftovers that have
		/// not been unwound yet — and that baked baseline then survives Restore SPZ. Existing
		/// snapshots are left alone so <see cref="RestoreBoundChromeUnder"/> can still unwind them.
		/// Nomad's own theming pass runs with the gate open and snapshots there.
		/// </summary>
		public static void SnapshotLayoutElementForTheme(LayoutElement layout) {
			if (layout == null) return;
			if (!ShouldRecolorBoundChrome) return;
			SnapshotLayoutElementSizes(layout);
		}

		/// <summary>
		/// Soft/solid fill stretched edge-to-edge; snapshots RectTransform for Restore SPZ.
		/// Pair with solid-square chrome (<see cref="ApplySolidSquareChrome"/> /
		/// <see cref="ApplyRoundedControlSprite"/>).
		/// Skips RectTransform rewrite when the Image lives on a <see cref="Selectable"/> root —
		/// flattening that RT would stretch Paint/Smudge/Erase cells over their parent and erase gap anchors.
		/// </summary>
		public static void FlattenToolFaceImage(Image img) {
			if (img == null) return;
			if (!ShouldRecolorBoundChrome) {
				RestoreBoundChromeUnder(img.transform);
				return;
			}
			if (IsUiMaskGraphic(img)) return;
			if (img.type == Image.Type.Filled) return;
			// Snapshot preserveAspect/sprite so leave RestoreRoundedControlSpritesUnder can unwind.
			var roundTag = img.GetComponent<SpzUiThemeRoundedControl>();
			if (roundTag == null) {
				roundTag = img.gameObject.AddComponent<SpzUiThemeRoundedControl>();
				roundTag.authoredSprite = img.sprite;
				roundTag.authoredType = img.type;
				roundTag.authoredPixelsPerUnitMultiplier = img.pixelsPerUnitMultiplier;
				roundTag.authoredPreserveAspect = img.preserveAspect;
				roundTag.hasAuthoredSnapshot = true;
			}
			else if (!roundTag.hasAuthoredSnapshot) {
				roundTag.authoredSprite = img.sprite;
				roundTag.authoredType = img.type;
				roundTag.authoredPixelsPerUnitMultiplier = img.pixelsPerUnitMultiplier;
				roundTag.authoredPreserveAspect = img.preserveAspect;
				roundTag.hasAuthoredSnapshot = true;
			}
			img.preserveAspect = false;
			img.pixelsPerUnitMultiplier = 1f;
			if (UiRuntimeSprites.IsCachedRoundedRect(img.sprite))
				img.type = Image.Type.Sliced;
			else if (UiRuntimeSprites.IsSolidRect(img.sprite))
				img.type = Image.Type.Simple;
			var rt = img.rectTransform;
			if (rt == null || !(rt.parent is RectTransform)) return;
			// Root-face Selectables (Brush Direction toggles): keep cell anchors; only solidify sprite.
			if (img.GetComponent<Selectable>() != null)
				return;
			SnapshotToolFaceLayout(rt);
			rt.anchorMin = Vector2.zero;
			rt.anchorMax = Vector2.one;
			rt.pivot = new Vector2(0.5f, 0.5f);
			rt.anchoredPosition = Vector2.zero;
			rt.sizeDelta = Vector2.zero;
			rt.offsetMin = Vector2.zero;
			rt.offsetMax = Vector2.zero;
			rt.localScale = Vector3.one;
		}

		/// <summary>First-call snapshot of a tool-face RectTransform for <see cref="RestoreBoundChromeUnder"/>.</summary>
		public static void SnapshotToolFaceLayout(RectTransform rt) {
			if (rt == null) return;
			var tag = rt.GetComponent<SpzUiThemeDesignRectTransform>();
			if (tag == null) {
				tag = rt.gameObject.AddComponent<SpzUiThemeDesignRectTransform>();
				CaptureRectTransform(tag, rt);
			}
			else if (!tag.hasSnapshot) {
				CaptureRectTransform(tag, rt);
			}
		}

		static void CaptureRectTransform(SpzUiThemeDesignRectTransform tag, RectTransform rt) {
			tag.anchorMin = rt.anchorMin;
			tag.anchorMax = rt.anchorMax;
			tag.pivot = rt.pivot;
			tag.anchoredPosition = rt.anchoredPosition;
			tag.sizeDelta = rt.sizeDelta;
			tag.offsetMin = rt.offsetMin;
			tag.offsetMax = rt.offsetMax;
			tag.localScale = rt.localScale;
			tag.hasSnapshot = true;
		}

		static void RestoreToolFaceLayoutsUnder(Transform root) {
			if (root == null) return;
			var tags = root.GetComponentsInChildren<SpzUiThemeDesignRectTransform>(true);
			for (int i = 0; i < tags.Length; i++) {
				var tag = tags[i];
				if (tag == null) continue;
				var rt = tag.transform as RectTransform;
				if (rt != null && tag.hasSnapshot) {
					rt.anchorMin = tag.anchorMin;
					rt.anchorMax = tag.anchorMax;
					rt.pivot = tag.pivot;
					rt.anchoredPosition = tag.anchoredPosition;
					rt.sizeDelta = tag.sizeDelta;
					rt.offsetMin = tag.offsetMin;
					rt.offsetMax = tag.offsetMax;
					rt.localScale = tag.localScale;
				}
				if (Application.isPlaying)
					UnityEngine.Object.Destroy(tag);
				else
					UnityEngine.Object.DestroyImmediate(tag);
			}
		}

		/// <summary>
		/// Applies a chrome token color only when <see cref="ShouldRecolorBoundChrome"/>;
		/// otherwise restores the authored snapshot (if any).
		/// Under Nomad, 9-slice chrome faces are flattened — but never Toggle checkmark faces
		/// (Settings ON/OFF success sprites must keep their authored glyph).
		/// </summary>
		public static void ApplyBoundChromeGraphic(Graphic graphic, Color token) {
			if (graphic == null) return;
			if (!ShouldRecolorBoundChrome) {
				RestoreAuthoredGraphic(graphic);
				return;
			}
			// Mask sprites define clip shape (and often showMaskGraphic) — tint/flatten breaks Restore SPZ.
			if (graphic is Image maskImg && IsUiMaskGraphic(maskImg))
				return;
			SnapshotAuthoredGraphic(graphic);
			graphic.color = token;
			if (graphic is Image img && !IsToggleCheckmarkGraphic(img))
				FlattenSlicedChromeFace(img);
		}

		/// <summary>
		/// Tint an authored icon glyph without <see cref="FlattenSlicedChromeFace"/> /
		/// SolidRect swap. Use for IsAuthoredIconFace targets (Export/Save, mesh-list, Settings).
		/// </summary>
		public static void ApplyBoundChromeIconTint(Graphic graphic, Color token) {
			if (graphic == null) return;
			if (!ShouldRecolorBoundChrome) {
				RestoreAuthoredGraphic(graphic);
				return;
			}
			if (graphic is Image maskImg && IsUiMaskGraphic(maskImg))
				return;
			SnapshotAuthoredGraphic(graphic);
			graphic.color = token;
		}

		/// <summary>
		/// Selectable chrome apply gated by <see cref="ShouldRecolorBoundChrome"/>.
		/// Litmus expanded: hard opaque solid squares (SAVE 2K pattern) — no soft 9-slice / whiskers.
		/// Does not hide Toggle.graphic checkmarks — Multiview POV bevel plates hide via name match.
		/// Ends with <see cref="ClearNonFaceRaycastsForTheme"/> so TMP/icon children cannot steal hits
		/// (ControlNet header/body, Paint tab, Settings, Art list, connection reset, etc.).
		/// </summary>
		public static void ApplyBoundChromeSelectable(Selectable selectable, Color normal, Color accent) {
			if (selectable == null)
				return;
			// Leave litmus: full RestoreBoundChromeUnder — ColorBlock/face alone leaves SolidRect +
			// ClearNonFace raycast holds and hidden child plates sticky (filter pills / tools).
			if (!ShouldRecolorBoundChrome) {
				RestoreBoundChromeUnder(selectable.transform);
				return;
			}
			EnsureSelectableHitFace(selectable);
			if (selectable.targetGraphic == null)
				return;
			ApplySolidSquareChrome(selectable, normal, accent);
			ClearNonFaceRaycastsForTheme(selectable);
		}

		/// <summary>
		/// Glyph/label ink for faces painted with <see cref="ThemeTokens.controlBg"/>.
		/// Light Nomad control plates need dark ink (field_bg); dark plates keep text_primary.
		/// </summary>
		public static Color InkOnControlFace(ThemeTokens t) {
			float mean = (t.controlBg.r + t.controlBg.g + t.controlBg.b) / 3f;
			return mean >= 0.45f ? t.fieldBg : t.textPrimary;
		}

		/// <summary>True when <paramref name="img"/> is a Toggle's ON-state graphic (checkmark / tick plate).</summary>
		public static bool IsToggleCheckmarkGraphic(Image img) {
			if (img == null) return false;
			// includeInactive: theme apply often runs while panels/prefabs are inactive.
			var toggle = img.GetComponentInParent<Toggle>(true);
			return toggle != null && ReferenceEquals(toggle.graphic, img);
		}

		/// <summary>
		/// True when <paramref name="img"/> drives a <see cref="Mask"/> (often with <c>showMaskGraphic</c>).
		/// Solid-square / PPU rewrites turn soft mask sprites into white capsule artifacts after Restore SPZ
		/// (workflow mode strip, hardness dial).
		/// </summary>
		public static bool IsUiMaskGraphic(Image img) {
			return img != null && img.GetComponent<Mask>() != null;
		}

		/// <summary>
		/// True when the selectable face is a drawn icon glyph (preserveAspect non-SolidRect sprite).
		/// SolidSquare blanks these under Nomad — prefer tint/hit-only instead.
		/// </summary>
		public static bool IsAuthoredIconFace(Graphic g) {
			if (g is not Image img || img.sprite == null) return false;
			if (!img.preserveAspect) return false;
			if (IsToggleCheckmarkGraphic(img) || IsUiMaskGraphic(img)) return false;
			return !UiRuntimeSprites.IsSolidRect(img.sprite);
		}

		/// <summary>
		/// Converts authored <see cref="Image.Type.Sliced"/> chrome to a flat solid square.
		/// Skips Nomad slider segment tiles, Toggle checkmarks, UI Mask sprites, and <see cref="Image.Type.Filled"/>
		/// radial dials (CircleSlider) — flattening those into SolidRect causes overlay soup.
		/// </summary>
		public static void FlattenSlicedChromeFace(Image image) {
			if (image == null) return;
			if (!ShouldRecolorBoundChrome) {
				RestoreRoundedControlSpritesUnder(image.transform);
				return;
			}
			if (IsToggleCheckmarkGraphic(image))
				return;
			if (IsUiMaskGraphic(image))
				return;
			if (image.type == Image.Type.Filled)
				return;
			if (UiRuntimeSprites.IsNomadSliderSegmentTile(image.sprite))
				return;
			if (image.type != Image.Type.Sliced)
				return;
			ApplyRoundedControlSprite(image, markEligible: true);
		}

		/// <summary>
		/// TMP color/scale apply gated by <see cref="ShouldRecolorBoundChrome"/>.
		/// Non-builtin themes also apply Nomad-style tracking (open character spacing).
		/// </summary>
		public static void ApplyBoundChromeTmp(TMP_Text text, Color token, float fallbackBasePt = 14f) {
			if (text == null) return;
			if (!ShouldRecolorBoundChrome) {
				RestoreAuthoredGraphic(text);
				RestoreDesignFontSize(text, fallbackBasePt);
				RestoreNomadTypography(text);
				return;
			}
			SnapshotAuthoredGraphic(text);
			SnapshotNomadTypography(text);
			ApplyTmpScaledCaptured(text, token, fallbackBasePt);
			ApplyNomadTypographyMetrics(text);
			ClearLabelRaycastIfUnderSelectable(text);
		}

		/// <summary>
		/// Compact vertical strip labels (workflow modes: PROJ MASK, COLOR, …).
		/// Uppercase + open tracking + eased line stack + soft fringe — not SPZ lowercase crush.
		/// </summary>
		public static void ApplyBoundChromeStripLabelTmp(TMP_Text text, Color token, float fallbackBasePt = 12f) {
			if (text == null) return;
			if (!ShouldRecolorBoundChrome) {
				RestoreAuthoredGraphic(text);
				RestoreDesignFontSize(text, fallbackBasePt);
				RestoreNomadTypography(text);
				return;
			}
			SnapshotAuthoredGraphic(text);
			SnapshotNomadTypography(text);
			ApplyTmpScaledCaptured(text, token, fallbackBasePt);
			ApplyNomadStripLabelMetrics(text);
			ClearLabelRaycastIfUnderSelectable(text);
		}

		/// <summary>
		/// Circle dial numerals (CFG / steps / CN / depth): BoundChrome label tracking (10) spills
		/// multi-digit values past the ring. Same color/scale path, zero character spacing.
		/// </summary>
		public static void ApplyBoundChromeDialValueTmp(TMP_Text text, Color token, float fallbackBasePt = 16f) {
			if (text == null) return;
			ApplyBoundChromeTmp(text, token, fallbackBasePt);
			if (!ShouldRecolorBoundChrome) return;
			text.characterSpacing = 0f;
			text.enableWordWrapping = false;
		}

		/// <summary>
		/// Soft / Tileable / Point-Bilinear style tool radios: uppercase without strip tracking.
		/// Strip spacing (18) wraps "SOFT" to SOF/T and spills past the gold selected face into TILE.
		/// </summary>
		public static void ApplyBoundChromeCompactToolLabelTmp(TMP_Text text, Color token, float fallbackBasePt = 11f) {
			if (text == null) return;
			if (!ShouldRecolorBoundChrome) {
				RestoreAuthoredGraphic(text);
				RestoreDesignFontSize(text, fallbackBasePt);
				RestoreNomadTypography(text);
				return;
			}
			SnapshotAuthoredGraphic(text);
			SnapshotNomadTypography(text);
			ApplyTmpScaledCaptured(text, token, fallbackBasePt);
			ApplyNomadUiFont(text);
			if (text.font != null) {
				text.fontStyle = FontStyles.UpperCase;
				text.characterSpacing = 1f;
				text.enableWordWrapping = false;
				text.overflowMode = TextOverflowModes.Truncate;
				TrySetNomadOutline(text, 0.14f, new Color(0.05f, 0.05f, 0.07f, 0.65f));
			}
			ClearLabelRaycastIfUnderSelectable(text);
		}

		/// <summary>
		/// Multi-line help / download-list copy: reverse-out color without Compact uppercase,
		/// strip tracking, or Truncate — those stacked ControlNet "download more" rows into clutter.
		/// </summary>
		public static void ApplyBoundChromeReadableBodyTmp(TMP_Text text, Color token, float fallbackBasePt = 14f) {
			if (text == null) return;
			if (!ShouldRecolorBoundChrome) {
				RestoreAuthoredGraphic(text);
				RestoreDesignFontSize(text, fallbackBasePt);
				RestoreNomadTypography(text);
				return;
			}
			SnapshotAuthoredGraphic(text);
			SnapshotNomadTypography(text);
			ApplyTmpScaledCaptured(text, token, fallbackBasePt);
			ApplyNomadUiFont(text);
			text.fontStyle = FontStyles.Normal;
			text.characterSpacing = 0f;
			text.enableWordWrapping = true;
			text.overflowMode = TextOverflowModes.Overflow;
			// Authored list rows use tight leading (-10/-20); keep mild so lines stay separable.
			if (text.lineSpacing < -6f)
				text.lineSpacing = -6f;
			TrySetNomadOutline(text, 0.10f, new Color(0.04f, 0.04f, 0.06f, 0.55f));
			try {
				text.UpdateMeshPadding();
				text.ForceMeshUpdate(ignoreActiveState: true);
			}
			catch (Exception) {
				// Headless TMP — metrics still applied above.
			}
		}

		/// <summary>
		/// "download more" slide-outs (ControlNet / VAE / neural models): ReadableBody list copy,
		/// dark row faces, hairline VLG gaps. Call instead of CompactToolLabel / BoundChromeTmp sweeps.
		/// </summary>
		public static void ApplyDownloadMoreSlideChrome(Transform root) {
			if (root == null) return;
			if (!ShouldRecolorBoundChrome) {
				RestoreBoundChromeUnder(root);
				return;
			}
			var t = _active;
			var panelImg = root.GetComponent<Image>();
			if (panelImg != null)
				ApplyBoundChromeGraphic(panelImg, t.panelBg);

			foreach (var img in root.GetComponentsInChildren<Image>(true)) {
				if (img == null || img == panelImg) continue;
				if (img.GetComponentInParent<Button>(true) != null) continue;
				if (img.GetComponentInParent<Toggle>(true) != null) continue;
				string n = img.gameObject.name ?? "";
				if (n.IndexOf("progress", StringComparison.OrdinalIgnoreCase) >= 0) continue;
				if (img.GetComponent<LayoutElement>() != null
				    || n.Equals("background", StringComparison.OrdinalIgnoreCase)
				    || n.IndexOf("mask", StringComparison.OrdinalIgnoreCase) >= 0
				    || n.IndexOf("container", StringComparison.OrdinalIgnoreCase) >= 0) {
					ApplyBoundChromeGraphic(img, t.controlBg);
				}
			}

			foreach (var btn in root.GetComponentsInChildren<Button>(true)) {
				if (btn == null) continue;
				// Skip near-transparent / glyph-only hit pads — SolidSquare blanks download-row icons.
				if (btn.targetGraphic != null && btn.targetGraphic.color.a < 0.08f) {
					EnsureSelectableHitFace(btn);
					ClearNonFaceRaycastsForTheme(btn);
					continue;
				}
				if (IsAuthoredIconFace(btn.targetGraphic)) {
					EnsureSelectableHitFace(btn);
					if (btn.targetGraphic is Image iconFace)
						ApplyBoundChromeIconTint(iconFace, t.iconTint);
					ClearNonFaceRaycastsForTheme(btn);
					continue;
				}
				ApplyBoundChromeSelectable(btn, t.controlBg, t.accent);
				foreach (var tmp in btn.GetComponentsInChildren<TextMeshProUGUI>(true)) {
					if (tmp != null)
						ApplyBoundChromeCompactToolLabelTmp(tmp, t.textPrimary, 11f);
				}
				ClearNonFaceRaycastsForTheme(btn);
			}

			foreach (var tmp in root.GetComponentsInChildren<TextMeshProUGUI>(true)) {
				if (tmp == null) continue;
				if (tmp.GetComponentInParent<Button>(true) != null) continue;
				bool isHeader = tmp.gameObject.name != null
				    && tmp.gameObject.name.IndexOf("header", StringComparison.OrdinalIgnoreCase) >= 0;
				if (isHeader)
					ApplyBoundChromeReadableBodyTmp(tmp, t.textMuted, 13f);
				else
					ApplyBoundChromeReadableBodyTmp(tmp, t.textPrimary, 14f);
				tmp.raycastTarget = false;
			}

			foreach (var vlg in root.GetComponentsInChildren<VerticalLayoutGroup>(true)) {
				if (vlg == null) continue;
				ApplyScaledLayoutGroup(vlg);
				if (vlg.spacing < 4f)
					vlg.spacing = 4f;
			}
			foreach (var le in root.GetComponentsInChildren<LayoutElement>(true)) {
				if (le == null || le.ignoreLayout) continue;
				SnapshotLayoutElementSizes(le);
				if (le.minHeight > 0.5f && le.minHeight < 36f)
					le.minHeight = 36f;
				if (le.preferredHeight > 0.5f && le.preferredHeight < 36f)
					le.preferredHeight = 36f;
			}
		}

		/// <summary>
		/// SD input "PROMPT" / "PROMPT +" row headers — uppercase without strip tracking.
		/// Strip spacing (18) widens PROMPT into the fixed right-anchored "-" glyph on the negative row.
		/// </summary>
		public static void ApplyBoundChromePromptHeaderTmp(TMP_Text text, Color token, float fallbackBasePt = 13f) {
			if (text == null) return;
			if (!ShouldRecolorBoundChrome) {
				RestoreAuthoredGraphic(text);
				RestoreDesignFontSize(text, fallbackBasePt);
				RestoreNomadTypography(text);
				return;
			}
			SnapshotAuthoredGraphic(text);
			SnapshotNomadTypography(text);
			ApplyTmpScaledCaptured(text, token, fallbackBasePt);
			ApplyNomadUiFont(text);
			if (text.font != null) {
				text.fontStyle = FontStyles.UpperCase;
				// Mild tracking only — negative header keeps a separate "-" TMP at a fixed anchor.
				text.characterSpacing = 2f;
				TrySetNomadOutline(text, 0.14f, new Color(0.05f, 0.05f, 0.07f, 0.65f));
			}
			ClearLabelRaycastIfUnderSelectable(text);
		}

		/// <summary>
		/// Polarity glyph ("-" / "+") beside prompt headers — color only; keep authored size/align.
		/// Nomad label tracking on a single hyphen reads as a bar stuck on the PROMPT "T".
		/// </summary>
		public static void ApplyBoundChromePromptPolaritySignTmp(TMP_Text text, Color token) {
			if (text == null) return;
			if (!ShouldRecolorBoundChrome) {
				RestoreAuthoredGraphic(text);
				RestoreNomadTypography(text);
				return;
			}
			SnapshotAuthoredGraphic(text);
			SnapshotNomadTypography(text);
			// Color only — do not swap font, spacing, or outline (hyphen metrics are fragile).
			text.color = token;
			text.characterSpacing = 0f;
			text.outlineWidth = 0f;
			ClearLabelRaycastIfUnderSelectable(text);
		}

		/// <summary>
		/// Forces <see cref="SpzUiThemeDesignFontPt"/> so BoundChrome does not capture Unity TMP's
		/// default ~36pt as the design base (FULL/SRN overflow on the Gen Art column).
		/// </summary>
		public static void EnsureDesignFontPt(TMP_Text text, float designPt) {
			if (text == null || designPt < 0.05f) return;
			text.fontSize = designPt;
			var tag = text.GetComponent<SpzUiThemeDesignFontPt>();
			if (tag == null)
				tag = text.gameObject.AddComponent<SpzUiThemeDesignFontPt>();
			tag.designPt = designPt;
		}

		/// <summary>
		/// Ultra-narrow Gen Art column docks (FULL/SRN): strip uppercase with eased tracking.
		/// Full strip tracking (18) overflows four-letter caps; also seeds designPt before capture.
		/// </summary>
		public static void ApplyBoundChromeNarrowDockLabelTmp(TMP_Text text, Color token, float designBasePt = 11f) {
			if (text == null) return;
			if (designBasePt < 0.05f)
				designBasePt = 11f;
			if (!ShouldRecolorBoundChrome) {
				RestoreAuthoredGraphic(text);
				RestoreDesignFontSize(text, designBasePt);
				RestoreNomadTypography(text);
				return;
			}
			EnsureDesignFontPt(text, designBasePt);
			ApplyBoundChromeStripLabelTmp(text, token, designBasePt);
			// Same class of fix as ApplyWorkflowStackedLabelMetrics — strip 18 is too wide here.
			text.characterSpacing = 4f;
			if (text.lineSpacing < -4f)
				text.lineSpacing = -4f;
			text.overflowMode = TextOverflowModes.Overflow;
			try {
				text.UpdateMeshPadding();
				text.ForceMeshUpdate(ignoreActiveState: true);
			}
			catch (Exception) {
				// Headless / incomplete TMP — spacing still applied above.
			}
		}

		/// <summary>
		/// Tool/mode labels must not steal EventSystem hits from their parent Button/Toggle.
		/// Skips TMP_InputField text (needs raycasts for caret/selection).
		/// </summary>
		static void ClearLabelRaycastIfUnderSelectable(TMP_Text text) {
			if (text == null) return;
			if (text.GetComponentInParent<TMP_InputField>(true) != null)
				return;
			if (text.GetComponentInParent<Selectable>(true) == null)
				return;
			text.raycastTarget = false;
		}

		/// <summary>
		/// Unwinds <c>font_scale</c> by restoring the once-captured design point size.
		/// Leave paths that only restored color left TMP stuck at the scaled size.
		/// </summary>
		static void RestoreDesignFontSize(TMP_Text text, float fallbackBasePt) {
			if (text == null) return;
			var tag = text.GetComponent<SpzUiThemeDesignFontPt>();
			if (tag != null && tag.designPt > 0.05f) {
				text.fontSize = tag.designPt;
				return;
			}
			if (fallbackBasePt > 0.05f && Mathf.Abs(_active.fontScale - 1f) < 0.001f)
				text.fontSize = fallbackBasePt;
		}

		const string ControlLineIconChildName = "MonolithLineIcon";
		const float NomadLabelCharacterSpacing = 10f;
		const float NomadStripLabelCharacterSpacing = 18f;
		const float NomadStripLabelLineSpacing = -8f;

		const string RobotoRegularSdfAssetPath = "Assets/_gm/Art/Fonts/ENG - Roboto-Regular SDF.asset";
		static TMP_FontAsset _cachedNomadUiFont;

		/// <summary>Roboto Regular SDF when present (Nomad theme type); else TMP default.</summary>
		public static TMP_FontAsset ResolveNomadUiFont() {
			if (_cachedNomadUiFont != null)
				return _cachedNomadUiFont;
#if UNITY_EDITOR
			_cachedNomadUiFont = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RobotoRegularSdfAssetPath);
#endif
			if (_cachedNomadUiFont == null) {
				var loaded = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
				for (int i = 0; i < loaded.Length; i++) {
					var f = loaded[i];
					if (f == null || string.IsNullOrEmpty(f.name)) continue;
					string n = f.name;
					if (n.IndexOf("Roboto", StringComparison.OrdinalIgnoreCase) < 0) continue;
					if (n.IndexOf("Regular", StringComparison.OrdinalIgnoreCase) < 0) continue;
					_cachedNomadUiFont = f;
					break;
				}
			}
			if (_cachedNomadUiFont == null)
				_cachedNomadUiFont = TMP_Settings.defaultFontAsset;
			return _cachedNomadUiFont;
		}

		/// <summary>Editor/tests: drop cached Roboto resolve so AssetDatabase path can be re-probed.</summary>
		public static void ClearNomadUiFontCache() => _cachedNomadUiFont = null;

		static void SnapshotNomadTypography(TMP_Text text) {
			if (text == null) return;
			var tag = text.GetComponent<SpzUiThemeDesignTypography>();
			bool PreferAuthoredRay(out bool ray) {
				int gid = text.GetInstanceID();
				if (AuthoredGraphicRaycasts.TryGetValue(gid, out ray))
					return true;
				ray = text.raycastTarget;
				return false;
			}
			if (tag == null) {
				tag = text.gameObject.AddComponent<SpzUiThemeDesignTypography>();
				tag.characterSpacing = text.characterSpacing;
				tag.lineSpacing = text.lineSpacing;
				tag.fontStyle = text.fontStyle;
				tag.outlineWidth = text.outlineWidth;
				tag.outlineColor = text.outlineColor;
				tag.enableWordWrapping = text.enableWordWrapping;
				tag.overflowMode = text.overflowMode;
				tag.margin = text.margin;
				tag.hasWrapSnapshot = true;
				tag.alignment = text.alignment;
				tag.hasAlignmentSnapshot = true;
				tag.authoredFont = text.font;
				tag.authoredFontSharedMaterial = text.fontSharedMaterial;
				tag.hasFontSnapshot = true;
				PreferAuthoredRay(out bool authoredRay);
				tag.authoredRaycastTarget = authoredRay;
				tag.hasRaycastSnapshot = true;
				tag.hasSnapshot = true;
			}
			else if (!tag.hasSnapshot) {
				tag.characterSpacing = text.characterSpacing;
				tag.lineSpacing = text.lineSpacing;
				tag.fontStyle = text.fontStyle;
				tag.outlineWidth = text.outlineWidth;
				tag.outlineColor = text.outlineColor;
				tag.hasSnapshot = true;
			}
			if (!tag.hasWrapSnapshot) {
				tag.enableWordWrapping = text.enableWordWrapping;
				tag.overflowMode = text.overflowMode;
				tag.margin = text.margin;
				tag.hasWrapSnapshot = true;
			}
			if (!tag.hasAlignmentSnapshot) {
				tag.alignment = text.alignment;
				tag.hasAlignmentSnapshot = true;
			}
			if (!tag.hasFontSnapshot) {
				tag.authoredFont = text.font;
				tag.authoredFontSharedMaterial = text.fontSharedMaterial;
				tag.hasFontSnapshot = true;
			}
			if (!tag.hasRaycastSnapshot) {
				// Prefer AuthoredGraphicRaycasts when ClearNonFace / ClearLabel already flipped current
				// (otherwise leave-theme restores poisoned false).
				PreferAuthoredRay(out bool authoredRay2);
				tag.authoredRaycastTarget = authoredRay2;
				tag.hasRaycastSnapshot = true;
			}
		}

		static void RestoreNomadTypography(TMP_Text text) {
			if (text == null) return;
			var tag = text.GetComponent<SpzUiThemeDesignTypography>();
			if (tag == null) return;
			// Font/material MUST come before outlineWidth. Setting outline on the Nomad
			// material instance rebinds TMP to the wrong atlas → garbled glyphs after Restore SPZ
			// (same class of bug as TMP runtime font+outline swap).
			if (tag.hasFontSnapshot) {
				text.font = tag.authoredFont;
				if (tag.authoredFontSharedMaterial != null)
					text.fontSharedMaterial = tag.authoredFontSharedMaterial;
				else if (tag.authoredFont != null && tag.authoredFont.material != null)
					text.fontSharedMaterial = tag.authoredFont.material;
			}
			if (tag.hasSnapshot) {
				text.characterSpacing = tag.characterSpacing;
				text.lineSpacing = tag.lineSpacing;
				text.fontStyle = tag.fontStyle;
				TrySetNomadOutline(text, tag.outlineWidth, tag.outlineColor);
			}
			if (tag.hasWrapSnapshot) {
				text.enableWordWrapping = tag.enableWordWrapping;
				text.overflowMode = tag.overflowMode;
				text.margin = tag.margin;
			}
			if (tag.hasAlignmentSnapshot)
				text.alignment = tag.alignment;
			if (tag.hasRaycastSnapshot)
				text.raycastTarget = tag.authoredRaycastTarget;
			try {
				text.UpdateMeshPadding();
				text.ForceMeshUpdate(ignoreActiveState: true);
			}
			catch (Exception) {
				// Headless / incomplete TMP — spacing/font still restored above.
			}
			// ForceMeshUpdate / outline clear can leave fontMaterial as "(Instance)".
			// Re-bind the authored shared material so Restore SPZ matches builtin litmus (CFG / strip labels).
			if (tag.hasFontSnapshot && tag.authoredFontSharedMaterial != null)
				text.fontSharedMaterial = tag.authoredFontSharedMaterial;
		}

		/// <summary>Swap BoundChrome TMP to Roboto Regular when Nomad theme is active.</summary>
		static void ApplyNomadUiFont(TMP_Text text) {
			if (text == null) return;
			var font = ResolveNomadUiFont();
			if (font == null) return;
			text.font = font;
			if (font.material != null)
				text.fontSharedMaterial = font.material;
		}

		/// <summary>Open tracking for sculpt-chrome labels + Roboto.</summary>
		static void ApplyNomadTypographyMetrics(TMP_Text text) {
			if (text == null) return;
			ApplyNomadUiFont(text);
			if (text.font == null) return;
			text.characterSpacing = NomadLabelCharacterSpacing;
			// Soft dark fringe so reverse-out type (DEP, etc.) stays legible on flat cells.
			TrySetNomadOutline(text, 0.18f, new Color(0.05f, 0.05f, 0.07f, 0.72f));
		}

		/// <summary>Workflow / compact vertical strip: Roboto + uppercase stack with open tracking.</summary>
		static void ApplyNomadStripLabelMetrics(TMP_Text text) {
			if (text == null) return;
			ApplyNomadUiFont(text);
			if (text.font == null) return;
			text.fontStyle = FontStyles.UpperCase;
			text.characterSpacing = NomadStripLabelCharacterSpacing;
			// Authored SPZ stacks use ~-17…-30; ease so letters breathe without overflowing the cell.
			if (text.lineSpacing < NomadStripLabelLineSpacing)
				text.lineSpacing = NomadStripLabelLineSpacing;
			TrySetNomadOutline(text, 0.22f, new Color(0.04f, 0.04f, 0.06f, 0.78f));
		}

		/// <summary>
		/// TMP outline needs a live font material; EditMode / freshly-created TMP can NRE in SetOutlineThickness.
		/// Uses fontMaterial (per-text instance) so shared SDF materials are not permanently outlined —
		/// otherwise Restore SPZ can leave polluted atlases / mismatched font+material pairs.
		/// </summary>
		static void TrySetNomadOutline(TMP_Text text, float width, Color color) {
			if (text == null) return;
			if (text.font == null && text.fontSharedMaterial == null)
				return;
			try {
				// Touch fontMaterial so outline writes an instance, not the font asset's shared material.
				_ = text.fontMaterial;
				text.outlineWidth = width;
				text.outlineColor = color;
			}
			catch (Exception) {
				// Headless / incomplete TMP material — skip fringe; color+font still applied.
			}
		}

		/// <summary>
		/// Ensures a centered <c>MonolithLineIcon</c> under <paramref name="owner"/> and hides authored
		/// icon Images named icon/Icon (and preserveAspect glyph faces). Restores when builtin default is active.
		/// </summary>
		public static void ApplyControlLineIcon(Transform owner, StudioLineIcon glyph, float sizePx = 22f) {
			ApplyControlLineIconAt(owner, glyph, sizePx, Vector2.zero);
		}

		/// <summary>
		/// Horizontal label buttons (SD SERV / 3D SERV): Monolith on the left so a centered glyph
		/// cannot stamp over the label. Authored folder silhouettes are hidden via <see cref="HideAuthoredIconsUnder"/>.
		/// </summary>
		public static void ApplyControlLineIconLeading(Transform owner, StudioLineIcon glyph, float sizePx = 16f, float padLeft = 6f) {
			if (owner == null) return;
			if (!ShouldRecolorBoundChrome) {
				// Leading rewrites Monolith RT anchors — full unwind (not ApplyControlLineIconAt alone).
				RestoreBoundChromeUnder(owner);
				return;
			}
			ApplyControlLineIconAt(owner, glyph, sizePx, Vector2.zero);
			Transform iconT = FindDirectChildIncludingInactive(owner, ControlLineIconChildName);
			var rt = iconT as RectTransform;
			if (rt == null) return;
			SnapshotToolFaceLayout(rt);
			rt.anchorMin = new Vector2(0f, 0.5f);
			rt.anchorMax = new Vector2(0f, 0.5f);
			rt.pivot = new Vector2(0.5f, 0.5f);
			rt.anchoredPosition = new Vector2(padLeft + sizePx * 0.5f, 0f);
			rt.sizeDelta = new Vector2(sizePx, sizePx);
		}

		/// <summary>Same as <see cref="ApplyControlLineIcon"/> with an explicit anchored position (icon-above-label cells).</summary>
		public static void ApplyControlLineIconAt(Transform owner, StudioLineIcon glyph, float sizePx, Vector2 anchoredPosition) {
			if (owner == null) return;
			// Transform.Find skips inactive children — must scan manually or leave→re-Apply duplicates icons.
			Transform iconT = FindDirectChildIncludingInactive(owner, ControlLineIconChildName);
			if (!ShouldRecolorBoundChrome) {
				if (iconT != null)
					iconT.gameObject.SetActive(false);
				RestoreHiddenAuthoredIconsUnder(owner);
				return;
			}
			HideAuthoredIconsUnder(owner);
			bool created = false;
			if (iconT == null) {
				var go = new GameObject(ControlLineIconChildName, typeof(RectTransform));
				go.transform.SetParent(owner, false);
				iconT = go.transform;
				var imgNew = go.AddComponent<Image>();
				imgNew.raycastTarget = false;
				imgNew.preserveAspect = true;
				created = true;
			}
			iconT.gameObject.SetActive(true);
			var rt = iconT as RectTransform;
			if (rt != null) {
				rt.anchorMin = new Vector2(0.5f, 0.5f);
				rt.anchorMax = new Vector2(0.5f, 0.5f);
				rt.pivot = new Vector2(0.5f, 0.5f);
				rt.anchoredPosition = anchoredPosition;
				rt.sizeDelta = new Vector2(sizePx, sizePx);
			}
			var icon = iconT.GetComponent<Image>();
			if (icon != null) {
				icon.sprite = UiRuntimeSprites.GetLineIcon(glyph);
				icon.enabled = true;
				ApplyLineIconTint(icon);
			}
			if (created)
				iconT.SetAsLastSibling();
		}

		/// <summary>
		/// Nomad sculpt strip cell: thin line icon upper-center, label band underneath (Roboto).
		/// Label RectTransforms are snapshotted for <see cref="RestoreBoundChromeUnder"/>.
		/// Workflow strip (PROJ MASK / NO COLOR / …): compact type + tight icon→label leading;
		/// 2-line caps stay inside the cell (no overflow past the rounded shell).
		/// </summary>
		/// <param name="stripUppercase">True = workflow PROJ MASK style (uppercase stack); false = title-case tool names (Paint/Smudge).</param>
		public static void ApplyNomadStackedToolCell(
			Transform cell,
			StudioLineIcon glyph,
			Color labelColor,
			float iconPx = 20f,
			Func<TMP_Text, bool> includeLabel = null,
			bool stripUppercase = true) {
			if (cell == null) return;
			if (!ShouldRecolorBoundChrome) {
				// Leave litmus: full BoundChrome unwind (label rects, typography, Monolith, sprites).
				RestoreBoundChromeUnder(cell);
				return;
			}
			// Compact strip: icon in upper band, label below — center+yLift collided with labelMaxY 0.52
			// (TOTAL OBJ icon/text overlap until click retheme).
			float labelMaxY = stripUppercase ? 0.48f : 0.36f;
			float yLift = stripUppercase
				? Mathf.Max(2.5f, iconPx * 0.18f)
				: Mathf.Max(3f, iconPx * 0.18f);
			ApplyControlLineIconAt(cell, glyph, iconPx, stripUppercase ? Vector2.zero : new Vector2(0f, yLift));
			if (stripUppercase) {
				Transform iconT = FindDirectChildIncludingInactive(cell, ControlLineIconChildName);
				var iconRt = iconT as RectTransform;
				if (iconRt != null) {
					iconRt.anchorMin = new Vector2(0.5f, 0.74f);
					iconRt.anchorMax = new Vector2(0.5f, 0.74f);
					iconRt.pivot = new Vector2(0.5f, 0.5f);
					iconRt.anchoredPosition = Vector2.zero;
				}
			}
			foreach (var tmp in cell.GetComponentsInChildren<TMP_Text>(true)) {
				if (tmp == null) continue;
				if (includeLabel != null && !includeLabel(tmp))
					continue;
				var lrt = tmp.rectTransform;
				if (lrt != null) {
					SnapshotToolFaceLayout(lrt);
					lrt.anchorMin = new Vector2(0.08f, 0.04f);
					lrt.anchorMax = new Vector2(0.92f, labelMaxY);
					lrt.pivot = new Vector2(0.5f, 0.5f);
					lrt.anchoredPosition = Vector2.zero;
					lrt.offsetMin = Vector2.zero;
					lrt.offsetMax = Vector2.zero;
					lrt.sizeDelta = Vector2.zero;
				}
				// Snapshot authored alignment BEFORE forcing Center (otherwise restore keeps Nomad align).
				SnapshotNomadTypography(tmp);
				tmp.alignment = TextAlignmentOptions.Center;
				tmp.enableAutoSizing = false;
				// Do NOT clear raycast before BoundChrome snapshot (Pass9/10 poison class).
				// StripLabel / ApplyBoundChromeTmp → ClearLabelRaycastIfUnderSelectable owns the clear.
				if (stripUppercase) {
					// Capture authored design pt first — never overwrite designPt with compact display
					// size (that left PROJ MASK / COLOR / TOTAL stuck after Restore SPZ → blend over OG).
					ResolveOrCaptureDesignFontPt(tmp, 14f);
					// Do NOT use StripLabel here — its outline 0.22 + tracking 18 ghost 2-line caps
					// after click retheme (WHERE EMPTY / TOTAL OBJ double-glyph look).
					SnapshotAuthoredGraphic(tmp);
					ApplyTmpScaledCaptured(tmp, labelColor, 14f);
					ApplyNomadUiFont(tmp);
					if (tmp.font != null)
						tmp.fontStyle = FontStyles.UpperCase;
					ClearLabelRaycastIfUnderSelectable(tmp);
					ApplyWorkflowStackedLabelMetrics(tmp);
					const float stackDisplayPt = 10f; // +2 from prior 8pt; leading stays mild
					tmp.fontSize = stackDisplayPt * Mathf.Clamp(_active.fontScale, ScaleTokenMin, ScaleTokenMax);
				}
				else
					ApplyBoundChromeTmp(tmp, labelColor, 11f);
			}
		}

		/// <summary>
		/// After strip uppercase metrics: compact type + tight leading so PROJ MASK / WHERE EMPTY
		/// stay inside the cell (no glyph spill past the shell).
		/// </summary>
		static void ApplyWorkflowStackedLabelMetrics(TMP_Text text) {
			if (text == null) return;
			// Narrow ribbon: keep tracking mild; strip default 18 forces wrap/overflow.
			text.characterSpacing = 1f;
			// Mild leading — StripLabel -12 + outline 0.22 read as ghosted double glyphs after click retheme.
			text.lineSpacing = -6f;
			text.enableWordWrapping = true;
			// Overflow (not Truncate): Truncate ate the second word ("MASK"/"COLOR") until layout
			// settled on click — theme-apply looked like PROJ / NO / TOTAL only.
			text.overflowMode = TextOverflowModes.Overflow;
			text.margin = new Vector4(1f, 0f, 1f, 1f);
			// Kill StripLabel fringe if a prior path applied it — outline looks like double text.
			TrySetNomadOutline(text, 0f, new Color(0f, 0f, 0f, 0f));
			try {
				text.UpdateMeshPadding();
				text.ForceMeshUpdate(ignoreActiveState: true);
			}
			catch (Exception) {
				// Headless TMP — spacing still applied.
			}
		}

		/// <summary>
		/// Like <see cref="Transform.Find(string)"/> for a direct child, but includes inactive objects
		/// (Unity's Find skips inactive children and would duplicate Monolith overlays on re-Apply).
		/// </summary>
		public static Transform FindDirectChildIncludingInactive(Transform parent, string childName) {
			if (parent == null || string.IsNullOrEmpty(childName)) return null;
			for (int i = 0; i < parent.childCount; i++) {
				Transform child = parent.GetChild(i);
				if (child != null && child.name == childName)
					return child;
			}
			return null;
		}

		/// <summary>Deactivates MonolithLineIcon / ActiveBar / fill-thumb overlay children and restores authored icon Images under <paramref name="root"/>.</summary>
		public static void RestoreControlLineIconsUnder(Transform root) {
			if (root == null) return;
			foreach (var t in root.GetComponentsInChildren<Transform>(true)) {
				if (t == null) continue;
				if (t.name == ControlLineIconChildName
				    || t.name == FillThumbOverlayChildName
				    || t.name == "MonolithActiveBar")
					t.gameObject.SetActive(false);
			}
			RestoreHiddenAuthoredIconsUnder(root);
		}

		static void HideAuthoredIconsUnder(Transform owner) {
			if (owner == null) return;
			foreach (var img in owner.GetComponentsInChildren<Image>(true)) {
				if (img == null) continue;
				string n = img.gameObject.name ?? "";
				if (n == ControlLineIconChildName || n == "LineIcon" || n == "MonolithActiveBar" || n == FillThumbOverlayChildName)
					continue;
				// Real Toggle ON glyphs must stay (Settings / context menus); tool cells hide those explicitly.
				if (IsToggleCheckmarkGraphic(img))
					continue;
				// Never disable a Selectable's targetGraphic — dead clicks under Nomad (name may contain "Icon").
				if (IsSelectableTargetGraphic(img))
					continue;
				if (IsUiMaskGraphic(img))
					continue;
				// Name match OR any non-solid sprite glyph. SERV folder Images often ship
				// preserveAspect=false and names like "Image" — IsAuthoredIconFace alone left
				// folder+Bullseye stacked on SD SERV (user litmus).
				if (!IsAuthoredIconImageName(n) && !IsAuthoredIconFace(img) && !IsNonSolidDecorativeGlyph(img))
					continue;
				var tag = img.GetComponent<SpzUiThemeHiddenGraphic>();
				if (tag == null) {
					tag = img.gameObject.AddComponent<SpzUiThemeHiddenGraphic>();
					tag.wasEnabled = img.enabled;
					tag.hasSnapshot = true;
				}
				else if (!tag.hasSnapshot) {
					tag.wasEnabled = img.enabled;
					tag.hasSnapshot = true;
				}
				img.enabled = false;
			}
		}

		/// <summary>
		/// Drawn sprite that is not the solid plate / SoftRect — hide under Monolith even when
		/// preserveAspect is off (common for prefab folder silhouettes on SERV strip).
		/// </summary>
		static bool IsNonSolidDecorativeGlyph(Image img) {
			if (img == null || img.sprite == null) return false;
			if (UiRuntimeSprites.IsSolidRect(img.sprite)) return false;
			if (UiRuntimeSprites.IsNomadSliderSegmentTile(img.sprite)) return false;
			if (img.type == Image.Type.Filled) return false;
			return true;
		}

		/// <summary>True when <paramref name="img"/> is any ancestor Selectable's click/raycast face.</summary>
		public static bool IsSelectableTargetGraphic(Image img) {
			if (img == null) return false;
			var sel = img.GetComponentInParent<Selectable>(true);
			return sel != null && ReferenceEquals(sel.targetGraphic, img);
		}

		static void RestoreHiddenAuthoredIconsUnder(Transform root) {
			if (root == null) return;
			var tags = root.GetComponentsInChildren<SpzUiThemeHiddenGraphic>(true);
			for (int i = 0; i < tags.Length; i++) {
				var tag = tags[i];
				if (tag == null) continue;
				var g = tag.GetComponent<Graphic>();
				if (g != null && tag.hasSnapshot)
					g.enabled = tag.wasEnabled;
				if (Application.isPlaying)
					UnityEngine.Object.Destroy(tag);
				else
					UnityEngine.Object.DestroyImmediate(tag);
			}
		}

		static bool IsAuthoredIconImageName(string name) {
			if (string.IsNullOrEmpty(name)) return false;
			if (name.IndexOf("Monolith", StringComparison.OrdinalIgnoreCase) >= 0)
				return false;
			// Addon compact-action glyphs (Save/Load/Trash). Keep them visible under Nomad hide.
			if (name.Equals("LineIcon", StringComparison.Ordinal))
				return false;
			// Prefer explicit icon object names. Avoid bare IndexOf("Icon") alone for *Button faces —
			// those are gated out via IsSelectableTargetGraphic; still tighten matching.
			if (name.Equals("icon", StringComparison.OrdinalIgnoreCase)
				|| name.Equals("Icon", StringComparison.Ordinal)
				|| name.StartsWith("icon_", StringComparison.OrdinalIgnoreCase)
				|| name.EndsWith("_icon", StringComparison.OrdinalIgnoreCase)
				|| name.EndsWith("Icon", StringComparison.Ordinal))
				return true;
			// Compound child labels like "BrushIcon" / "Smudge Icon" — not "...IconButton" root faces.
			if (name.IndexOf("Icon", StringComparison.OrdinalIgnoreCase) < 0)
				return false;
			if (name.EndsWith("Button", StringComparison.OrdinalIgnoreCase)
				|| name.EndsWith("Toggle", StringComparison.OrdinalIgnoreCase)
				|| name.EndsWith("Selectable", StringComparison.OrdinalIgnoreCase))
				return false;
			return true;
		}

		/// <summary>
		/// Hides an authored Graphic under Nomad (tick / secondary chrome / launcher TMP) and snapshots for Restore SPZ.
		/// No-op on builtin default (silo).
		/// </summary>
		public static void HideAuthoredGraphicForTheme(Graphic graphic) {
			if (graphic == null) return;
			if (!ShouldRecolorBoundChrome) {
				var leaveTag = graphic.GetComponent<SpzUiThemeHiddenGraphic>();
				if (leaveTag != null) {
					if (leaveTag.hasSnapshot)
						graphic.enabled = leaveTag.wasEnabled;
					if (Application.isPlaying)
						UnityEngine.Object.Destroy(leaveTag);
					else
						UnityEngine.Object.DestroyImmediate(leaveTag);
				}
				RestoreAuthoredGraphic(graphic);
				return;
			}
			// Never disable a Selectable click/raycast face (dead UI under Nomad).
			if (graphic is Image img && IsSelectableTargetGraphic(img))
				return;
			var tag = graphic.GetComponent<SpzUiThemeHiddenGraphic>();
			if (tag == null) {
				tag = graphic.gameObject.AddComponent<SpzUiThemeHiddenGraphic>();
				tag.wasEnabled = graphic.enabled;
				tag.hasSnapshot = true;
			}
			else if (!tag.hasSnapshot) {
				tag.wasEnabled = graphic.enabled;
				tag.hasSnapshot = true;
			}
			graphic.enabled = false;
		}

		const string FillThumbOverlayChildName = "NomadFillThumbOverlay";

		/// <summary>
		/// Nomad sculpt vertical slider: charcoal pill track, segmented coral fill, bullseye thumb.
		/// Horizontal sliders get pill + solid accent fill + handle tint only (no segment tile).
		/// When <see cref="SpzUiThemeNomadFillThumb"/> is present (camera FOV), routes to fill-as-thumb chrome.
		/// </summary>
		public static void ApplyNomadSliderChrome(Slider slider) {
			if (slider == null) return;
			// Leave/builtin first — FillThumb marker must not skip Restore and re-Nomad FOV (gen litmus).
			if (!ShouldRecolorBoundChrome) {
				RestoreBoundChromeUnder(slider.transform);
				return;
			}
			var fillThumb = slider.GetComponent<SpzUiThemeNomadFillThumb>();
			if (fillThumb != null) {
				ApplyNomadFillThumbSliderChrome(slider, fillThumb.icon);
				return;
			}
			var t = _active;
			bool vertical = slider.direction == Slider.Direction.BottomToTop
				|| slider.direction == Slider.Direction.TopToBottom;

			Image bg = ResolveSliderTrackImage(slider);
			if (bg != null) {
				ApplyBoundChromeGraphic(bg, t.fieldBg);
				ApplyRoundedControlSprite(bg, markEligible: true);
			}

			if (slider.fillRect != null) {
				var fill = slider.fillRect.GetComponent<Image>();
				if (fill != null) {
					ApplyRoundedControlSprite(fill, markEligible: true);
					if (vertical) {
						fill.sprite = UiRuntimeSprites.NomadSliderSegmentTile;
						fill.type = Image.Type.Tiled;
						ApplyBoundChromeGraphic(fill, ResolveNomadSliderFillColor(t));
					}
					else {
						fill.sprite = UiRuntimeSprites.SolidRect;
						fill.type = Image.Type.Simple;
						ApplyBoundChromeGraphic(fill, t.accent);
					}
				}
			}

			if (slider.handleRect != null) {
				RestoreControlLineIconsUnder(slider.handleRect);
				var handle = slider.handleRect.GetComponent<Image>();
				if (handle != null) {
					ApplyRoundedControlSprite(handle, markEligible: true);
					if (vertical) {
						SnapshotSliderHandleLayout(slider.handleRect);
						handle.sprite = UiRuntimeSprites.GetLineIcon(StudioLineIcon.Bullseye);
						handle.type = Image.Type.Simple;
						handle.preserveAspect = true;
						ApplyBoundChromeIconTint(handle, t.iconTint);
						var hrt = slider.handleRect;
						if (hrt != null) {
							float s = Mathf.Clamp(Mathf.Max(hrt.sizeDelta.x, hrt.sizeDelta.y), 18f, 28f);
							hrt.sizeDelta = new Vector2(s, s);
						}
					}
					else {
						ApplyBoundChromeGraphic(handle, t.handle);
					}
				}
			}
		}

		/// <summary>
		/// Nomad camera FOV style: charcoal pill track, mustard <b>fill is the slider</b>,
		/// Camera line icon centered on the fill with a slight dark overlay (moves with fill animation).
		/// Handle plate is transparent (hit target only). Gates on <see cref="ShouldRecolorBoundChrome"/>.
		/// </summary>
		public static void ApplyNomadFillThumbSliderChrome(
			Slider slider, StudioLineIcon icon = StudioLineIcon.Camera) {
			if (slider == null) return;
			if (!ShouldRecolorBoundChrome) {
				RestoreBoundChromeUnder(slider.transform);
				return;
			}
			var t = _active;

			Image bg = ResolveSliderTrackImage(slider);
			if (bg != null) {
				ApplyBoundChromeGraphic(bg, t.fieldBg);
				ApplyRoundedControlSprite(bg, markEligible: true);
			}

			if (slider.fillRect != null) {
				var fill = slider.fillRect.GetComponent<Image>();
				if (fill != null) {
					ApplyRoundedControlSprite(fill, markEligible: true);
					fill.sprite = UiRuntimeSprites.SolidRect;
					fill.type = Image.Type.Simple;
					fill.preserveAspect = false;
					ApplyBoundChromeGraphic(fill, t.accent);
				}
				ApplyFillThumbIconOverlay(slider, slider.fillRect, icon);
			}

			if (slider.handleRect != null) {
				RestoreControlLineIconsUnder(slider.handleRect);
				SnapshotSliderHandleLayout(slider.handleRect);
				DisableSliderHandleAspectFitters(slider.handleRect);
				var handle = slider.handleRect.GetComponent<Image>();
				if (handle != null) {
					ApplyRoundedControlSprite(handle, markEligible: true);
					handle.sprite = UiRuntimeSprites.SolidRect;
					handle.type = Image.Type.Simple;
					handle.preserveAspect = false;
					// Transparent plate — fill carries the Nomad color; keep raycast for drag.
					ApplyBoundChromeGraphic(handle, new Color(t.accent.r, t.accent.g, t.accent.b, 0f));
					handle.raycastTarget = true;
				}
				foreach (var tmp in slider.handleRect.GetComponentsInChildren<TMP_Text>(true)) {
					if (tmp == null) continue;
					HideAuthoredGraphicForTheme(tmp);
				}
			}
		}

		/// <summary>Track Image for slider chrome — prefer Background child; never the handle plate.</summary>
		static Image ResolveSliderTrackImage(Slider slider) {
			if (slider == null) return null;
			Transform bgT = FindDirectChildIncludingInactive(slider.transform, "Background");
			if (bgT != null) {
				var bg = bgT.GetComponent<Image>();
				if (bg != null) return bg;
			}
			var root = slider.GetComponent<Image>();
			if (root != null
			    && root.rectTransform != slider.fillRect
			    && root.rectTransform != slider.handleRect)
				return root;
			if (slider.targetGraphic is Image tg
			    && tg.rectTransform != slider.handleRect
			    && tg.rectTransform != slider.fillRect)
				return tg;
			return null;
		}

		/// <summary>Camera (or other) glyph + soft dark disc centered on fill; counter-rotated when the slider GO is z-rotated (FOV prefab).</summary>
		static void ApplyFillThumbIconOverlay(Slider slider, RectTransform fillRect, StudioLineIcon icon) {
			if (fillRect == null) return;
			float counterZ = 0f;
			if (slider != null)
				counterZ = -slider.transform.localEulerAngles.z;

			Transform overlayT = FindDirectChildIncludingInactive(fillRect, FillThumbOverlayChildName);
			if (overlayT == null) {
				var go = new GameObject(FillThumbOverlayChildName, typeof(RectTransform));
				go.transform.SetParent(fillRect, false);
				overlayT = go.transform;
				var imgNew = go.AddComponent<Image>();
				imgNew.raycastTarget = false;
				imgNew.preserveAspect = true;
			}
			overlayT.gameObject.SetActive(true);
			var overlayRt = overlayT as RectTransform;
			if (overlayRt != null) {
				overlayRt.anchorMin = new Vector2(0.5f, 0.5f);
				overlayRt.anchorMax = new Vector2(0.5f, 0.5f);
				overlayRt.pivot = new Vector2(0.5f, 0.5f);
				overlayRt.anchoredPosition = Vector2.zero;
				overlayRt.sizeDelta = new Vector2(30f, 30f);
				overlayRt.localEulerAngles = new Vector3(0f, 0f, counterZ);
			}
			var overlayImg = overlayT.GetComponent<Image>();
			if (overlayImg != null) {
				overlayImg.sprite = UiRuntimeSprites.CircleFilled;
				overlayImg.type = Image.Type.Simple;
				overlayImg.enabled = true;
				ApplyBoundChromeGraphic(overlayImg, new Color(0.12f, 0.11f, 0.10f, 0.28f));
			}

			ApplyControlLineIcon(fillRect, icon, 22f);
			Transform iconT = FindDirectChildIncludingInactive(fillRect, ControlLineIconChildName);
			if (iconT != null) {
				iconT.SetAsLastSibling();
				var iconRt = iconT as RectTransform;
				if (iconRt != null)
					iconRt.localEulerAngles = new Vector3(0f, 0f, counterZ);
				var iconImg = iconT.GetComponent<Image>();
				if (iconImg != null)
					ApplyBoundChromeGraphic(iconImg, new Color(0.18f, 0.15f, 0.12f, 0.92f));
			}
		}

		static void SnapshotSliderHandleLayout(RectTransform handleRect) {
			if (handleRect == null) return;
			var tag = handleRect.GetComponent<SpzUiThemeSliderHandleLayout>();
			if (tag == null) {
				tag = handleRect.gameObject.AddComponent<SpzUiThemeSliderHandleLayout>();
				tag.authoredSizeDelta = handleRect.sizeDelta;
				tag.hasSnapshot = true;
			}
			else if (!tag.hasSnapshot) {
				tag.authoredSizeDelta = handleRect.sizeDelta;
				tag.hasSnapshot = true;
			}
		}

		static void DisableSliderHandleAspectFitters(RectTransform handleRect) {
			if (handleRect == null) return;
			var tag = handleRect.GetComponent<SpzUiThemeSliderHandleLayout>();
			if (tag == null) {
				tag = handleRect.gameObject.AddComponent<SpzUiThemeSliderHandleLayout>();
				tag.authoredSizeDelta = handleRect.sizeDelta;
				tag.hasSnapshot = true;
			}
			var opt = handleRect.GetComponent<OptimizedAspectRatioFitter>();
			if (opt != null) {
				if (!tag.hasAspectFitterSnapshot) {
					tag.authoredAspectFitterEnabled = opt.enabled;
					tag.hasAspectFitterSnapshot = true;
				}
				opt.enabled = false;
			}
			var asp = handleRect.GetComponent<AspectRatioFitter>();
			if (asp != null) {
				if (!tag.hasUnityAspectFitterSnapshot) {
					tag.authoredUnityAspectFitterEnabled = asp.enabled;
					tag.hasUnityAspectFitterSnapshot = true;
				}
				asp.enabled = false;
			}
		}

		static void RestoreSliderHandleLayoutsUnder(Transform root) {
			if (root == null) return;
			var tags = root.GetComponentsInChildren<SpzUiThemeSliderHandleLayout>(true);
			for (int i = 0; i < tags.Length; i++) {
				var tag = tags[i];
				if (tag == null) continue;
				var rt = tag.transform as RectTransform;
				if (rt != null && tag.hasSnapshot)
					rt.sizeDelta = tag.authoredSizeDelta;
				if (tag.hasAspectFitterSnapshot) {
					var opt = tag.GetComponent<OptimizedAspectRatioFitter>();
					if (opt != null)
						opt.enabled = tag.authoredAspectFitterEnabled;
				}
				if (tag.hasUnityAspectFitterSnapshot) {
					var asp = tag.GetComponent<AspectRatioFitter>();
					if (asp != null)
						asp.enabled = tag.authoredUnityAspectFitterEnabled;
				}
				if (Application.isPlaying)
					UnityEngine.Object.Destroy(tag);
				else
					UnityEngine.Object.DestroyImmediate(tag);
			}
		}

		/// <summary>Muted coral fill (Nomad sculpt) — danger token darkened toward terracotta.</summary>
		public static Color ResolveNomadSliderFillColor(ThemeTokens tokens) {
			Color coral = new Color(0.72f, 0.38f, 0.34f, 1f);
			return Color.Lerp(tokens.danger, coral, 0.55f);
		}

		public static JObject GetThemeResult() {
			return new JObject {
				["success"] = true,
				["theme_id"] = _activeThemeId,
				["tokens"] = SerializeTokens(_active),
				["token_schema"] = BuildTokenSchema(),
				["reserved_token_names"] = new JArray(ReservedTokenNames),
				["surfaces"] = BuildSurfaces(),
				["addon_rpc_theme_version"] = ThemeApiVersion,
				["ui_scale_source"] = "chrome",
				["persistence"] = "player_prefs",
				["persisted_theme_id"] = PlayerPrefs.GetString(PrefsActiveThemeId, ""),
				["line_icons"] = ListLineIconNames(),
				["composes_with"] = new JArray {
					"spz.cmd.set_ui_scale",
					"spz.cmd.list_ui_targets",
					"spz.cmd.set_ui_target_active",
					"spz.cmd.set_skybox_color",
					"spz.cmd.set_editor_layout",
				},
			};
		}

		public static JObject ListThemesResult() {
			var themes = new JArray {
				SerializeCatalogEntry(DefaultThemeId, "StableProjectorz default", "builtin",
					string.Equals(_activeThemeId, DefaultThemeId, StringComparison.Ordinal)),
			};
			var ids = new List<string>(RegisteredThemes.Keys);
			ids.Sort(StringComparer.Ordinal);
			foreach (string id in ids) {
				ThemePreset preset = RegisteredThemes[id];
				themes.Add(SerializeCatalogEntry(preset.id, preset.label, "registered",
					string.Equals(_activeThemeId, preset.id, StringComparison.Ordinal), preset.owner));
			}

			bool activeKnown = string.Equals(_activeThemeId, DefaultThemeId, StringComparison.Ordinal)
				|| RegisteredThemes.ContainsKey(_activeThemeId);
			var result = new JObject {
				["success"] = true,
				["themes"] = themes,
				["active_theme_id"] = _activeThemeId,
				["registered_count"] = RegisteredThemes.Count,
			};
			if (!activeKnown)
				result["active_orphan"] = true;
			return result;
		}

		public static bool TryRegisterTheme(
			string themeId, string label, JObject tokenValues, string owner, out string error) {
			error = null;
			if (!TryNormalizeThemeId(themeId, out themeId, out error))
				return false;
			if (string.Equals(themeId, DefaultThemeId, StringComparison.Ordinal)) {
				error = $"Builtin theme '{DefaultThemeId}' cannot be replaced";
				return false;
			}

			label = label != null ? label.Trim() : "";
			if (label.Length == 0)
				label = themeId;
			if (label.Length > kMaxLabelChars) {
				error = $"label must contain at most {kMaxLabelChars} characters";
				return false;
			}
			owner = owner != null ? owner.Trim() : "";
			if (tokenValues == null || !tokenValues.HasValues) {
				error = "tokens must contain at least one supported token";
				return false;
			}

			var candidate = Defaults.Clone();
			if (!TryOverlayTokens(candidate, tokenValues, out error))
				return false;
			bool replacing = RegisteredThemes.ContainsKey(themeId);
			if (!replacing && RegisteredThemes.Count >= kMaxRegisteredThemes) {
				error = $"Registered theme cap is {kMaxRegisteredThemes}";
				return false;
			}

			RegisteredThemes[themeId] = new ThemePreset {
				id = themeId,
				label = label,
				owner = owner,
				tokens = candidate,
			};
			return true;
		}

		public static bool TryUnregisterTheme(string themeId, out string error) {
			error = null;
			if (!TryNormalizeThemeId(themeId, out themeId, out error))
				return false;
			if (string.Equals(themeId, DefaultThemeId, StringComparison.Ordinal)) {
				error = $"Builtin theme '{DefaultThemeId}' cannot be removed";
				return false;
			}
			if (!RegisteredThemes.Remove(themeId)) {
				error = $"Registered theme not found: {themeId}";
				return false;
			}
			// Active id may become an orphan until reset_theme; callers that own the preset
			// (e.g. NomadThemeSPZ unload) must ResetTheme before unregister when desired.
			return true;
		}

		/// <summary>
		/// Foundation-compatible overload: token bodies replace from built-in defaults.
		/// </summary>
		public static bool TryApplyTheme(string themeId, JObject tokenValues, out string error) {
			return TryApplyTheme(themeId, tokenValues, "replace", out error);
		}

		/// <summary>
		/// Applies a token body or registered preset atomically using P1 forms A/B/C.
		/// </summary>
		public static bool TryApplyTheme(string themeId, JObject tokenValues, string mode, out string error) {
			error = null;
			if (!TryNormalizeThemeId(themeId, out themeId, out error))
				return false;
			mode = mode != null ? mode.Trim().ToLowerInvariant() : "replace";
			if (mode.Length == 0)
				mode = "replace";
			if (mode != "replace" && mode != "patch") {
				error = "mode must be 'replace' or 'patch'";
				return false;
			}

			bool hasTokens = tokenValues != null;
			if (hasTokens && !tokenValues.HasValues) {
				error = "tokens must contain at least one supported token";
				return false;
			}
			bool hasPreset = TryGetPresetTokens(themeId, out ThemeTokens presetTokens);
			if (!hasTokens && !hasPreset) {
				error = $"Unknown theme_id '{themeId}'; provide tokens or register the preset first";
				return false;
			}

			ThemeTokens candidate;
			if (hasPreset && hasTokens) {
				// First apply / replace: preset + overrides. Patch while that preset is already
				// active: keep runtime overrides (e.g. ribbon_icon_only) instead of rebuilding
				// from the registered snapshot.
				bool patchWhileActive = mode == "patch"
					&& string.Equals(_activeThemeId, themeId, StringComparison.Ordinal);
				candidate = patchWhileActive ? _active.Clone() : presetTokens.Clone();
			}
			else if (hasPreset)
				candidate = mode == "patch" ? _active.Clone() : presetTokens.Clone();
			else
				candidate = mode == "patch" ? _active.Clone() : Defaults.Clone();

			// A complete preset overlays the active base in form B patch. Form C already
			// selected the preset as its base, and mode intentionally does not alter it.
			if (hasPreset && !hasTokens && mode == "patch")
				OverlayTokens(candidate, presetTokens);
			if (hasTokens && !TryOverlayTokens(candidate, tokenValues, out error))
				return false;

			_activeThemeId = themeId;
			_active = candidate;
			NotifyThemeChanged();
			PersistActiveTheme();
			return true;
		}

		public static void ResetTheme() {
			_activeThemeId = DefaultThemeId;
			_active = Defaults.Clone();
			NotifyThemeChanged();
			ClearPersistedTheme();
		}

		/// <summary>
		/// Restores last applied theme from PlayerPrefs (token body). Returns false when nothing to restore.
		/// </summary>
		public static bool TryRestorePersistedTheme(out string detail) {
			detail = null;
			string themeId = PlayerPrefs.GetString(PrefsActiveThemeId, "");
			string tokensJson = PlayerPrefs.GetString(PrefsActiveTokensJson, "");
			if (string.IsNullOrEmpty(themeId)
			    || string.Equals(themeId, DefaultThemeId, StringComparison.Ordinal)) {
				detail = "no persisted non-default theme";
				return false;
			}
			if (string.IsNullOrEmpty(tokensJson)) {
				detail = "persisted theme id without token body";
				return false;
			}
			JObject tokens;
			try {
				tokens = JObject.Parse(tokensJson);
			} catch (Exception e) {
				detail = $"invalid persisted tokens: {e.Message}";
				return false;
			}
			_suppressPersist = true;
			try {
				// Re-register persisted theme so list_themes stays honest after boot (any non-default id).
				string display = string.Equals(themeId, "nomad-inspired", StringComparison.Ordinal)
					? "Nomad inspired"
					: themeId;
				string owner = string.Equals(themeId, "nomad-inspired", StringComparison.Ordinal)
					? "NomadThemeSPZ"
					: "persisted";
				TryRegisterTheme(themeId, display, tokens, owner, out _);
				if (!TryApplyTheme(themeId, tokens, "replace", out string error)) {
					detail = error ?? "apply failed";
					return false;
				}
			} finally {
				_suppressPersist = false;
			}
			// Re-write prefs so persisted_theme_id stays aligned after a successful restore.
			PersistActiveTheme();
			detail = $"restored '{themeId}'";
			return true;
		}

		public static void ClearPersistedTheme() {
			if (_suppressPersist)
				return;
			PlayerPrefs.DeleteKey(PrefsActiveThemeId);
			PlayerPrefs.DeleteKey(PrefsActiveTokensJson);
			PlayerPrefs.Save();
		}

		static void PersistActiveTheme() {
			if (_suppressPersist)
				return;
			if (string.Equals(_activeThemeId, DefaultThemeId, StringComparison.Ordinal)) {
				ClearPersistedTheme();
				return;
			}
			PlayerPrefs.SetString(PrefsActiveThemeId, _activeThemeId);
			PlayerPrefs.SetString(PrefsActiveTokensJson, SerializeTokens(_active).ToString(Formatting.None));
			PlayerPrefs.Save();
		}

		static void NotifyThemeChanged() {
			var listeners = ThemeChanged;
			if (listeners == null)
				return;
			foreach (Action listener in listeners.GetInvocationList()) {
				// A MonoBehaviour that was destroyed without OnDestroy unsubscribing would otherwise
				// throw on every theme change; drop the stale listener instead.
				if (listener.Target is UnityEngine.Object targetObj && targetObj == null) {
					ThemeChanged -= listener;
					continue;
				}
				try {
					listener();
				}
				catch (Exception e) {
					Debug.LogError($"[SpzUiThemeOps] Theme consumer failed: {e.Message}");
				}
			}
		}

		/// <summary>
		/// Styles only known add-on widget roles under a registered add-on root.
		/// Transparent dropdown row hit targets and unrelated prefab images are preserved.
		/// </summary>
		public static void ApplyToAddonUiRoot(GameObject root) {
			if (root == null)
				return;
			if (!ShouldRecolorBoundChrome) {
				RestoreBoundChromeUnder(root.transform);
				return;
			}
			foreach (var g in root.GetComponentsInChildren<Graphic>(true)) {
				if (IsSkipThemedGraphic(g))
					continue;
				SnapshotAuthoredGraphic(g);
			}
			var tokens = _active;

			var rootImage = root.GetComponent<Image>();
			if (rootImage != null && root.name.StartsWith("AddonPanel_", StringComparison.Ordinal))
				rootImage.color = ResolvePanelShellColor();

			// panel_width applies to the addon shell only — never every child control (blows up compact rows).
			// SPZ GO must fill the ribbon tab; Nomad panel_width would pin it to a 220–400 column.
			if (root.name.StartsWith("AddonPanel_", StringComparison.Ordinal)
				&& !root.name.StartsWith("AddonPanel_StableProjectorzGO", StringComparison.Ordinal))
				ApplyPanelWidth(root.GetComponent<LayoutElement>());

			foreach (var button in root.GetComponentsInChildren<Button>(true)) {
				if (button == null)
					continue;
				// Dropdown_* row images are almost transparent pointer hit targets.
				if (button.gameObject.name.StartsWith("Dropdown_", StringComparison.Ordinal))
					continue;
				// Other authored invisible hit pads — solid-square chrome would steal clicks under Nomad.
				// Check BEFORE Ensure (Ensure creates a transparent BoundChromeHitFace when null).
				if (button.targetGraphic != null && button.targetGraphic.color.a < 0.08f)
					continue;
				bool isField = button.GetComponent<TMP_Dropdown>() != null
					|| string.Equals(button.gameObject.name, "Dropdown", StringComparison.Ordinal);
				Color normal = isField ? tokens.fieldBg : tokens.controlBg;
				ApplyBoundChromeSelectable(button, normal, tokens.accent);
			}

			foreach (var input in root.GetComponentsInChildren<TMP_InputField>(true)) {
				if (input == null)
					continue;
				var bg = input.GetComponent<Image>();
				if (bg != null) {
					ApplyBoundChromeGraphic(bg, tokens.fieldBg);
					ApplyRoundedControlSprite(bg);
				}
			}

			foreach (var slider in root.GetComponentsInChildren<Slider>(true)) {
				if (slider == null)
					continue;
				var bg = slider.GetComponent<Image>();
				if (bg != null) {
					ApplyBoundChromeGraphic(bg, tokens.fieldBg);
					ApplyRoundedControlSprite(bg);
				}
				if (slider.fillRect != null) {
					var fill = slider.fillRect.GetComponent<Image>();
					if (fill != null)
						ApplyBoundChromeGraphic(fill, tokens.accent);
				}
				if (slider.handleRect != null) {
					var handleImage = slider.handleRect.GetComponent<Image>();
					if (handleImage != null)
						ApplyBoundChromeGraphic(handleImage, tokens.handle);
				}
			}

			foreach (var bar in root.GetComponentsInChildren<Scrollbar>(true)) {
				if (bar == null)
					continue;
				var track = bar.GetComponent<Image>();
				if (track != null) {
					var trackColor = tokens.fieldBg;
					trackColor.a = AddonScrollbarTrackAlpha;
					ApplyBoundChromeGraphic(track, trackColor);
					ApplyRoundedControlSprite(track, markEligible: true);
				}
				if (bar.handleRect != null) {
					var handleImage = bar.handleRect.GetComponent<Image>();
					if (handleImage != null) {
						var handleColor = tokens.handle;
						handleColor.a = AddonScrollbarHandleAlpha;
						ApplyBoundChromeGraphic(handleImage, handleColor);
						ApplyRoundedControlSprite(handleImage, markEligible: true);
					}
				}
			}

			foreach (var toggle in root.GetComponentsInChildren<Toggle>(true)) {
				if (toggle == null)
					continue;
				if (toggle.targetGraphic != null && toggle.targetGraphic.color.a < 0.08f)
					continue;
				Color face = toggle.isOn
					? Color.Lerp(tokens.tabActive, tokens.accent, 0.45f)
					: tokens.controlBg;
				ThemeCheckboxToggle(toggle, face, tokens.accent, tokens.success);
			}

			foreach (var text in root.GetComponentsInChildren<TextMeshProUGUI>(true)) {
				if (text == null)
					continue;
				var roleTag = text.GetComponent<SpzUiThemeRoleTag>();
				if (roleTag != null && roleTag.role == SpzUiThemeRole.Skip)
					continue;
				Color c = string.Equals(text.gameObject.name, "Placeholder", StringComparison.Ordinal)
					? tokens.textMuted
					: tokens.textPrimary;
				// Transparent Selectable hit pads were skipped above — do not ClearLabelRaycast on their TMP
				// (those labels are often the only click path under Nomad).
				var sel = text.GetComponentInParent<Selectable>(true);
				if (sel != null && sel.targetGraphic != null && sel.targetGraphic.color.a < 0.08f) {
					SnapshotAuthoredGraphic(text);
					text.color = c;
					continue;
				}
				if (roleTag != null && roleTag.role == SpzUiThemeRole.CompactTool) {
					ApplyBoundChromeCompactToolLabelTmp(text, c, 11f);
					continue;
				}
				if (roleTag != null && roleTag.role == SpzUiThemeRole.ReadableBody) {
					ApplyBoundChromeReadableBodyTmp(text, c, 11f);
					continue;
				}
				ApplyBoundChromeTmp(text, c, 14f);
			}

			foreach (var img in root.GetComponentsInChildren<Image>(true)) {
				if (img == null)
					continue;
				string n = img.gameObject.name ?? "";
				if (n == "LineIcon" || n == "MonolithLineIcon")
					ApplyLineIconTint(img);
			}
		}

		/// <summary>
		/// Hard opaque rectangle face — litmus pattern for Nomad chrome (expanded beyond SAVE 2K).
		/// No 9-slice borders, no soft-AA rounded sprite, no SPZ bevel plate.
		/// Preserves real <see cref="Toggle.graphic"/> checkmarks. Restore via <see cref="RestoreBoundChromeUnder"/>.
		/// </summary>
		public static void ApplySolidSquareChrome(Selectable selectable, Color fill, Color accent) {
			if (selectable == null)
				return;
			if (!ShouldRecolorBoundChrome) {
				// Leave litmus: unwind SolidRect sprite, hidden triangle/tick plates, raycasts — not
				// ColorBlock/face tint alone (Addon open launcher / Settings gear holdover).
				RestoreBoundChromeUnder(selectable.transform);
				return;
			}
			if (selectable.targetGraphic == null)
				return;
			SnapshotAuthoredGraphic(selectable.targetGraphic);
			SnapshotAuthoredColorBlock(selectable);
			ApplySelectableToken(selectable, fill, accent);
			// Always keep the ColorTint face hittable — hide-Checkmark paths otherwise leave dead Selectables
			// (workflow modes, ControlNet P/B/C, Multiview POV) and gen/basics feel broken under Nomad.
			selectable.targetGraphic.raycastTarget = true;
			if (selectable.targetGraphic is Image face
			    && !IsToggleCheckmarkGraphic(face)
			    && !IsUiMaskGraphic(face)) {
				SnapshotAuthoredPixelsPerUnit(face);
				var tag = face.GetComponent<SpzUiThemeRoundedControl>();
				if (tag == null) {
					tag = face.gameObject.AddComponent<SpzUiThemeRoundedControl>();
					tag.authoredSprite = face.sprite;
					tag.authoredType = face.type;
					tag.authoredPixelsPerUnitMultiplier = face.pixelsPerUnitMultiplier;
					tag.authoredPreserveAspect = face.preserveAspect;
					tag.hasAuthoredSnapshot = true;
				}
				else if (!tag.hasAuthoredSnapshot) {
					tag.authoredSprite = face.sprite;
					tag.authoredType = face.type;
					tag.authoredPixelsPerUnitMultiplier = face.pixelsPerUnitMultiplier;
					tag.authoredPreserveAspect = face.preserveAspect;
					tag.hasAuthoredSnapshot = true;
				}
				face.sprite = UiRuntimeSprites.SolidRect;
				face.type = Image.Type.Simple;
				face.preserveAspect = false;
				face.pixelsPerUnitMultiplier = 1f;
				face.fillCenter = true;
			}
			// Drop authored corner-chevron / fake tick plates under this control only.
			foreach (var img in selectable.GetComponentsInChildren<Image>(true)) {
				if (img == null || img == selectable.targetGraphic) continue;
				if (IsToggleCheckmarkGraphic(img)) continue;
				string n = img.gameObject.name ?? "";
				if (n == ControlLineIconChildName || n == "MonolithActiveBar")
					continue;
				if (n.IndexOf("triangle", StringComparison.OrdinalIgnoreCase) >= 0
					|| n.Equals("Checkmark", StringComparison.OrdinalIgnoreCase)
					|| n.Equals("tick", StringComparison.OrdinalIgnoreCase))
					HideAuthoredGraphicForTheme(img);
			}
		}

		/// <summary>
		/// Assigns a solid-square fill to eligible control Images (Nomad litmus expanded).
		/// Soft <c>corner_radius</c> sliced sprites caused horizontal whiskers on wide buttons —
		/// always use opaque <see cref="UiRuntimeSprites.SolidRect"/> + <see cref="Image.Type.Simple"/>.
		/// Snapshots the authored sprite once so <see cref="RestoreRoundedControlSpritesUnder"/> can unwind.
		/// </summary>
		public static void ApplyRoundedControlSprite(Image image, bool markEligible = false) {
			if (image == null)
				return;
			if (!ShouldRecolorBoundChrome) {
				RestoreRoundedControlSpritesUnder(image.transform);
				return;
			}
			if (IsToggleCheckmarkGraphic(image))
				return;
			if (IsUiMaskGraphic(image))
				return;
			// Radial/filled dials must keep authored sprites (CircleSlider fillAmount).
			if (image.type == Image.Type.Filled)
				return;
			var tag = image.GetComponent<SpzUiThemeRoundedControl>();
			if (tag == null) {
				bool eligible = markEligible || UiRuntimeSprites.IsCachedRoundedRect(image.sprite)
					|| UiRuntimeSprites.IsSolidRect(image.sprite);
				if (!eligible)
					return;
				tag = image.gameObject.AddComponent<SpzUiThemeRoundedControl>();
				tag.authoredSprite = image.sprite;
				tag.authoredType = image.type;
				tag.authoredPixelsPerUnitMultiplier = image.pixelsPerUnitMultiplier;
				tag.authoredPreserveAspect = image.preserveAspect;
				tag.hasAuthoredSnapshot = true;
			}
			else if (!tag.hasAuthoredSnapshot) {
				tag.authoredSprite = image.sprite;
				tag.authoredType = image.type;
				tag.authoredPixelsPerUnitMultiplier = image.pixelsPerUnitMultiplier;
				tag.authoredPreserveAspect = image.preserveAspect;
				tag.hasAuthoredSnapshot = true;
			}
			SnapshotAuthoredPixelsPerUnit(image);
			image.pixelsPerUnitMultiplier = 1f;
			image.preserveAspect = false;
			image.fillCenter = true;
			image.sprite = UiRuntimeSprites.SolidRect;
			image.type = Image.Type.Simple;
		}

		/// <summary>
		/// Restores authored sprites replaced by <see cref="ApplyRoundedControlSprite"/> and removes tags.
		/// Call when leaving non-builtin theme chrome (e.g. Settings / Addon Manager restore paths).
		/// </summary>
		public static void RestoreRoundedControlSpritesUnder(Transform root) {
			if (root == null) return;
			var tags = root.GetComponentsInChildren<SpzUiThemeRoundedControl>(true);
			for (int i = 0; i < tags.Length; i++) {
				var tag = tags[i];
				if (tag == null) continue;
				var img = tag.GetComponent<Image>();
				if (img != null && tag.hasAuthoredSnapshot) {
					img.sprite = tag.authoredSprite;
					img.type = tag.authoredType;
					img.preserveAspect = tag.authoredPreserveAspect;
					// Soft 9-slice Mask/chrome used high PPU (e.g. hardness 11); leaving 1 makes white capsule blobs.
					if (AuthoredPixelsPerUnit.TryGetValue(img.GetInstanceID(), out float ppu))
						img.pixelsPerUnitMultiplier = ppu;
					else if (tag.authoredPixelsPerUnitMultiplier > 0.01f)
						img.pixelsPerUnitMultiplier = tag.authoredPixelsPerUnitMultiplier;
				}
				if (Application.isPlaying)
					UnityEngine.Object.Destroy(tag);
				else
					UnityEngine.Object.DestroyImmediate(tag);
			}
		}

		/// <summary>Panel shell color with glass-lite <c>panel_alpha</c> multiplied onto <c>panel_bg</c> alpha.</summary>
		public static Color ResolvePanelShellColor() {
			Color c = _active.panelBg;
			c.a = Mathf.Clamp01(c.a * Mathf.Clamp(_active.panelAlpha, PanelAlphaMin, PanelAlphaMax));
			return c;
		}

		/// <summary>Tints a line-icon Image with the active <c>icon_tint</c> token. No-op on builtin.</summary>
		public static void ApplyLineIconTint(Image image) {
			if (image == null) return;
			if (!ShouldRecolorBoundChrome) {
				RestoreAuthoredGraphic(image);
				return;
			}
			SnapshotAuthoredGraphic(image);
			image.color = _active.iconTint;
		}

		/// <summary>
		/// Applies active <c>panel_width</c> to a control LayoutElement (preferred + min width).
		/// No-op on builtin so addon panel widths do not stick after Restore SPZ.
		/// </summary>
		public static void ApplyPanelWidth(LayoutElement layout) {
			if (layout == null || !ShouldRecolorBoundChrome)
				return;
			SnapshotPanelWidth(layout);
			float w = Mathf.Clamp(_active.panelWidth, PanelWidthMin, PanelWidthMax);
			layout.preferredWidth = w;
			if (layout.minWidth > 0.5f)
				layout.minWidth = Mathf.Min(layout.minWidth, w);
		}

		static void SnapshotPanelWidth(LayoutElement layout) {
			if (layout == null) return;
			var tag = layout.GetComponent<SpzUiThemeDesignLayoutElement>();
			if (tag == null) {
				tag = layout.gameObject.AddComponent<SpzUiThemeDesignLayoutElement>();
				tag.preferredWidth = layout.preferredWidth;
				tag.minWidth = layout.minWidth;
				tag.preferredHeight = layout.preferredHeight;
				tag.minHeight = layout.minHeight;
				tag.flexibleWidth = layout.flexibleWidth;
				tag.flexibleHeight = layout.flexibleHeight;
				tag.hasSnapshot = true;
			}
			else if (!tag.hasSnapshot) {
				tag.preferredWidth = layout.preferredWidth;
				tag.minWidth = layout.minWidth;
				tag.preferredHeight = layout.preferredHeight;
				tag.minHeight = layout.minHeight;
				tag.flexibleWidth = layout.flexibleWidth;
				tag.flexibleHeight = layout.flexibleHeight;
				tag.hasSnapshot = true;
			}
		}

		static void RestorePanelWidthsUnder(Transform root) {
			if (root == null) return;
			var tags = root.GetComponentsInChildren<SpzUiThemeDesignLayoutElement>(true);
			for (int i = 0; i < tags.Length; i++) {
				var tag = tags[i];
				if (tag == null || !tag.hasSnapshot) continue;
				var le = tag.GetComponent<LayoutElement>();
				if (le != null) {
					le.preferredWidth = tag.preferredWidth;
					le.minWidth = tag.minWidth;
					le.preferredHeight = tag.preferredHeight;
					le.minHeight = tag.minHeight;
					le.flexibleWidth = tag.flexibleWidth;
					le.flexibleHeight = tag.flexibleHeight;
				}
				if (Application.isPlaying)
					UnityEngine.Object.Destroy(tag);
				else
					UnityEngine.Object.DestroyImmediate(tag);
			}
		}

		/// <summary>
		/// Themes a context-menu ownership root (panel/buttons/TMP/circle sliders) without walking the global skeleton.
		/// </summary>
		public static void ApplyContextMenuChrome(GameObject root) {
			if (root == null)
				return;
			if (!ShouldRecolorBoundChrome) {
				RestoreBoundChromeUnder(root.transform);
				return;
			}
			var tokens = _active;
			var rootImage = root.GetComponent<Image>();
			if (rootImage != null) {
				SnapshotAuthoredGraphic(rootImage);
				rootImage.color = ResolvePanelShellColor();
			}

			foreach (var button in root.GetComponentsInChildren<Button>(true)) {
				if (button == null)
					continue;
				// Runtime Import→Layer glyph IS the face — SolidSquare replaces the drawn sprite with a blank plate.
				if (string.Equals(button.gameObject.name, "ImportToLayerBtn", StringComparison.Ordinal))
					continue;
				// Mini/main generate column owns its chrome — dual ApplyContextMenuChrome blanks GEN under Nomad.
				if (button.GetComponentInParent<GenerateButtons_UI>(true) != null)
					continue;
				// MoveToLayer / Clone / Save / AO icon faces — SolidSquare blanks glyphs (Art2D/AO litmus).
				if (IsAuthoredIconFace(button.targetGraphic)) {
					EnsureSelectableHitFace(button);
					if (button.targetGraphic is Image iconFace)
						ApplyBoundChromeIconTint(iconFace, tokens.iconTint);
					ClearNonFaceRaycastsForTheme(button);
					continue;
				}
				// Prefab SAVE/LOAD/DELETE often ship null targetGraphic — clicked via TMP until Nomad
				// clears label raycasts. EnsureSelectableHitFace lives in ApplyBoundChromeSelectable.
				ApplyBoundChromeSelectable(button, tokens.controlBg, tokens.accent);
			}

			foreach (var text in root.GetComponentsInChildren<TextMeshProUGUI>(true)) {
				if (text == null)
					continue;
				if (text.GetComponentInParent<TMP_InputField>(true) != null) {
					ApplyBoundChromeTmp(text, tokens.textPrimary);
					continue;
				}
				if (text.GetComponentInParent<CircleSlider_Snapping_UI>(true) != null) {
					ApplyBoundChromeDialValueTmp(text, tokens.textPrimary, 16f);
					continue;
				}
				if (text.GetComponentInParent<Button>(true) != null
				    || text.GetComponentInParent<Toggle>(true) != null) {
					// Multi-word menu actions (Restore Camera, Move To Layer, …) — Compact Truncate clips.
					string raw = text.text ?? "";
					bool useReadable = raw.IndexOf(' ') >= 0 || raw.Length >= 10;
					if (useReadable)
						ApplyBoundChromeReadableBodyTmp(text, tokens.textPrimary, 11f);
					else
						ApplyBoundChromeCompactToolLabelTmp(text, tokens.textPrimary, 11f);
				}
				else
					ApplyBoundChromeTmp(text, tokens.textPrimary);
			}

			foreach (var toggle in root.GetComponentsInChildren<Toggle>(true)) {
				if (toggle == null)
					continue;
				Color face = toggle.isOn
					? Color.Lerp(tokens.tabActive, tokens.accent, 0.45f)
					: tokens.controlBg;
				ThemeCheckboxToggle(toggle, face, tokens.accent, tokens.success);
			}

			foreach (var slider in root.GetComponentsInChildren<Slider>(true)) {
				if (slider == null)
					continue;
				var bg = slider.GetComponent<Image>();
				if (bg != null) {
					SnapshotAuthoredGraphic(bg);
					bg.color = tokens.fieldBg;
				}
				if (slider.fillRect != null) {
					var fill = slider.fillRect.GetComponent<Image>();
					if (fill != null) {
						SnapshotAuthoredGraphic(fill);
						fill.color = tokens.accent;
					}
				}
				if (slider.handleRect != null) {
					var handleImage = slider.handleRect.GetComponent<Image>();
					if (handleImage != null) {
						SnapshotAuthoredGraphic(handleImage);
						handleImage.color = tokens.handle;
					}
				}
			}

			foreach (var circle in root.GetComponentsInChildren<CircleSlider_Snapping_UI>(true)) {
				if (circle != null)
					circle.ApplyThemeTokens(tokens.accent, tokens.textPrimary);
			}
		}

		/// <summary>
		/// Captures design TMP point size once so repeated theme applies do not compound <c>font_scale</c>.
		/// </summary>
		public static float ResolveOrCaptureDesignFontPt(TMP_Text text, float fallbackBasePt) {
			if (text == null)
				return fallbackBasePt > 0.05f ? fallbackBasePt : 14f;
			var tag = text.gameObject.GetComponent<SpzUiThemeDesignFontPt>();
			if (tag == null) {
				tag = text.gameObject.AddComponent<SpzUiThemeDesignFontPt>();
				// Capture authored size as-is. Do not divide by Active.fontScale — first theme
				// apply runs while TMP still holds design points (dividing cancelled the scale).
				float current = text.fontSize > 0.05f ? text.fontSize : fallbackBasePt;
				tag.designPt = current < 0.05f
					? (fallbackBasePt > 0.05f ? fallbackBasePt : 14f)
					: current;
			}
			return tag.designPt;
		}

		/// <summary>
		/// Image.color holds the token; ColorBlock stays a white-based multiplier so Unity
		/// does not darken tokens by multiplying the same color twice.
		/// </summary>
		public static void ApplyGraphicColor(Graphic graphic, Color token) {
			if (graphic != null)
				graphic.color = token;
		}

		public static void ApplySelectableToken(Selectable selectable, Color normal, Color accent) {
			if (selectable == null || selectable.targetGraphic == null)
				return;
			selectable.targetGraphic.color = normal;
			var colors = selectable.colors;
			colors.normalColor = Color.white;
			colors.highlightedColor = Color.Lerp(Color.white, accent, 0.25f);
			colors.pressedColor = Color.Lerp(Color.white, accent, 0.55f);
			colors.selectedColor = colors.highlightedColor;
			// Keep hard-disabled faces readable (Brush flat block / GEN cancel parity).
			colors.disabledColor = new Color(1f, 1f, 1f, 0.4f);
			colors.colorMultiplier = 1f;
			selectable.colors = colors;
		}

		/// <summary>
		/// Sets TMP color and scaled font size using a once-captured design base (no compound resize).
		/// </summary>
		public static void ApplyTmpScaledCaptured(TMP_Text text, Color token, float fallbackBasePt = 14f) {
			if (text == null)
				return;
			ApplyTmpScaled(text, token, ResolveOrCaptureDesignFontPt(text, fallbackBasePt));
		}

		/// <summary>
		/// Scales an existing layout group's spacing/padding from design bases stored on first apply.
		/// Safe to call on builtin (spacing_scale 1) to unwind a prior non-default scale.
		/// </summary>
		public static void ApplyScaledLayoutGroup(LayoutGroup group) {
			if (group == null)
				return;
			var hv = group as HorizontalOrVerticalLayoutGroup;
			var tag = group.gameObject.GetComponent<SpzUiThemeDesignLayoutGroup>();
			if (tag == null) {
				tag = group.gameObject.AddComponent<SpzUiThemeDesignLayoutGroup>();
				// Capture authored spacing/padding as-is (same reason as font design capture).
				float spacing0 = hv != null ? hv.spacing : 0f;
				tag.spacing = spacing0;
				tag.padL = group.padding.left;
				tag.padR = group.padding.right;
				tag.padT = group.padding.top;
				tag.padB = group.padding.bottom;
			}
			float s = _active.spacingScale;
			if (hv != null)
				hv.spacing = tag.spacing * s;
			group.padding = new RectOffset(
				Mathf.RoundToInt(tag.padL * s),
				Mathf.RoundToInt(tag.padR * s),
				Mathf.RoundToInt(tag.padT * s),
				Mathf.RoundToInt(tag.padB * s));
		}

		/// <summary>
		/// Re-applies <see cref="ApplyScaledLayoutGroup"/> under a root so leaving a theme
		/// (spacing_scale → 1) unwinds scaled padding/spacing even when color chrome is gated off.
		/// </summary>
		public static void RefreshScaledLayoutGroupsUnder(Transform root) {
			if (root == null) return;
			foreach (var lg in root.GetComponentsInChildren<LayoutGroup>(true))
				ApplyScaledLayoutGroup(lg);
		}

		public static void ApplyTmpColor(TMP_Text text, Color token) {
			if (text != null)
				text.color = token;
		}

		/// <summary>
		/// Sets TMP color and <c>fontSize = basePt * Active.fontScale</c> (does not compound across applies).
		/// </summary>
		public static void ApplyTmpScaled(TMP_Text text, Color token, float basePt) {
			if (text == null)
				return;
			text.color = token;
			if (basePt > 0.05f)
				text.fontSize = basePt * _active.fontScale;
		}

		/// <summary>
		/// <see cref="ProjectUiScale.Space(int)"/> multiplied by the active theme <c>spacing_scale</c>.
		/// </summary>
		public static float ScaledSpace(int n) {
			return ProjectUiScale.Space(n, _active.spacingScale);
		}

		static JArray BuildTokenSchema() {
			return new JArray {
				SchemaColor("panel_bg"),
				SchemaColor("control_bg"),
				SchemaColor("field_bg"),
				SchemaColor("accent"),
				SchemaColor("text_primary"),
				SchemaColor("text_muted"),
				SchemaColor("handle"),
				SchemaColor("success"),
				SchemaColor("danger"),
				SchemaColor("border"),
				SchemaColor("tab_active"),
				SchemaColor("selection"),
				SchemaColor("icon_tint"),
				SchemaFloat("font_scale", ScaleTokenMin, ScaleTokenMax),
				SchemaFloat("spacing_scale", ScaleTokenMin, ScaleTokenMax),
				SchemaFloat("corner_radius", CornerRadiusMin, CornerRadiusMax),
				SchemaFloat("panel_width", PanelWidthMin, PanelWidthMax),
				SchemaFloat("panel_alpha", PanelAlphaMin, PanelAlphaMax),
				SchemaFloat("ribbon_icon_only", RibbonIconOnlyMin, RibbonIconOnlyMax),
			};
		}

		static JObject SchemaColor(string name) {
			return new JObject {
				["name"] = name,
				["type"] = "color",
			};
		}

		static JObject SchemaFloat(string name, float min, float max) {
			return new JObject {
				["name"] = name,
				["type"] = "float",
				["min"] = min,
				["max"] = max,
			};
		}

		static JObject SerializeTokens(ThemeTokens tokens) {
			return new JObject {
				["panel_bg"] = ColorToHex(tokens.panelBg),
				["control_bg"] = ColorToHex(tokens.controlBg),
				["field_bg"] = ColorToHex(tokens.fieldBg),
				["accent"] = ColorToHex(tokens.accent),
				["text_primary"] = ColorToHex(tokens.textPrimary),
				["text_muted"] = ColorToHex(tokens.textMuted),
				["handle"] = ColorToHex(tokens.handle),
				["success"] = ColorToHex(tokens.success),
				["danger"] = ColorToHex(tokens.danger),
				["border"] = ColorToHex(tokens.border),
				["tab_active"] = ColorToHex(tokens.tabActive),
				["selection"] = ColorToHex(tokens.selection),
				["icon_tint"] = ColorToHex(tokens.iconTint),
				["font_scale"] = tokens.fontScale,
				["spacing_scale"] = tokens.spacingScale,
				["corner_radius"] = tokens.cornerRadius,
				["panel_width"] = tokens.panelWidth,
				["panel_alpha"] = tokens.panelAlpha,
				["ribbon_icon_only"] = tokens.ribbonIconOnly,
			};
		}

		static JObject SerializeCatalogEntry(
			string id, string label, string source, bool active, string owner = null) {
			var entry = new JObject {
				["id"] = id,
				["label"] = label,
				["source"] = source,
				["active"] = active,
			};
			if (!string.IsNullOrEmpty(owner))
				entry["owner"] = owner;
			return entry;
		}

		static JArray BuildSurfaces() {
			return new JArray {
				Surface("addon_panels", true, "AddonUI_MGR AddonPanel_* roots; colors + font_scale"),
				Surface("command_ribbon", true, "CommandRibbon_UI strip/panels/tabs; recolor only when non-builtin theme; Monolith icons gated; ribbon_icon_only hides labels"),
				Surface("paint_tab", true, "PaintTab Collect/Krita/Layers; colors only when non-builtin theme"),
				Surface("addon_manager", true, "AddonManager_UI; REF roles → tokens when non-builtin theme"),
				Surface("settings", true, "Settings_UI chrome when non-builtin theme; product prefs untouched"),
				Surface("viewport_statusline", true, "Viewport_StatusText RGB when non-builtin theme; sticky caller-owned"),
				Surface("viewport_ribbons", true, "Multi-owner: LeftRibbon_UI + WorkflowRibbon_UI + GenerateButtons_UI each ApplyThemeTokens"),
				Surface("sd_input_panel", true, "SD_InputPanel_UI column; colors when non-builtin theme"),
				Surface("export_save_menu", true, "ExportSave_UI_MGR buttons; colors when non-builtin theme"),
				Surface("scene_resolution", true, "SceneResolution_MGR SAVE Nx / filters; colors when non-builtin theme"),
				Surface("connection_panels", true, "ConnectionPanel_UI open/reset/IP fields; live status RGB owned by CheckConnection (not BoundChrome)"),
				Surface("top_strip_serv", true, "RestartTheWebui SD SERV / 3D SERV + folder picker (not ConnectionPanel_UI); colors when non-builtin theme"),
				Surface("right_panel_lists", true, "Art/BG/Mesh/Art3D/CN list chrome; colors when non-builtin theme"),
				Surface("multiview_pins", true, "MultiView_Ribbon_UI + CamerasMGR_PinsZone_UI; colors when non-builtin theme"),
				Surface("workflow_options", true, "Colors slide-out + SD_WorkflowOptionsRibbon_UI; colors when non-builtin theme"),
				Surface("context_menus", true, "Art/AO/3D icon context menus; Value Assist; colors when non-builtin theme"),
				Surface("chrome_targets", true, "spz.cmd.list_ui_targets / set_ui_target_active show-hide only (constrained DOM)"),
			};
		}

		static JObject Surface(string id, bool bound, string notes) {
			return new JObject {
				["id"] = id,
				["bound"] = bound,
				["notes"] = notes,
			};
		}

		static bool TryNormalizeThemeId(string value, out string normalized, out string error) {
			normalized = value != null ? value.Trim() : "";
			error = null;
			if (normalized.Length == 0 || normalized.Length > kMaxThemeIdChars) {
				error = $"theme_id must contain 1-{kMaxThemeIdChars} characters";
				return false;
			}
			foreach (char c in normalized) {
				if (char.IsControl(c)) {
					error = "theme_id cannot contain control characters";
					return false;
				}
			}
			return true;
		}

		static bool TryGetPresetTokens(string themeId, out ThemeTokens tokens) {
			if (string.Equals(themeId, DefaultThemeId, StringComparison.Ordinal)) {
				tokens = Defaults;
				return true;
			}
			if (RegisteredThemes.TryGetValue(themeId, out ThemePreset preset)) {
				tokens = preset.tokens;
				return true;
			}
			tokens = null;
			return false;
		}

		static bool TryOverlayTokens(ThemeTokens candidate, JObject tokenValues, out string error) {
			error = null;
			var seen = new HashSet<string>(StringComparer.Ordinal);
			foreach (var property in tokenValues.Properties()) {
				string tokenName = property.Name != null
					? property.Name.Trim().ToLowerInvariant()
					: "";
				if (IsReservedTokenName(tokenName)) {
					error = $"Theme token '{tokenName}' is reserved for a later API version";
					return false;
				}
				if (!seen.Add(tokenName)) {
					error = $"Duplicate theme token after normalization: {tokenName}";
					return false;
				}
				switch (tokenName) {
					case "font_scale":
					case "spacing_scale":
						if (!TryParseScale(property.Value, out float scale, out error)) {
							if (string.IsNullOrEmpty(error))
								error = $"Invalid float for token '{property.Name}'; expected number in [{ScaleTokenMin},{ScaleTokenMax}]";
							else
								error = $"Invalid float for token '{property.Name}': {error}";
							return false;
						}
						if (tokenName == "font_scale")
							candidate.fontScale = scale;
						else
							candidate.spacingScale = scale;
						break;
					case "corner_radius":
						if (!TryParseCornerRadius(property.Value, out float radius, out error)) {
							if (string.IsNullOrEmpty(error))
								error = $"Invalid float for token '{property.Name}'; expected number in [{CornerRadiusMin},{CornerRadiusMax}]";
							else
								error = $"Invalid float for token '{property.Name}': {error}";
							return false;
						}
						candidate.cornerRadius = radius;
						break;
					case "panel_width":
						if (!TryParsePanelWidth(property.Value, out float width, out error)) {
							if (string.IsNullOrEmpty(error))
								error = $"Invalid float for token '{property.Name}'; expected number in [{PanelWidthMin},{PanelWidthMax}]";
							else
								error = $"Invalid float for token '{property.Name}': {error}";
							return false;
						}
						candidate.panelWidth = width;
						break;
					case "panel_alpha":
						if (!TryParsePanelAlpha(property.Value, out float alpha, out error)) {
							if (string.IsNullOrEmpty(error))
								error = $"Invalid float for token '{property.Name}'; expected number in [{PanelAlphaMin},{PanelAlphaMax}]";
							else
								error = $"Invalid float for token '{property.Name}': {error}";
							return false;
						}
						candidate.panelAlpha = alpha;
						break;
					case "ribbon_icon_only":
						if (!TryParseRibbonIconOnly(property.Value, out float iconOnly, out error)) {
							if (string.IsNullOrEmpty(error))
								error = $"Invalid float for token '{property.Name}'; expected number in [{RibbonIconOnlyMin},{RibbonIconOnlyMax}]";
							else
								error = $"Invalid float for token '{property.Name}': {error}";
							return false;
						}
						candidate.ribbonIconOnly = iconOnly;
						break;
					case "panel_bg":
					case "control_bg":
					case "field_bg":
					case "accent":
					case "text_primary":
					case "text_muted":
					case "handle":
					case "success":
					case "danger":
					case "border":
					case "tab_active":
					case "selection":
					case "icon_tint":
				if (!TryParseColor(property.Value, out var color)) {
					error = $"Invalid color for token '{property.Name}'; expected #RRGGBB or #RRGGBBAA";
					return false;
				}
				switch (tokenName) {
					case "panel_bg": candidate.panelBg = color; break;
					case "control_bg": candidate.controlBg = color; break;
					case "field_bg": candidate.fieldBg = color; break;
					case "accent": candidate.accent = color; break;
					case "text_primary": candidate.textPrimary = color; break;
					case "text_muted": candidate.textMuted = color; break;
					case "handle": candidate.handle = color; break;
					case "success": candidate.success = color; break;
					case "danger": candidate.danger = color; break;
					case "border": candidate.border = color; break;
					case "tab_active": candidate.tabActive = color; break;
					case "selection": candidate.selection = color; break;
							case "icon_tint": candidate.iconTint = color; break;
						}
						break;
					default:
						error = $"Unknown theme token: {property.Name}";
						return false;
				}
			}
			return true;
		}

		static bool IsReservedTokenName(string tokenName) {
			foreach (string reserved in ReservedTokenNames) {
				if (string.Equals(tokenName, reserved, StringComparison.Ordinal))
					return true;
			}
			return false;
		}

		static void OverlayTokens(ThemeTokens target, ThemeTokens source) {
			target.panelBg = source.panelBg;
			target.controlBg = source.controlBg;
			target.fieldBg = source.fieldBg;
			target.accent = source.accent;
			target.textPrimary = source.textPrimary;
			target.textMuted = source.textMuted;
			target.handle = source.handle;
			target.success = source.success;
			target.danger = source.danger;
			target.border = source.border;
			target.tabActive = source.tabActive;
			target.selection = source.selection;
			target.iconTint = source.iconTint;
			target.fontScale = source.fontScale;
			target.spacingScale = source.spacingScale;
			target.cornerRadius = source.cornerRadius;
			target.panelWidth = source.panelWidth;
			target.panelAlpha = source.panelAlpha;
			target.ribbonIconOnly = source.ribbonIconOnly;
		}

		static bool TryParseRibbonIconOnly(JToken token, out float value, out string error) {
			value = DefaultRibbonIconOnly;
			error = null;
			if (token == null) {
				error = "value is null";
				return false;
			}
			if (token.Type == JTokenType.Boolean) {
				value = token.Value<bool>() ? 1f : 0f;
				return true;
			}
			if (token.Type == JTokenType.Float || token.Type == JTokenType.Integer) {
				value = token.Value<float>();
			}
			else if (token.Type == JTokenType.String) {
				string s = token.ToString().Trim();
				if (string.Equals(s, "true", StringComparison.OrdinalIgnoreCase)) {
					value = 1f;
					return true;
				}
				if (string.Equals(s, "false", StringComparison.OrdinalIgnoreCase)) {
					value = 0f;
					return true;
				}
				if (!float.TryParse(s, System.Globalization.NumberStyles.Float,
					System.Globalization.CultureInfo.InvariantCulture, out value)) {
					error = "expected number or bool";
					return false;
				}
			}
			else {
				error = "expected number or bool";
				return false;
			}
			return TryValidateFiniteFloatInRange(value, RibbonIconOnlyMin, RibbonIconOnlyMax, out error);
		}

		static bool TryParsePanelAlpha(JToken token, out float alpha, out string error) {
			alpha = DefaultPanelAlpha;
			error = null;
			if (token == null) {
				error = "value is null";
				return false;
			}
			if (token.Type == JTokenType.Float || token.Type == JTokenType.Integer) {
				alpha = token.Value<float>();
			}
			else if (token.Type == JTokenType.String) {
				string s = token.ToString().Trim();
				if (!float.TryParse(s, System.Globalization.NumberStyles.Float,
					System.Globalization.CultureInfo.InvariantCulture, out alpha)) {
					error = "expected number";
					return false;
				}
			}
			else {
				error = "expected number";
				return false;
			}
			return TryValidateFiniteFloatInRange(alpha, PanelAlphaMin, PanelAlphaMax, out error);
		}

		/// <summary>Names of built-in <see cref="StudioLineIcon"/> glyphs (icon pack v1).</summary>
		public static JArray ListLineIconNames() {
			var arr = new JArray();
			foreach (StudioLineIcon icon in Enum.GetValues(typeof(StudioLineIcon)))
				arr.Add(icon.ToString());
			return arr;
		}

		public static bool TryParseStudioLineIcon(string name, out StudioLineIcon icon, out string error) {
			icon = StudioLineIcon.Folder;
			error = null;
			if (string.IsNullOrWhiteSpace(name)) {
				error = "icon name is empty";
				return false;
			}
			if (Enum.TryParse(name.Trim(), true, out icon))
				return true;
			error = $"Unknown line icon '{name}'. Use list_line_icons.";
			return false;
		}

		/// <summary>
		/// Sets CommandRibbon strip tab MonolithLineIcon glyphs for every tab whose name contains <paramref name="tabMatch"/>.
		/// </summary>
		public static bool TrySetStripTabLineIcon(string tabMatch, string iconName, out string error) {
			error = null;
			if (!TryParseStudioLineIcon(iconName, out StudioLineIcon icon, out error))
				return false;
			var ribbon = AddonRibbonIntegration.ResolveCommandRibbon();
			if (ribbon == null) {
				error = "CommandRibbon_UI not available";
				return false;
			}
			if (!ribbon.TrySetStripTabLineIcon(tabMatch, icon, out error))
				return false;
			return true;
		}

		static bool TryParsePanelWidth(JToken token, out float width, out string error) {
			width = DefaultPanelWidth;
			error = null;
			if (token == null) {
				error = "value is null";
				return false;
			}
			if (token.Type == JTokenType.Float || token.Type == JTokenType.Integer) {
				width = token.Value<float>();
			}
			else if (token.Type == JTokenType.String) {
				string s = token.ToString().Trim();
				if (!float.TryParse(s, System.Globalization.NumberStyles.Float,
					System.Globalization.CultureInfo.InvariantCulture, out width)) {
					error = "expected number";
					return false;
				}
			}
			else {
				error = "expected number";
				return false;
			}
			return TryValidateFiniteFloatInRange(width, PanelWidthMin, PanelWidthMax, out error);
		}

		static bool TryParseCornerRadius(JToken token, out float radius, out string error) {
			radius = DefaultCornerRadius;
			error = null;
			if (token == null) {
				error = "value is null";
				return false;
			}
			if (token.Type == JTokenType.Float || token.Type == JTokenType.Integer) {
				radius = token.Value<float>();
			}
			else if (token.Type == JTokenType.String) {
				string s = token.ToString().Trim();
				if (!float.TryParse(s, System.Globalization.NumberStyles.Float,
					System.Globalization.CultureInfo.InvariantCulture, out radius)) {
					error = "expected number";
					return false;
				}
			}
			else {
				error = "expected number";
				return false;
			}
			return TryValidateFiniteFloatInRange(radius, CornerRadiusMin, CornerRadiusMax, out error);
		}

		static bool TryParseScale(JToken token, out float scale, out string error) {
			scale = 1f;
			error = null;
			if (token == null) {
				error = "value is null";
				return false;
			}
			if (token.Type == JTokenType.Float || token.Type == JTokenType.Integer) {
				scale = token.Value<float>();
			}
			else if (token.Type == JTokenType.String) {
				string s = token.ToString().Trim();
				if (!float.TryParse(s, System.Globalization.NumberStyles.Float,
					System.Globalization.CultureInfo.InvariantCulture, out scale)) {
					error = "expected number";
					return false;
				}
			}
			else {
				error = "expected number";
				return false;
			}
			return TryValidateFiniteFloatInRange(scale, ScaleTokenMin, ScaleTokenMax, out error);
		}

		/// <summary>Reject NaN/Infinity — bare min/max compares treat NaN as in-range.</summary>
		static bool TryValidateFiniteFloatInRange(float value, float min, float max, out string error) {
			error = null;
			if (float.IsNaN(value) || float.IsInfinity(value)) {
				error = "must be a finite number";
				return false;
			}
			if (value < min || value > max) {
				error = $"must be between {min} and {max}";
				return false;
			}
			return true;
		}

		static bool TryParseColor(JToken token, out Color color) {
			color = default;
			if (token == null || token.Type != JTokenType.String)
				return false;
			string value = token.ToString().Trim();
			if ((value.Length != 7 && value.Length != 9) || value[0] != '#')
				return false;
			return ColorUtility.TryParseHtmlString(value, out color);
		}

		static string ColorToHex(Color color) {
			var c = (Color32)color;
			return $"#{c.r:X2}{c.g:X2}{c.b:X2}{c.a:X2}";
		}
	}

	/// <summary>Stores design-time TMP point size for theme <c>font_scale</c> without compounding.</summary>
	public sealed class SpzUiThemeDesignFontPt : MonoBehaviour {
		public float designPt = 14f;
	}

	/// <summary>Stores design-time layout group spacing/padding for theme <c>spacing_scale</c>.</summary>
	public sealed class SpzUiThemeDesignLayoutGroup : MonoBehaviour {
		public float spacing;
		public int padL, padR, padT, padB;
	}

	/// <summary>Snapshots LayoutElement sizes so panel_width / square chips can unwind on Restore SPZ.</summary>
	public sealed class SpzUiThemeDesignLayoutElement : MonoBehaviour {
		public float preferredWidth = -1f;
		public float minWidth = -1f;
		public float preferredHeight = -1f;
		public float minHeight = -1f;
		public float flexibleWidth = -1f;
		public float flexibleHeight = -1f;
		public bool hasSnapshot;
	}

	/// <summary>Marks an Image as eligible for theme <c>corner_radius</c> 9-slice updates.</summary>
	public sealed class SpzUiThemeRoundedControl : MonoBehaviour {
		public Sprite authoredSprite;
		public Image.Type authoredType = Image.Type.Simple;
		public float authoredPixelsPerUnitMultiplier = 1f;
		/// <summary>Nomad SolidRect path forces preserveAspect=false — Restore SPZ must unwind or icons look shifted.</summary>
		public bool authoredPreserveAspect = true;
		public bool hasAuthoredSnapshot;
	}

	/// <summary>
	/// On a CommandRibbon strip cell: sprite was set by <c>spz.ui.set_line_icon</c> / compose —
	/// do not replace with auto-resolved tab glyphs on ThemeChanged.
	/// </summary>
	public sealed class SpzStripLineIconOverride : MonoBehaviour {
		public StudioLineIcon Icon;
	}

		/// <summary>Snapshots authored TMP tracking/style/font so Nomad typography can unwind on builtin restore.</summary>
		public sealed class SpzUiThemeDesignTypography : MonoBehaviour {
			public float characterSpacing;
			public float lineSpacing;
			public FontStyles fontStyle;
			public float outlineWidth;
			public Color outlineColor = Color.clear;
			public bool enableWordWrapping = true;
			public TextOverflowModes overflowMode = TextOverflowModes.Overflow;
			public Vector4 margin;
			public bool hasWrapSnapshot;
			public TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft;
			public bool hasAlignmentSnapshot;
			public TMP_FontAsset authoredFont;
			public Material authoredFontSharedMaterial;
			public bool hasFontSnapshot;
			public bool authoredRaycastTarget = true;
			public bool hasRaycastSnapshot;
			public bool hasSnapshot;
		}

	/// <summary>Marks an authored icon Image hidden while a MonolithLineIcon overlay is shown.</summary>
	public sealed class SpzUiThemeHiddenGraphic : MonoBehaviour {
		public bool wasEnabled = true;
		public bool hasSnapshot;
	}

	/// <summary>Snapshots vertical slider handle sizeDelta / aspect fitters so thumbs unwind on Restore SPZ.</summary>
	public sealed class SpzUiThemeSliderHandleLayout : MonoBehaviour {
		public Vector2 authoredSizeDelta;
		public bool authoredAspectFitterEnabled = true;
		public bool hasAspectFitterSnapshot;
		public bool authoredUnityAspectFitterEnabled = true;
		public bool hasUnityAspectFitterSnapshot;
		public bool hasSnapshot;
	}

	/// <summary>
	/// Marks a Slider for Nomad fill-as-thumb chrome (camera FOV): accent fill is the slider body,
	/// line icon centered on fill with slight overlay. <see cref="SpzUiThemeOps.ApplyNomadSliderChrome"/> routes here.
	/// </summary>
	public sealed class SpzUiThemeNomadFillThumb : MonoBehaviour {
		public StudioLineIcon icon = StudioLineIcon.Camera;
	}

	/// <summary>Runtime-only hit face created under Nomad; destroyed by RestoreBoundChromeUnder.</summary>
	public sealed class SpzUiThemeSyntheticHitFace : MonoBehaviour {
	}

	/// <summary>Snapshots tool-face RectTransform before Nomad edge-to-edge flatten; unwound by RestoreBoundChromeUnder.</summary>
	public sealed class SpzUiThemeDesignRectTransform : MonoBehaviour {
		public Vector2 anchorMin;
		public Vector2 anchorMax;
		public Vector2 pivot;
		public Vector2 anchoredPosition;
		public Vector2 sizeDelta;
		public Vector2 offsetMin;
		public Vector2 offsetMax;
		public Vector3 localScale = Vector3.one;
		public bool hasSnapshot;
	}
}
