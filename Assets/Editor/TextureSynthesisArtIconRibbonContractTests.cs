using System.IO;
using NUnit.Framework;

/// <summary>
/// Texture-synthesis map gens are labeled ART-style cells on the add-on Command Ribbon.
/// Spec: docs/specs/texture-synthesis-spz/spec.md v0.3
/// </summary>
public sealed class TextureSynthesisArtIconRibbonContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void AddonUiMgr_BuildsLabeledArtIconCells() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "AddonUI_MGR.cs");
		Assert.That(src, Does.Contain("public const float DepthPreviewScreenSize = 354f"));
		Assert.That(src, Does.Contain("ArtIconDefaultCellWidth"));
		Assert.That(src, Does.Contain("ClampArtIconCell"));
		Assert.That(src, Does.Contain("TextAnchor.UpperCenter"));
		Assert.That(src, Does.Contain("RememberAddonUiGameObject"));
		Assert.That(src, Does.Contain("_uiElementComponents.TryGetValue(elementId"));
		Assert.That(src, Does.Contain("public string AddArtIconRow("));
		Assert.That(src, Does.Contain("public string AddArtIconButton("));
		Assert.That(src, Does.Contain("public bool SetArtIconImage("));
		Assert.That(src, Does.Contain("void ReleaseArtIconSprite("));
		Assert.That(src, Does.Contain("const string ArtIconFaceChild = \"ArtPreview\""));
		Assert.That(src, Does.Contain("const string ArtIconGlyphChild = \"LineIcon\""));
		Assert.That(src, Does.Contain("const string ArtIconLabelChild = \"ArtLabel\""));
		int add = src.IndexOf("public string AddArtIconButton(", System.StringComparison.Ordinal);
		int set = src.IndexOf("public bool SetArtIconImage(", add, System.StringComparison.Ordinal);
		string body = src.Substring(add, set - add);
		Assert.That(body, Does.Contain("SpzUiThemeRole.Skip"),
			"Preview face is domain art — Nomad must not treat it as chrome.");
		Assert.That(body, Does.Contain("SpzUiThemeRole.ReadableBody"),
			"Map captions wrap (Roughness) instead of CompactTool uppercase-truncate.");
		Assert.That(body, Does.Contain("SendCallbackToPython"),
			"Click uses the same Python callback channel as add-on buttons.");
		Assert.That(src, Does.Contain("ReleaseArtIconSprite(id)"),
			"Unload must drop preview sprites.");
		Assert.That(src, Does.Contain("ResolveAddonWidgetParent("),
			"Tall add-on widgets must parent into a scroll content root.");
		Assert.That(src, Does.Contain("EnsureAddonPanelScrollForCreate(parked.addonId, parked.panel)"),
			"Parked-then-migrated Texture Synthesis panels must gain the scroll after they land on the ribbon.");
		int migrate = src.IndexOf("void TryMigrateParkedPanelsNow()", System.StringComparison.Ordinal);
		int migrateEnd = src.IndexOf("static void ClearAddonShellWaitingPlaceholder(", migrate, System.StringComparison.Ordinal);
		string migrateBody = src.Substring(migrate, migrateEnd - migrate);
		int ensureParked = migrateBody.IndexOf("EnsureAddonPanelScrollForCreate(parked.addonId, parked.panel)", System.StringComparison.Ordinal);
		int applyParked = migrateBody.IndexOf("SpzUiThemeOps.ApplyToAddonUiRoot(parked.panel)", System.StringComparison.Ordinal);
		Assert.That(ensureParked, Is.GreaterThanOrEqualTo(0));
		Assert.That(applyParked, Is.GreaterThan(ensureParked),
			"Nomad must theme AddonScrollbar after the scroll exists, not before Ensure creates it.");
		Assert.That(src, Does.Contain("if (createdScroll)"),
			"First Add* must theme the generic scroll it just created.");
		Assert.That(src, Does.Contain("if (component is TMP_InputField inputField)"),
			"get_value must read live TMP text so Subject/LoRA are not stale cache.");
		Assert.That(src, Does.Contain("SizeNamedAddonScrollToFillPanel("),
			"Texture Synthesis scroll must fill the ribbon body like SPZ GO, not a Subject+LoRA stub.");
		Assert.That(src, Does.Contain("RefreshAddonPanelLayoutWhenShown("),
			"Tab show must size Texture Synthesis to the live ribbon shell, not only SPZ GO.");
		Assert.That(src, Does.Contain("ExpandAddonPanelToFillShell("),
			"AddonPanel must stretch to the ribbon shell or the tab stays empty below LoRA.");
		Assert.That(src, Does.Contain("QueueGenericAddonScrollFill("),
			"First-frame ribbon height is often 0 — refill the scroll after layout.");
		int ensure = src.IndexOf("void EnsureGenericAddonPanelScroll(", System.StringComparison.Ordinal);
		int ensureEnd = src.IndexOf("void SizeGenericAddonScrollToFillPanel(", ensure, System.StringComparison.Ordinal);
		Assert.That(ensure, Is.GreaterThan(0));
		Assert.That(ensureEnd, Is.GreaterThan(ensure));
		string ensureBody = src.Substring(ensure, ensureEnd - ensure);
		Assert.That(ensureBody, Does.Contain("anchorMin = new Vector2(0f, 1f)"),
			"full vertical stretch under VLG clips the map icons into a stub window.");
		Assert.That(ensureBody, Does.Contain("childForceExpandHeight = false"),
			"force-expand stretches every Texture Synthesis row instead of letting the scroll fill the tab.");
		Assert.That(ensureBody, Does.Contain("ScrollbarVisibility.Permanent"),
			"a hidden bar in a stub viewport looks like an empty panel.");
		int sizeNamed = src.IndexOf("void SizeNamedAddonScrollToFillPanel(", System.StringComparison.Ordinal);
		int sizeNamedEnd = src.IndexOf("void QueueGenericAddonScrollFill(", sizeNamed, System.StringComparison.Ordinal);
		Assert.That(sizeNamedEnd, Is.GreaterThan(sizeNamed));
		string sizeNamedBody = src.Substring(sizeNamed, sizeNamedEnd - sizeNamed);
		Assert.That(sizeNamedBody, Does.Contain("ExpandAddonPanelToFillShell("),
			"SPZ GO and Texture Synthesis must both stretch AddonPanel to the ribbon shell.");
		int expand = src.IndexOf("void ExpandAddonPanelToFillShell(", System.StringComparison.Ordinal);
		Assert.That(expand, Is.GreaterThan(0));
		string expandBody = src.Substring(expand, sizeNamed - expand);
		Assert.That(expandBody, Does.Contain("IsSpzGoAddonPanel(panel)"),
			"Nomad panel_width must survive tab show for Texture Synthesis; only SPZ GO forces inner width.");
		Assert.That(src, Does.Contain("if (IsSpzGoAddonPanel(go))"),
			"generic end-of-frame fill must not size a SPZ GO panel by leftover AddonScrollView.");
		int inset = sizeNamedBody.LastIndexOf("viewport.offsetMax = new Vector2(-scrollbarWidth, 0f)", System.StringComparison.Ordinal);
		int zeroSize = sizeNamedBody.LastIndexOf("viewport.sizeDelta = Vector2.zero", System.StringComparison.Ordinal);
		Assert.That(inset, Is.GreaterThan(zeroSize),
			"sizeDelta after the inset clears it, so the scrollbar covers the panel.");
		Assert.That(src, Does.Contain("padding.vertical"),
			"panel height must sit inside the ribbon shell padding or the last controls clip.");
		Assert.That(src, Does.Contain("ApplyGenericScrollContentLayout("),
			"Scroll content must apply row heights or the 7 map icons stay one row tall.");
		Assert.That(src, Does.Contain("SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, h)"),
			"Art-icon row rect must match the grid, not only LayoutElement.preferredHeight.");
		Assert.That(src, Does.Contain(".png"),
			"Preview load must fail closed on non-image paths.");
	}

	[Test]
	public void SocketAndPython_ExposeArtIconRpcs() {
		string sock = Read("Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs");
		Assert.That(sock, Does.Contain("spz.ui.add_art_icon"));
		Assert.That(sock, Does.Contain("spz.ui.add_art_icon_row"));
		Assert.That(sock, Does.Contain("AddonUiFloatParam"));
		Assert.That(sock, Does.Contain("\"cell_width\""));
		Assert.That(sock, Does.Contain("spz.ui.set_art_icon_image"));
		Assert.That(sock, Does.Contain("spz.ui.collapse_foldout"));
		Assert.That(sock, Does.Contain("[\"addon_rpc_version\"] = \"1.18\""));
		string ribbon = Read("Assets", "_gm", "Layouts", "RightPanel", "CommandRibbon_UI.cs");
		Assert.That(ribbon, Does.Contain("RefreshAddonPanelLayoutWhenShown(addonId)"),
			"Every add-on tab show must refill layout, not only StableProjectorz GO.");
		int retExisting = ribbon.IndexOf("Returning existing panel for", System.StringComparison.Ordinal);
		Assert.That(retExisting, Is.GreaterThan(0));
		int refreshExisting = ribbon.LastIndexOf("RefreshAddonPanelLayoutWhenShown(addonId)", retExisting, System.StringComparison.Ordinal);
		Assert.That(refreshExisting, Is.GreaterThan(0).And.LessThan(retExisting),
			"Reusing a live ribbon shell must refill layout, not only re-subscribe the tab.");
		Assert.That(ribbon, Does.Contain("ShowOnePanel(recreated.gameObject)"),
			"Recreating a visible add-on shell must not leave CreateFresh's SetActive(false) blank tab.");
		string py = Read("Assets", "StreamingAssets", "AddonSystem", "spz.py");
		Assert.That(py, Does.Contain("def add_art_icon("));
		Assert.That(py, Does.Contain("def add_art_icon_row("));
		Assert.That(py, Does.Contain("def set_art_icon_image("));
		Assert.That(py, Does.Contain("def collapse_foldout("));
	}

	[Test]
	public void TextureSynthesisAddon_RegistersMapArtIcons() {
		string init = Read("Assets", "StreamingAssets", "Addons", "TextureSynthesisSPZ", "__init__.py");
		Assert.That(init, Does.Contain("add_art_icon_row("));
		Assert.That(init, Does.Contain("add_art_icon("));
		Assert.That(init, Does.Contain("set_art_icon_image"));
		Assert.That(init, Does.Contain("generate_{key}"));
		Assert.That(init, Does.Not.Contain("host.add_button(\"Albedo\""));
		Assert.That(init, Does.Contain("def _refresh_art_icon("));
		Assert.That(init, Does.Contain("def _after_generation_pass("));
		Assert.That(init, Does.Contain("_refresh_art_icon(map_key, path)"));
		Assert.That(init, Does.Contain("_restore_existing_map_previews(settings)"),
			"Reload must restore map previews without treating the last MAP_ORDER file as the active UV slot.");
		Assert.That(init, Does.Contain("_refresh_art_icon(key, written)"),
			"Reload must restore already-exported map previews onto the cells.");
		Assert.That(init, Does.Contain("texture-synthesis-3d-base-condensed"));
		Assert.That(init, Does.Contain("colormap"));
		Assert.That(init, Does.Contain("muted realistic colors"));
		Assert.That(init, Does.Contain("def _generate_map_worker("),
			"Albedo click must return before prompt RPCs or Unity HTTP 8s-fails.");
		Assert.That(init, Does.Contain("sd.get_positive_prompt()"),
			"Map generate must merge into the live right-hand prompt, not replace it.");
		Assert.That(init, Does.Contain("def _coerce_live_prompt("),
			"RPC prompt payloads may be dicts; unwrap before merge.");
		Assert.That(init, Does.Contain("Could not read the live prompt"),
			"Failed prompt read must fail closed instead of substituting Subject.");
		Assert.That(init, Does.Contain("_panel.add_slider(\"LoRA weight\""),
			"LoRA weight must stay on the main strip.");
		Assert.That(init, Does.Contain("_panel.add_dropdown(\"View phrase\""),
			"View phrase must be preset templates, not a blank to memorize.");
		Assert.That(init, Does.Contain("_panel.add_text_input(\"Subject\", settings[\"subject\"], grow=True, tooltip="),
			"Subject must be a growing multiline prompt, not a single clipped line.");
		Assert.That(init, Does.Contain("_panel.add_text_input(\"Custom view phrase\""),
			"Users must still be able to type a free-text view phrase.");
		Assert.That(init, Does.Contain("def _view_phrase_strip_norms("),
			"Changing View phrase must not stack camera sentences in the live prompt.");
		Assert.That(init, Does.Contain("VIEW_PHRASE_PRESETS"),
			"View phrase dropdown options are a named template list.");
		Assert.That(init, Does.Contain("add_foldout(\"Advanced\", start_open=True"),
			"LoRA filename TMP must be parented while the Advanced drop-tab is still active.");
		Assert.That(init, Does.Contain("collapse_foldout(adv)"),
			"Advanced must collapse after seed so LoRA filename is not on the main strip.");
		Assert.That(init, Does.Contain("def _resolve_lora_name("),
			"Blank LoRA filename must fall back to the condensed default.");
		Assert.That(init, Does.Contain("def _resolve_lora_tag_style("),
			"Forge extra-networks only load <lora:name:w>; do not emit plain lora:name:w.");
		Assert.That(init, Does.Contain("def _bit_is_foreign_map_prose("),
			"Normal/roughness gens must not keep leftover albedo texture prose.");
		Assert.That(init, Does.Contain("def _marker_in_normalized("),
			"Albedo leftover match must not fire on hyphenated non-albedo.");
		Assert.That(init, Does.Contain("def _apply_consistency_gate("),
			"Non-albedo maps park IP-Adapter, then restore the albedo ControlNet setup.");
		Assert.That(init, Does.Contain("def _raise_denoise_for_map("),
			"Low img2img re-think reprints the current albedo onto every map.");
		Assert.That(init, Does.Contain("Derive maps from final UV"),
			"Finished UV can stay the img2img source for the other Texture Synthesis maps.");
		Assert.That(init, Does.Contain("def _tile_arm_plan("),
			"A loaded tile ControlNet can follow the finished UV via ContentCam.");
		Assert.That(init, Does.Contain("<lora:"),
			"README/defaults must not be the only place the angle tag appears — format_lora_tag must emit it.");
	}

	[Test]
	public void ApplyToAddonUiRoot_SkipsPreviewArtAndCompactsLabels() {
		string src = Read("Assets", "_gm", "Features", "AddonSystem", "SpzUiThemeOps.cs");
		int apply = src.IndexOf("public static void ApplyToAddonUiRoot(", System.StringComparison.Ordinal);
		Assert.That(apply, Is.GreaterThan(0));
		int next = src.IndexOf("public static void ApplySolidSquareChrome(", apply, System.StringComparison.Ordinal);
		string body = src.Substring(apply, next - apply);
		Assert.That(body, Does.Contain("IsSkipThemedGraphic(g)"),
			"Do not snapshot art-icon preview faces or Restore SPZ wipes the PNG tint.");
		Assert.That(body, Does.Contain("SpzUiThemeRole.ReadableBody"));
		Assert.That(body, Does.Contain("ApplyBoundChromeReadableBodyTmp"));
		Assert.That(body, Does.Contain("SpzUiThemeRole.CompactTool"));
		Assert.That(body, Does.Contain("ApplyBoundChromeCompactToolLabelTmp"));
		Assert.That(body, Does.Contain("GetComponentsInChildren<Scrollbar>(true)"),
			"Texture Synthesis AddonScrollbar must receive Nomad BoundChrome, not stay authored grey.");
		Assert.That(src, Does.Contain("static bool IsSkipThemedGraphic(Graphic graphic)"));
		int restore = src.IndexOf("public static void RestoreBoundChromeUnder(", System.StringComparison.Ordinal);
		int restoreNext = src.IndexOf("static void RemoveSyntheticHitFacesUnder(", restore, System.StringComparison.Ordinal);
		string restoreBody = src.Substring(restore, restoreNext - restore);
		Assert.That(restoreBody, Does.Contain("IsSkipThemedGraphic(g)"),
			"Leave path must not restore Skip-tagged preview faces over generated art.");
	}
}
