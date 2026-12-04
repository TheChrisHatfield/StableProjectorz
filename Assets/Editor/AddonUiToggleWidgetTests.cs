using System.Reflection;
using NUnit.Framework;
using spz;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class AddonUiToggleWidgetTests {

	[TearDown]
	public void TearDown() {
		SpzUiThemeOps.ResetTheme();
	}

	[Test]
	public void AddToggleGetSetValueAndThemeApply() {
		var host = new GameObject("AddonUiToggleHost");
		try {
			var mgr = host.AddComponent<AddonUI_MGR>();
			// Seed registry map used by CreatePanel/AddToggle without full ribbon.
			var field = typeof(AddonUI_MGR).GetField("_addonUIElements",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			Assert.That(field, Is.Not.Null);
			var dict = (System.Collections.IDictionary)field.GetValue(mgr);
			const string addonId = "ToggleTestAddon";
			dict[addonId] = new System.Collections.Generic.List<GameObject>();

			var panel = new GameObject("AddonPanel_ToggleTest");
			panel.transform.SetParent(host.transform, false);
			panel.AddComponent<RectTransform>();
			panel.AddComponent<Image>();
			((System.Collections.Generic.List<GameObject>)dict[addonId]).Add(panel);
			string panelId = panel.GetInstanceID().ToString();

			string elementId = mgr.AddToggle(addonId, panelId, "Demo toggle", false, null);
			Assert.That(elementId, Is.Not.Null.And.Not.Empty);
			Assert.That(mgr.GetUIElementValue(elementId), Is.EqualTo(false));
			Assert.That(mgr.SetUIElementValue(elementId, true), Is.True);
			Assert.That(mgr.GetUIElementValue(elementId), Is.EqualTo(true));

			Assert.That(SpzUiThemeOps.TryApplyTheme(
				"p1-experiment",
				new Newtonsoft.Json.Linq.JObject { ["accent"] = "#F2CA50", ["font_scale"] = 1.2 },
				"replace",
				out string error), Is.True, error);
			SpzUiThemeOps.ApplyToAddonUiRoot(panel);
			var toggle = panel.GetComponentInChildren<Toggle>(true);
			Assert.That(toggle, Is.Not.Null);
			Assert.That(toggle.graphic, Is.Not.Null);
			Assert.That(toggle.graphic, Is.InstanceOf<Image>());
			Assert.That(((Image)toggle.graphic).sprite, Is.Not.Null,
				"AddToggle Checkmark must have a sprite or ON state is invisible.");
		} finally {
			Object.DestroyImmediate(host);
			SpzUiThemeOps.ResetTheme();
		}
	}

	[Test]
	public void AddToggle_CheckmarkVisibilityMatchesInitialState() {
		var host = new GameObject("AddonUiToggleStateHost");
		try {
			var mgr = host.AddComponent<AddonUI_MGR>();
			var field = typeof(AddonUI_MGR).GetField("_addonUIElements",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			var dict = (System.Collections.IDictionary)field.GetValue(mgr);
			const string addonId = "ToggleStateAddon";
			dict[addonId] = new System.Collections.Generic.List<GameObject>();

			var panel = new GameObject("AddonPanel_ToggleState");
			panel.transform.SetParent(host.transform, false);
			panel.AddComponent<RectTransform>();
			panel.AddComponent<Image>();
			((System.Collections.Generic.List<GameObject>)dict[addonId]).Add(panel);
			string panelId = panel.GetInstanceID().ToString();

			mgr.AddToggle(addonId, panelId, "Off toggle", false, null);
			mgr.AddToggle(addonId, panelId, "On toggle", true, null);

			var offToggle = panel.GetComponentInChildren<Toggle>(true);
			Toggle onToggle = null;
			foreach (var t in panel.GetComponentsInChildren<Toggle>(true)) {
				if (t != null && t.gameObject.name == "Toggle_On toggle")
					onToggle = t;
				if (t != null && t.gameObject.name == "Toggle_Off toggle")
					offToggle = t;
			}

			Assert.That(offToggle, Is.Not.Null, "OFF toggle must be found under AddonScrollContent");
			Assert.That(onToggle, Is.Not.Null, "ON toggle must be found under AddonScrollContent");
			Assert.That(offToggle.isOn, Is.False);
			Assert.That(onToggle.isOn, Is.True);

			// Toggle.graphic is a plain field and OnEnable's PlayEffect runs before the checkmark exists,
			// so a persisted-ON setting would render identically to OFF unless the alpha is synced.
			Assert.That(offToggle.graphic.canvasRenderer.GetAlpha(), Is.EqualTo(0f).Within(0.001f),
				"an OFF toggle must not draw its checkmark");
			Assert.That(onToggle.graphic.canvasRenderer.GetAlpha(), Is.EqualTo(1f).Within(0.001f),
				"an ON toggle must draw its checkmark");
		} finally {
			Object.DestroyImmediate(host);
			SpzUiThemeOps.ResetTheme();
		}
	}

	[Test]
	public void GetUIElementValue_ReadsLiveToggleNotStaleCache() {
		var host = new GameObject("AddonUiToggleLiveHost");
		try {
			var mgr = host.AddComponent<AddonUI_MGR>();
			var field = typeof(AddonUI_MGR).GetField("_addonUIElements",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			var dict = (System.Collections.IDictionary)field.GetValue(mgr);
			const string addonId = "ToggleLiveAddon";
			dict[addonId] = new System.Collections.Generic.List<GameObject>();

			var panel = new GameObject("AddonPanel_ToggleLive");
			panel.transform.SetParent(host.transform, false);
			panel.AddComponent<RectTransform>();
			panel.AddComponent<Image>();
			((System.Collections.Generic.List<GameObject>)dict[addonId]).Add(panel);
			string panelId = panel.GetInstanceID().ToString();

			string elementId = mgr.AddToggle(addonId, panelId, "Live toggle", false, null);
			Assert.That(mgr.SetUIElementValue(elementId, false), Is.True);
			var toggle = panel.GetComponentInChildren<Toggle>(true);
			Assert.That(toggle, Is.Not.Null);
			toggle.SetIsOnWithoutNotify(true);
			Assert.That(mgr.GetUIElementValue(elementId), Is.EqualTo(true),
				"Texture Synthesis (and others) read get_value on click; a stale cache would reuse the default subject/toggles.");
		} finally {
			Object.DestroyImmediate(host);
			SpzUiThemeOps.ResetTheme();
		}
	}

	[Test]
	public void GenericAddonScrollbar_NomadTintsHandleAndRestoreSpzClearsIt() {
		var host = new GameObject("AddonUiScrollThemeHost");
		try {
			SpzUiThemeOps.ResetTheme();
			var mgr = host.AddComponent<AddonUI_MGR>();
			var field = typeof(AddonUI_MGR).GetField("_addonUIElements",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			var dict = (System.Collections.IDictionary)field.GetValue(mgr);
			const string addonId = "ScrollThemeAddon";
			dict[addonId] = new System.Collections.Generic.List<GameObject>();

			var panel = new GameObject("AddonPanel_ScrollTheme");
			panel.transform.SetParent(host.transform, false);
			panel.AddComponent<RectTransform>();
			panel.AddComponent<Image>();
			((System.Collections.Generic.List<GameObject>)dict[addonId]).Add(panel);
			string panelId = panel.GetInstanceID().ToString();
			mgr.AddToggle(addonId, panelId, "Scroll toggle", false, null);

			var bar = panel.GetComponentInChildren<Scrollbar>(true);
			Assert.That(bar, Is.Not.Null, "generic AddonScrollbar must exist after the first widget");
			Assert.That(bar.handleRect, Is.Not.Null);
			var handle = bar.handleRect.GetComponent<Image>();
			Assert.That(handle, Is.Not.Null);
			Color authored = handle.color;

			SpzUiThemeOps.ApplyToAddonUiRoot(panel);
			Assert.That(handle.color, Is.EqualTo(authored),
				"builtin default must keep the authored scrollbar (silo).");
			var track = bar.GetComponent<Image>();
			Assert.That(track.color.a, Is.EqualTo(SpzUiThemeOps.AddonScrollbarTrackAlpha).Within(0.02f),
				"add-on scroll track must stay semi-transparent so it does not hide the panel.");
			Assert.That(handle.color.a, Is.EqualTo(SpzUiThemeOps.AddonScrollbarHandleAlpha).Within(0.02f),
				"add-on scroll thumb must stay semi-transparent.");

			Assert.That(SpzUiThemeOps.TryApplyTheme(
				"p1-experiment",
				new Newtonsoft.Json.Linq.JObject {
					["field_bg"] = "#111111FF",
					["handle"] = "#F2CA50FF",
					["accent"] = "#F2CA50FF",
				},
				"replace",
				out string error), Is.True, error);
			SpzUiThemeOps.ApplyToAddonUiRoot(panel);
			var nomadHandle = SpzUiThemeOps.Active.handle;
			Assert.That(handle.color.r, Is.EqualTo(nomadHandle.r).Within(0.02f));
			Assert.That(handle.color.g, Is.EqualTo(nomadHandle.g).Within(0.02f));
			Assert.That(handle.color.b, Is.EqualTo(nomadHandle.b).Within(0.02f));
			Assert.That(handle.color.a, Is.EqualTo(SpzUiThemeOps.AddonScrollbarHandleAlpha).Within(0.02f),
				"Nomad must tint the thumb without making the scrollbar opaque.");

			SpzUiThemeOps.ResetTheme();
			SpzUiThemeOps.RestoreBoundChromeUnder(panel.transform);
			Assert.That(handle.color, Is.EqualTo(authored),
				"Restore SPZ must return the authored scrollbar.");
		} finally {
			Object.DestroyImmediate(host);
			SpzUiThemeOps.ResetTheme();
		}
	}

	[Test]
	public void GenericAddonScroll_FillsRibbonShellInsteadOfStubWindow() {
		var host = new GameObject("GenericScrollFillHost");
		try {
			var mgr = host.AddComponent<AddonUI_MGR>();
			var field = typeof(AddonUI_MGR).GetField("_addonUIElements",
				BindingFlags.Instance | BindingFlags.NonPublic);
			var dict = (System.Collections.IDictionary)field.GetValue(mgr);
			const string addonId = "ScrollFillAddon";
			dict[addonId] = new System.Collections.Generic.List<GameObject>();

			var shell = new GameObject("Panel_ScrollFillAddon", typeof(RectTransform));
			shell.transform.SetParent(host.transform, false);
			var shellRt = shell.GetComponent<RectTransform>();
			shellRt.anchorMin = shellRt.anchorMax = new Vector2(0.5f, 0.5f);
			shellRt.sizeDelta = new Vector2(320f, 480f);
			var shellVlg = shell.AddComponent<VerticalLayoutGroup>();
			shellVlg.spacing = 8f;
			shellVlg.padding = new RectOffset(8, 8, 8, 8);
			shellVlg.childControlHeight = false;
			shellVlg.childControlWidth = true;
			shellVlg.childForceExpandHeight = false;
			shellVlg.childForceExpandWidth = true;

			var panel = new GameObject("AddonPanel_ScrollFill");
			panel.transform.SetParent(shell.transform, false);
			var panelRt = panel.AddComponent<RectTransform>();
			panelRt.anchorMin = Vector2.zero;
			panelRt.anchorMax = Vector2.one;
			panelRt.sizeDelta = Vector2.zero;
			panel.AddComponent<Image>().color = new Color(0.2f, 0.2f, 0.2f, 0.8f);
			var vlg = panel.AddComponent<VerticalLayoutGroup>();
			vlg.childControlWidth = true;
			vlg.childControlHeight = true;
			vlg.childForceExpandWidth = true;
			vlg.childForceExpandHeight = true;
			vlg.padding = new RectOffset(8, 8, 8, 8);
			vlg.spacing = 8f;

			var title = new GameObject("Title", typeof(RectTransform));
			title.transform.SetParent(panel.transform, false);
			var titleLe = title.AddComponent<LayoutElement>();
			titleLe.preferredHeight = 24f;
			titleLe.minHeight = 16f;
			titleLe.flexibleHeight = 0f;
			titleLe.flexibleWidth = 1f;
			var titleTmp = title.AddComponent<TextMeshProUGUI>();
			titleTmp.text = "Texture Synthesis";
			titleTmp.color = Color.white;

			((System.Collections.Generic.List<GameObject>)dict[addonId]).Add(panel);
			string panelId = panel.GetInstanceID().ToString();
			mgr.AddTextInput(addonId, panelId, "Subject", "a croissant, flaky, buttery, freshly baked");
			mgr.AddTextInput(addonId, panelId, "LoRA name", "texture-synthesis-sdxl-lora");
			mgr.AddToggle(addonId, panelId, "Auto-save PNG after gen", true, null);

			typeof(AddonUI_MGR).GetMethod("EnsureGenericAddonPanelScroll",
					BindingFlags.Instance | BindingFlags.NonPublic)
				.Invoke(mgr, new object[] { panel });
			LayoutRebuilder.ForceRebuildLayoutImmediate(shellRt);
			LayoutRebuilder.ForceRebuildLayoutImmediate(panelRt);
			Canvas.ForceUpdateCanvases();
			mgr.RefreshAddonPanelLayoutWhenShown(addonId);
			LayoutRebuilder.ForceRebuildLayoutImmediate(shellRt);
			LayoutRebuilder.ForceRebuildLayoutImmediate(panelRt);
			Canvas.ForceUpdateCanvases();

			Assert.That(panelRt.rect.height, Is.GreaterThan(shellRt.rect.height * 0.85f),
				"AddonPanel must occupy the tab like SPZ GO, not a content-tall strip over empty shell.");

			var scrollRt = panel.transform.Find("AddonScrollView") as RectTransform;
			Assert.That(scrollRt, Is.Not.Null);
			Assert.That(scrollRt.anchorMin.y, Is.EqualTo(1f).Within(0.001f),
				"full vertical stretch under VLG is the Subject+LoRA stub window");
			Assert.That(scrollRt.rect.height, Is.GreaterThan(200f),
				"scroll must fill the ribbon, not clip maps into two fields");
			Assert.That(scrollRt.rect.height, Is.GreaterThan(panelRt.rect.height * 0.70f),
				"empty panel below Subject/LoRA means the viewport never took the leftover height");

			var scroll = scrollRt.GetComponent<ScrollRect>();
			Assert.That(scroll.verticalScrollbarVisibility, Is.EqualTo(ScrollRect.ScrollbarVisibility.Permanent));

			var lora = panel.transform.Find("AddonScrollView/Viewport/AddonScrollContent/TextInput_LoRA name");
			Assert.That(lora, Is.Not.Null, "LoRA row must live in scroll content, not get clipped off the stub");
			var loraField = lora.GetComponentInChildren<TMP_InputField>(true);
			Assert.That(loraField, Is.Not.Null);
			Assert.That(loraField.textComponent, Is.Not.Null);
			Assert.That(loraField.textComponent.color.grayscale, Is.GreaterThan(0.55f),
				"LoRA value must stay light-on-dark; a clipped/masked row reads as near-black text.");
		} finally {
			Object.DestroyImmediate(host);
			SpzUiThemeOps.ResetTheme();
		}
	}

	[Test]
	public void ArtIconFaceColor_CaptionCentersOnFaceSquare() {
		var host = new GameObject("ArtDialFaceHost");
		try {
			var mgr = host.AddComponent<AddonUI_MGR>();
			var field = typeof(AddonUI_MGR).GetField("_addonUIElements",
				BindingFlags.Instance | BindingFlags.NonPublic);
			var dict = (System.Collections.IDictionary)field.GetValue(mgr);
			const string addonId = "ArtDialAddon";
			dict[addonId] = new System.Collections.Generic.List<GameObject>();

			var panel = new GameObject("AddonPanel_ArtDial");
			panel.transform.SetParent(host.transform, false);
			panel.AddComponent<RectTransform>();
			panel.AddComponent<Image>();
			((System.Collections.Generic.List<GameObject>)dict[addonId]).Add(panel);
			string panelId = panel.GetInstanceID().ToString();

			string rowId = mgr.AddArtIconRow(addonId, panelId, 76f, 100f, 3);
			string cellId = mgr.AddArtIconButton(addonId, rowId, "1", "select_camera_1", "Circle", "#2F6F4E", null, 76f, 100f);
			Assert.That(cellId, Is.Not.Null.And.Not.Empty);
			Assert.That(mgr.SetArtIconFaceColor(cellId, "#2F6F4E"), Is.True);

			var cell = panel.GetComponentInChildren<Button>(true).transform;
			var face = cell.Find("ArtPreview") as RectTransform;
			var caption = cell.Find("ArtLabel") as RectTransform;
			Assert.That(face, Is.Not.Null);
			Assert.That(caption, Is.Not.Null);
			Assert.That(caption.anchorMin, Is.EqualTo(face.anchorMin),
				"number must center on the green face, not the whole cell");
			Assert.That(caption.anchorMax, Is.EqualTo(face.anchorMax));
			Assert.That(face.GetComponent<Image>().color.g, Is.GreaterThan(face.GetComponent<Image>().color.r),
				"face keeps the Multi View Z green");
		} finally {
			Object.DestroyImmediate(host);
			SpzUiThemeOps.ResetTheme();
		}
	}

	[Test]
	public void ArtIconRow_SevenMapsOccupyThreeRows() {
		var host = new GameObject("ArtIconRowHost");
		try {
			var mgr = host.AddComponent<AddonUI_MGR>();
			var field = typeof(AddonUI_MGR).GetField("_addonUIElements",
				BindingFlags.Instance | BindingFlags.NonPublic);
			var dict = (System.Collections.IDictionary)field.GetValue(mgr);
			const string addonId = "ArtRowAddon";
			dict[addonId] = new System.Collections.Generic.List<GameObject>();

			var panel = new GameObject("AddonPanel_ArtRow");
			panel.transform.SetParent(host.transform, false);
			panel.AddComponent<RectTransform>();
			panel.AddComponent<Image>();
			((System.Collections.Generic.List<GameObject>)dict[addonId]).Add(panel);
			string panelId = panel.GetInstanceID().ToString();

			string rowId = mgr.AddArtIconRow(addonId, panelId);
			Assert.That(rowId, Is.Not.Null.And.Not.Empty);
			string[] labels = { "Albedo", "Normal", "Roughness", "Height", "Specular", "AO", "Metallic" };
			foreach (string label in labels)
				Assert.That(mgr.AddArtIconButton(addonId, rowId, label, "generate_" + label, "Image", "#888888"),
					Is.Not.Null.And.Not.Empty, label);

			var row = panel.GetComponentInChildren<GridLayoutGroup>(true);
			Assert.That(row, Is.Not.Null);
			var rowRt = row.GetComponent<RectTransform>();
			var le = row.GetComponent<LayoutElement>();
			Assert.That(le.preferredHeight, Is.GreaterThan(200f),
				"seven maps at 3 columns need three rows, not a 108px stub");
			Assert.That(rowRt.rect.height, Is.GreaterThan(200f).And.EqualTo(le.preferredHeight).Within(0.5f),
				"row rect must match preferred height or lower maps overlap Generate all");

			var contentVlg = row.transform.parent.GetComponent<VerticalLayoutGroup>();
			Assert.That(contentVlg, Is.Not.Null);
			Assert.That(contentVlg.childControlHeight, Is.True);
			Assert.That(contentVlg.childForceExpandHeight, Is.False);
		} finally {
			Object.DestroyImmediate(host);
			SpzUiThemeOps.ResetTheme();
		}
	}

	[Test]
	public void BuildNotifyValueChangeRequestBody_SerializesToggleAndSlider() {
		string toggleBody = AddonUI_MGR.BuildNotifyValueChangeRequestBody("demo", "el1", "toggle", true);
		Assert.That(toggleBody, Does.Contain("\"addon_id\":\"demo\""));
		Assert.That(toggleBody, Does.Contain("\"element_id\":\"el1\""));
		Assert.That(toggleBody, Does.Contain("\"element_type\":\"toggle\""));
		Assert.That(toggleBody, Does.Contain("\"value\":true"));

		string sliderBody = AddonUI_MGR.BuildNotifyValueChangeRequestBody("demo", "el2", "slider", 0.5f);
		Assert.That(sliderBody, Does.Contain("\"element_type\":\"slider\""));
		Assert.That(sliderBody, Does.Contain("\"value\":0.5"));
	}

	[Test]
	public void GrowTextInput_IsMultilineWithAResizeGrip_SingleLineStaysSingleLine() {
		var host = new GameObject("GrowFieldHost");
		try {
			var mgr = host.AddComponent<AddonUI_MGR>();
			var field = typeof(AddonUI_MGR).GetField("_addonUIElements",
				BindingFlags.Instance | BindingFlags.NonPublic);
			var dict = (System.Collections.IDictionary)field.GetValue(mgr);
			const string addonId = "GrowFieldAddon";
			dict[addonId] = new System.Collections.Generic.List<GameObject>();

			var panel = new GameObject("AddonPanel_Grow");
			panel.transform.SetParent(host.transform, false);
			var panelRt = panel.AddComponent<RectTransform>();
			panelRt.sizeDelta = new Vector2(280f, 400f);
			panel.AddComponent<Image>();
			((System.Collections.Generic.List<GameObject>)dict[addonId]).Add(panel);
			string panelId = panel.GetInstanceID().ToString();

			mgr.AddTextInput(addonId, panelId, "Subject",
				"full-body stylized hand-painted texture of a bald male character, smooth warm skin tones",
				false, true);
			mgr.AddTextInput(addonId, panelId, "Asset name", "BaldMale");

			var subject = FindNamed(panel.transform, "TextInput_Subject");
			Assert.That(subject, Is.Not.Null);
			var subjectField = subject.GetComponentInChildren<TMP_InputField>(true);
			Assert.That(subjectField.lineType, Is.EqualTo(TMP_InputField.LineType.MultiLineNewline));
			Assert.That(subjectField.textComponent.enableWordWrapping, Is.True);
			var grip = subject.Find("ResizeGrip");
			Assert.That(grip, Is.Not.Null, "Subject needs a grip so the prompt box can be pulled taller.");
			var sizer = grip.GetComponent<AddonGrowTextField>();
			Assert.That(sizer, Is.Not.Null);
			Assert.That(sizer.minFieldHeight, Is.GreaterThanOrEqualTo(72f));
			var fieldRt = subjectField.GetComponent<RectTransform>();
			fieldRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 260f);
			sizer.Refit();
			var subjectLe = subjectField.GetComponent<LayoutElement>();
			Assert.That(subjectLe.preferredHeight, Is.GreaterThanOrEqualTo(sizer.minFieldHeight));
			subjectLe.preferredHeight = 160f;
			var esGo = new GameObject("EventSystem");
			esGo.transform.SetParent(host.transform, false);
			var es = esGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
			var drag = new UnityEngine.EventSystems.PointerEventData(es);
			sizer.OnBeginDrag(drag);
			drag.delta = new Vector2(0f, 70f);
			sizer.OnDrag(drag);
			Assert.That(subjectLe.preferredHeight, Is.LessThan(160f).And.GreaterThanOrEqualTo(sizer.minFieldHeight),
				"The grip must be able to shorten a tall prompt so the map buttons stay reachable.");

			var asset = FindNamed(panel.transform, "TextInput_Asset name");
			var assetField = asset.GetComponentInChildren<TMP_InputField>(true);
			Assert.That(assetField.lineType, Is.EqualTo(TMP_InputField.LineType.SingleLine));
			Assert.That(asset.Find("ResizeGrip"), Is.Null);
		} finally {
			Object.DestroyImmediate(host);
		}
	}

	[Test]
	public void AddTextInput_TooltipUsesSharedHover_EmptyTipAddsNothing() {
		var host = new GameObject("TooltipHost");
		try {
			var mgr = host.AddComponent<AddonUI_MGR>();
			var field = typeof(AddonUI_MGR).GetField("_addonUIElements",
				BindingFlags.Instance | BindingFlags.NonPublic);
			var dict = (System.Collections.IDictionary)field.GetValue(mgr);
			const string addonId = "TipAddon";
			dict[addonId] = new System.Collections.Generic.List<GameObject>();

			var panel = new GameObject("AddonPanel_Tip");
			panel.transform.SetParent(host.transform, false);
			panel.AddComponent<RectTransform>();
			panel.AddComponent<Image>();
			((System.Collections.Generic.List<GameObject>)dict[addonId]).Add(panel);
			string panelId = panel.GetInstanceID().ToString();

			mgr.AddTextInput(addonId, panelId, "Subject", "bald male", false, false,
				"Character description.");
			mgr.AddTextInput(addonId, panelId, "Asset name", "BaldMale");

			var subject = FindNamed(panel.transform, "TextInput_Subject");
			var tip = subject.GetComponent<CanShowTooltip_UI>();
			Assert.That(tip, Is.Not.Null);
			Assert.That(tip.tooltipText, Is.EqualTo("Character description."));
			var subjectLabel = subject.Find("Label").GetComponent<TMPro.TMP_Text>();
			Assert.That(subjectLabel.raycastTarget, Is.True,
				"Hovering the Subject caption must reach the tip.");
			var asset = FindNamed(panel.transform, "TextInput_Asset name");
			Assert.That(asset.GetComponent<CanShowTooltip_UI>(),
				Is.Null, "A widget with no tip must not show the placeholder tooltip.");
			Assert.That(asset.Find("Label").GetComponent<TMPro.TMP_Text>().raycastTarget, Is.False);
		} finally {
			Object.DestroyImmediate(host);
		}
	}

	static Transform FindNamed(Transform root, string name) {
		foreach (var t in root.GetComponentsInChildren<Transform>(true)) {
			if (t.name == name) return t;
		}
		return null;
	}
}
