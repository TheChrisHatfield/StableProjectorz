using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using spz;

/// <summary>
/// Multi View Z named user presets: Save/Load/Delete under nested Presets, plus live dropdown refresh.
/// </summary>
public sealed class MultiViewZUserPresetContractTests {

	static string Read(string relUnderAssets) {
		string path = Path.GetFullPath(Path.Combine(Application.dataPath, relUnderAssets));
		Assert.That(File.Exists(path), Is.True, path);
		return File.ReadAllText(path);
	}

	[Test]
	public void PresetFoldout_HasSaveLoadDeleteAndNameField() {
		string py = Read("StreamingAssets/Addons/StaticSubjectOrbitSPZ/__init__.py");
		int foldAt = py.IndexOf("preset_fold = camera_host.add_foldout(\"Presets\"", System.StringComparison.Ordinal);
		Assert.That(foldAt, Is.GreaterThanOrEqualTo(0));
		int settingsAt = py.IndexOf("settings_fold = _panel.add_foldout(\"Settings\"", foldAt, System.StringComparison.Ordinal);
		Assert.That(settingsAt, Is.GreaterThan(foldAt));
		string body = py.Substring(foldAt, settingsAt - foldAt).Replace("\r\n", "\n");
		Assert.That(body, Does.Contain("preset_host.add_foldout(\n        \"Named setups\""));
		Assert.That(body, Does.Not.Contain("preset_host.add_foldout(\n        \"Add cameras\""));
		Assert.That(body, Does.Contain("preset_host.add_button(\"Cardinal\""));
		Assert.That(body, Does.Not.Contain("compose_host.add_text_input(\"Modules\""));
		Assert.That(body, Does.Not.Contain("preset_host.add_text_input(\"Modules\""));
		Assert.That(body, Does.Not.Contain("preset_host.add_dropdown(\"Catalog\""));
		Assert.That(body, Does.Not.Contain("collapse_foldout(preset_fold)"),
			"Presets stays open so layouts and Named setups stay visible.");
		Assert.That(body, Does.Not.Contain("collapse_foldout(library_fold)"));
		string pyN = py.Replace("\r\n", "\n");
		int previewAt = pyN.IndexOf("preview_fold = _panel.add_foldout(\"Camera preview\"", System.StringComparison.Ordinal);
		int cameraAt = pyN.IndexOf("camera_fold = _panel.add_foldout(\"Camera settings\"", System.StringComparison.Ordinal);
		Assert.That(previewAt, Is.GreaterThanOrEqualTo(0));
		Assert.That(cameraAt, Is.GreaterThan(previewAt));
		string previewBody = pyN.Substring(previewAt, cameraAt - previewAt);
		Assert.That(previewBody, Does.Contain("preview_host.add_foldout(\n        \"Add cameras\""));
		Assert.That(previewBody, Does.Contain("compose_host.add_text_input("));
		Assert.That(previewBody, Does.Contain("\"Modules\""));
		Assert.That(previewBody, Does.Contain("compose_host.add_dropdown("));
		Assert.That(previewBody, Does.Contain("\"Catalog\""));
		Assert.That(previewBody, Does.Contain("compose_host.add_slider("));
		Assert.That(previewBody, Does.Contain("\"Remove slot\""));
		Assert.That(previewBody, Does.Contain("tooltip=\"Which camera number"));
		int arrowsAt = previewBody.IndexOf("preview_view_next", System.StringComparison.Ordinal);
		int composeAt = previewBody.IndexOf("\"Add cameras\"", System.StringComparison.Ordinal);
		Assert.That(composeAt, Is.GreaterThan(arrowsAt), "Add cameras sits under the preview square and arrows.");
		Assert.That(pyN, Does.Not.Contain("collapse_foldout(compose_fold)"));
		Assert.That(previewBody, Does.Contain("\"add_catalog_module\""));
		Assert.That(previewBody, Does.Contain("\"remove_catalog_module\""));
		Assert.That(previewBody, Does.Contain("compact_side=32, tooltip=\"Add angle\""));
		Assert.That(previewBody, Does.Contain("compact_side=32, tooltip=\"Remove angle\""));
		Assert.That(body, Does.Contain("library_host.add_text_input(\n        \"Name\""));
		Assert.That(body, Does.Contain("library_host.add_dropdown(\n        \"Saved\""));
		Assert.That(body, Does.Contain("\"Save\",\n        \"save_user_preset\""));
		Assert.That(body, Does.Contain("\"Load\",\n        \"load_user_preset\""));
		Assert.That(body, Does.Contain("\"Delete\",\n        \"delete_user_preset\""));
		Assert.That(body, Does.Contain("\"Delete all\",\n        \"delete_all_user_presets\""));
		Assert.That(body, Does.Contain("icon=\"Save\""));
		Assert.That(body, Does.Contain("icon=\"Folder\""));
		Assert.That(body, Does.Contain("icon=\"Trash\""));
		Assert.That(body, Does.Contain("icon=\"TrashAll\""));
		Assert.That(body, Does.Contain("compact=True"));
		Assert.That(body, Does.Contain("compact_side=32"));
		Assert.That(body, Does.Not.Contain("del_host.add_button"),
			"Save/Load/Delete/Delete all share one compact icon row.");
		Assert.That(py, Does.Contain("import orbit_user_presets"));
		Assert.That(py, Does.Contain("Add cameras (under Camera preview) is Catalog, Remove slot, and +/−"));
		Assert.That(py, Does.Contain("Named setups (under Presets) is Save / Load"));
		Assert.That(py, Does.Contain("Type a name for this preset, then Save"));
		int loadAt = pyN.IndexOf("def load_user_preset()", System.StringComparison.Ordinal);
		Assert.That(loadAt, Is.GreaterThanOrEqualTo(0));
		int loadEnd = pyN.IndexOf("\ndef delete_user_preset()", loadAt, System.StringComparison.Ordinal);
		Assert.That(loadEnd, Is.GreaterThan(loadAt));
		string loadBody = pyN.Substring(loadAt, loadEnd - loadAt);
		Assert.That(loadBody, Does.Contain("_layout = \"\""));
		Assert.That(loadBody, Does.Not.Contain("_layout = rec.get"));
	}

	[Test]
	public void SetDropdownOptions_ReplacesEntriesEndToEnd() {
		var host = new GameObject("DropOptHost");
		try {
			var mgr = host.AddComponent<AddonUI_MGR>();
			var field = typeof(AddonUI_MGR).GetField("_addonUIElements",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			var dict = (System.Collections.IDictionary)field.GetValue(mgr);
			const string addonId = "DropOptAddon";
			dict[addonId] = new List<GameObject>();
			var panel = new GameObject("AddonPanel_Drop", typeof(RectTransform));
			panel.transform.SetParent(host.transform, false);
			((List<GameObject>)dict[addonId]).Add(panel);
			string panelId = panel.GetInstanceID().ToString();
			string id = mgr.AddDropdown(addonId, panelId, "Saved", new List<string> { "(none)" }, 0);
			Assert.That(id, Is.Not.Null.And.Not.Empty);
			Assert.That(mgr.SetDropdownOptions(id, new List<string> { "Close face", "Orbit six" }, 1), Is.True);
			Assert.That(mgr.GetUIElementValue(id), Is.EqualTo(1));
			var dropdown = panel.GetComponentInChildren<TMP_Dropdown>(true);
			Assert.That(dropdown.options.Count, Is.EqualTo(2));
			Assert.That(dropdown.options[0].text, Is.EqualTo("Close face"));
			Assert.That(dropdown.captionText.text, Is.EqualTo("Orbit six"));
			Assert.That(mgr.SetDropdownOptions(id, new List<string>(), 0), Is.True);
			Assert.That(dropdown.options.Count, Is.EqualTo(1));
			Assert.That(dropdown.options[0].text, Is.EqualTo("(none)"));
			int templates = 0;
			for (int i = 0; i < dropdown.transform.childCount; i++) {
				if (dropdown.transform.GetChild(i).name == "Template")
					templates++;
			}
			Assert.That(templates, Is.EqualTo(1), "inactive Template must be replaced, not stacked");
		} finally {
			UnityEngine.Object.DestroyImmediate(host);
		}
	}

	[Test]
	public void LineIcon_IsNotTreatedAsAuthoredIconToHide() {
		string ops = Read("_gm/Features/AddonSystem/SpzUiThemeOps.cs");
		Assert.That(ops, Does.Contain("if (name.Equals(\"LineIcon\", StringComparison.Ordinal))"));
		Assert.That(ops, Does.Contain("n == \"LineIcon\""));
		string ui = Read("_gm/Features/AddonSystem/AddonUI_MGR.cs");
		Assert.That(ui, Does.Contain("ApplyButtonLineIcon"));
		Assert.That(ui, Does.Contain("not <see cref=\"SpzUiThemeOps.ApplyControlLineIcon\"/>"));
		Assert.That(ui, Does.Not.Contain("tmp.transform.parent != buttonObj.transform"),
			"Prefab captions are often nested; hide every TMP under an icon button.");
		Assert.That(ui, Does.Contain("le.preferredHeight = 36f"),
			"Inline rows must fit 32px Save icons and 36px preview arrows.");
		Assert.That(ui, Does.Contain("layout.childControlHeight = false"));
	}

	[Test]
	public void SocketAndPython_WhitelistSetDropdownOptions() {
		string sock = Read("_gm/Features/AddonSystem/Addon_SocketServer.cs");
		Assert.That(sock, Does.Contain("\"spz.ui.set_dropdown_options\""));
		Assert.That(sock, Does.Contain("uiMgr.SetDropdownOptions(dropId, dropOpts, dropIx)"));
		string py = Read("StreamingAssets/AddonSystem/spz.py");
		Assert.That(py, Does.Contain("def set_dropdown_options(self, element_id, options, index=0):"));
	}

	[Test]
	public void AddButton_LineIconHidesCaptionAndAddsGlyph() {
		var host = new GameObject("IconBtnHost");
		try {
			var mgr = host.AddComponent<AddonUI_MGR>();
			var field = typeof(AddonUI_MGR).GetField("_addonUIElements",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			var dict = (System.Collections.IDictionary)field.GetValue(mgr);
			const string addonId = "IconBtnAddon";
			dict[addonId] = new List<GameObject>();
			var panel = new GameObject("AddonPanel_IconBtn", typeof(RectTransform));
			panel.transform.SetParent(host.transform, false);
			((List<GameObject>)dict[addonId]).Add(panel);
			string panelId = panel.GetInstanceID().ToString();
			string id = mgr.AddButton(addonId, panelId, "Save", "save_user_preset",
				tooltip: "Save the current cameras", compact: true, lineIconName: "Save");
			Assert.That(id, Is.Not.Null.And.Not.Empty);
			var button = panel.GetComponentInChildren<Button>(true);
			Assert.That(button, Is.Not.Null);
			var tmp = button.GetComponentInChildren<TextMeshProUGUI>(true);
			Assert.That(tmp == null || !tmp.enabled || string.IsNullOrEmpty(tmp.text));
			var glyph = button.transform.Find("LineIcon")?.GetComponent<Image>();
			Assert.That(glyph, Is.Not.Null);
			Assert.That(glyph.sprite, Is.EqualTo(UiRuntimeSprites.GetLineIcon(StudioLineIcon.Save)));
			Assert.That(glyph.enabled, Is.True, "LineIcon must stay visible (not Nomad authored-icon hide).");
			var le = button.GetComponent<LayoutElement>();
			Assert.That(le.preferredWidth, Is.EqualTo(le.preferredHeight));
			Assert.That(le.flexibleWidth, Is.EqualTo(0f));
		} finally {
			UnityEngine.Object.DestroyImmediate(host);
		}
	}

	[Test]
	public void AddSlider_IntegerRangeShowsWholeNumbers() {
		var host = new GameObject("SliderHost");
		try {
			var mgr = host.AddComponent<AddonUI_MGR>();
			var field = typeof(AddonUI_MGR).GetField("_addonUIElements",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			var dict = (System.Collections.IDictionary)field.GetValue(mgr);
			const string addonId = "SliderAddon";
			dict[addonId] = new List<GameObject>();
			var panel = new GameObject("AddonPanel_Slider", typeof(RectTransform));
			panel.transform.SetParent(host.transform, false);
			((List<GameObject>)dict[addonId]).Add(panel);
			string panelId = panel.GetInstanceID().ToString();
			string id = mgr.AddSlider(addonId, panelId, "Remove slot", 1f, 6f, 1f);
			Assert.That(id, Is.Not.Null.And.Not.Empty);
			Slider slot = null;
			TextMeshProUGUI valueTmp = null;
			var rows = panel.GetComponentsInChildren<Transform>(true);
			for (int i = 0; i < rows.Length; i++) {
				var t = rows[i];
				if (t == null || t.name != "Slider_Remove slot")
					continue;
				slot = t.GetComponentInChildren<Slider>(true);
				var valueT = t.Find("Value");
				if (valueT != null)
					valueTmp = valueT.GetComponent<TextMeshProUGUI>();
				break;
			}
			Assert.That(slot, Is.Not.Null);
			Assert.That(slot.wholeNumbers, Is.True, "Remove slot is 1–6; do not show 1.00.");
			Assert.That(valueTmp, Is.Not.Null);
			Assert.That(valueTmp.text, Is.EqualTo("1"));
			string fracId = mgr.AddSlider(addonId, panelId, "Blend", 0f, 1f, 0.25f);
			Assert.That(fracId, Is.Not.Null.And.Not.Empty);
			Slider frac = null;
			rows = panel.GetComponentsInChildren<Transform>(true);
			for (int i = 0; i < rows.Length; i++) {
				var t = rows[i];
				if (t != null && t.name == "Slider_Blend") {
					frac = t.GetComponentInChildren<Slider>(true);
					break;
				}
			}
			Assert.That(frac, Is.Not.Null);
			Assert.That(frac.wholeNumbers, Is.False);
		} finally {
			UnityEngine.Object.DestroyImmediate(host);
		}
	}
}
