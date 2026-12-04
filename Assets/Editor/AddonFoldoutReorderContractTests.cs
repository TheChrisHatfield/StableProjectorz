using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using spz;

/// <summary>
/// Add-on foldouts (Multi View Z Camera settings / Settings / Presets / Before Generate)
/// can be drag-shuffled; grow notes have a pull-down grip that does not yield to the panel ScrollRect.
/// </summary>
public sealed class AddonFoldoutReorderContractTests {

	[Test]
	public void IsFoldoutRoot_DoesNotTreatHeaderOrContentAsASection() {
		var content = new GameObject("FoldoutContent_Camera settings");
		var header = new GameObject("FoldoutHeader_Camera settings");
		var root = new GameObject("Foldout_Camera settings");
		try {
			Assert.That(AddonFoldoutReorder.IsFoldoutRoot(root.transform), Is.True);
			Assert.That(AddonFoldoutReorder.IsFoldoutRoot(content.transform), Is.False);
			Assert.That(AddonFoldoutReorder.IsFoldoutRoot(header.transform), Is.False);
		} finally {
			Object.DestroyImmediate(content);
			Object.DestroyImmediate(header);
			Object.DestroyImmediate(root);
		}
	}

	[Test]
	public void SaveOrder_NestedParentDoesNotOverwritePanelKey() {
		const string addonId = "FoldoutKeyScopeAddon";
		var panel = new GameObject("AddonScrollContent", typeof(RectTransform));
		var nested = new GameObject("FoldoutContent_Camera settings", typeof(RectTransform));
		try {
			PlayerPrefs.DeleteKey(AddonFoldoutReorder.PrefsKey(addonId));
			PlayerPrefs.DeleteKey(AddonFoldoutReorder.PrefsKey(addonId, nested.transform));
			MakeFoldout(panel.transform, "Camera settings");
			MakeFoldout(panel.transform, "Settings");
			MakeFoldout(nested.transform, "Presets");
			AddonFoldoutReorder.SaveOrder(panel.transform, addonId);
			AddonFoldoutReorder.SaveOrder(nested.transform, addonId);
			Assert.That(PlayerPrefs.GetString(AddonFoldoutReorder.PrefsKey(addonId), ""),
				Is.EqualTo("Camera settings|Settings"));
			Assert.That(PlayerPrefs.GetString(AddonFoldoutReorder.PrefsKey(addonId, nested.transform), ""),
				Is.EqualTo("Presets"));
		} finally {
			PlayerPrefs.DeleteKey(AddonFoldoutReorder.PrefsKey(addonId));
			PlayerPrefs.DeleteKey(AddonFoldoutReorder.PrefsKey(addonId, nested.transform));
			Object.DestroyImmediate(panel);
			Object.DestroyImmediate(nested);
		}
	}

	[Test]
	public void ApplyLabelOrder_PermutesFoldoutsAndLeavesNonFoldoutSiblings() {
		var parent = new GameObject("PanelContent", typeof(RectTransform));
		try {
			MakeFoldout(parent.transform, "Camera settings");
			MakeFoldout(parent.transform, "Settings");
			var status = new GameObject("TextInput_Status", typeof(RectTransform));
			status.transform.SetParent(parent.transform, false);
			MakeFoldout(parent.transform, "Presets");
			MakeFoldout(parent.transform, "Before Generate");

			AddonFoldoutReorder.ApplyLabelOrder(parent.transform, new[] {
				"Presets", "Camera settings", "Before Generate", "Settings"
			});

			Assert.That(parent.transform.GetChild(0).name, Is.EqualTo("Foldout_Presets"));
			Assert.That(parent.transform.GetChild(1).name, Is.EqualTo("Foldout_Camera settings"));
			Assert.That(parent.transform.GetChild(2).name, Is.EqualTo("TextInput_Status"));
			Assert.That(parent.transform.GetChild(3).name, Is.EqualTo("Foldout_Before Generate"));
			Assert.That(parent.transform.GetChild(4).name, Is.EqualTo("Foldout_Settings"));
		} finally {
			Object.DestroyImmediate(parent);
		}
	}

	[Test]
	public void EndDrag_SuppressesClickOnlyWhenSiblingIndexChanged() {
		const string addonId = "FoldoutReorderTestAddon";
		var host = new GameObject("ReorderHost", typeof(RectTransform));
		PlayerPrefs.DeleteKey(AddonFoldoutReorder.PrefsKey(addonId));
		PlayerPrefs.DeleteKey(AddonFoldoutReorder.PrefsKey(addonId, host.transform));
		try {
			var settings = MakeFoldout(host.transform, "Settings");
			MakeFoldout(host.transform, "Presets");
			var header = settings.Find("FoldoutHeader_Settings");
			var reorder = header.gameObject.AddComponent<AddonFoldoutReorder>();
			reorder.foldoutRoot = settings;
			reorder.addonId = addonId;

			var esGo = new GameObject("EventSystem");
			esGo.transform.SetParent(host.transform, false);
			var es = esGo.AddComponent<EventSystem>();
			var drag = new PointerEventData(es) { delta = new Vector2(0f, -24f) };

			var mmb = new PointerEventData(es) { button = PointerEventData.InputButton.Middle };
			reorder.OnBeginDrag(mmb);
			Assert.That(host.transform.Find(AddonFoldoutReorder.PLACEHOLDER_NAME), Is.Null,
				"Middle-mouse must not start a foldout shuffle.");

			reorder.OnBeginDrag(drag);
			reorder.OnEndDrag(drag);
			Assert.That(reorder.ConsumedClickFromDrag(), Is.False,
				"A drag that never changes order must still toggle the foldout.");

			reorder.OnBeginDrag(drag);
			var gap = host.transform.Find(AddonFoldoutReorder.PLACEHOLDER_NAME);
			Assert.That(gap, Is.Not.Null, "Ribbon-style shuffle holds a placeholder gap while the header floats.");
			gap.SetSiblingIndex(1);
			reorder.OnEndDrag(drag);
			Assert.That(reorder.ConsumedClickFromDrag(), Is.True,
				"A completed shuffle must not also toggle the foldout.");
			Assert.That(PlayerPrefs.GetString(AddonFoldoutReorder.PrefsKey(addonId, host.transform), ""),
				Is.EqualTo("Presets|Settings"));
		} finally {
			PlayerPrefs.DeleteKey(AddonFoldoutReorder.PrefsKey(addonId));
			PlayerPrefs.DeleteKey(AddonFoldoutReorder.PrefsKey(addonId, host.transform));
			Object.DestroyImmediate(host);
		}
	}

	[Test]
	public void OnDrag_ScrollsBeforeSamplingPointer() {
		string src = System.IO.File.ReadAllText(System.IO.Path.Combine(
			UnityEngine.Application.dataPath, "_gm", "Features", "AddonSystem", "AddonFoldoutReorder.cs"));
		int dragAt = src.IndexOf("public void OnDrag(PointerEventData eventData)", System.StringComparison.Ordinal);
		Assert.That(dragAt, Is.GreaterThanOrEqualTo(0));
		int endAt = src.IndexOf("public void OnEndDrag(", dragAt, System.StringComparison.Ordinal);
		string body = src.Substring(dragAt, endAt - dragAt);
		int scrollAt = body.IndexOf("AutoScrollTowardPointer(eventData)", System.StringComparison.Ordinal);
		int sampleAt = body.IndexOf("ScreenPointToLocalPointInRectangle(", System.StringComparison.Ordinal);
		Assert.That(scrollAt, Is.GreaterThanOrEqualTo(0));
		Assert.That(sampleAt, Is.GreaterThan(scrollAt),
			"Auto-scroll moves the content the header lives in; sample the pointer after that move.");
	}

	[Test]
	public void RefreshUnder_StripsHandlerImmediately() {
		string src = System.IO.File.ReadAllText(System.IO.Path.Combine(
			UnityEngine.Application.dataPath, "_gm", "Features", "AddonSystem", "AddonFoldoutReorder.cs"));
		int at = src.IndexOf("public static void RefreshUnder(", System.StringComparison.Ordinal);
		Assert.That(at, Is.GreaterThanOrEqualTo(0));
		int endAt = src.IndexOf("public static void ApplySavedOrder(", at, System.StringComparison.Ordinal);
		string body = src.Substring(at, endAt - at);
		Assert.That(body, Does.Contain("DestroyImmediate(existing)"));
		Assert.That(body, Does.Not.Contain("Application.isPlaying"),
			"Deferred Destroy leaves IBeginDrag on the header until end of frame.");
	}

	[Test]
	public void ComputeViewportEdgeScroll_OnlyFiresInsideTheEdgeZone() {
		Assert.That(AddonFoldoutReorder.ComputeViewportEdgeScroll(0f, -100f, 100f, 28f), Is.EqualTo(0f));
		Assert.That(AddonFoldoutReorder.ComputeViewportEdgeScroll(100f, -100f, 100f, 28f), Is.EqualTo(1f).Within(0.01f));
		Assert.That(AddonFoldoutReorder.ComputeViewportEdgeScroll(-100f, -100f, 100f, 28f), Is.EqualTo(-1f).Within(0.01f));
		Assert.That(AddonFoldoutReorder.ComputeViewportEdgeScroll(80f, -100f, 100f, 28f), Is.GreaterThan(0f));
		Assert.That(AddonFoldoutReorder.ComputeViewportEdgeScroll(-80f, -100f, 100f, 28f), Is.LessThan(0f));
	}

	[Test]
	public void ClampLocalYToParent_DoesNotPinATallOpenSectionToTheViewportCenter() {
		var parentGo = new GameObject("ClipParent", typeof(RectTransform));
		var cellGo = new GameObject("TallFoldout", typeof(RectTransform));
		try {
			var parent = parentGo.GetComponent<RectTransform>();
			parent.sizeDelta = new Vector2(200f, 200f);
			var cell = cellGo.GetComponent<RectTransform>();
			cell.SetParent(parent, false);
			cell.sizeDelta = new Vector2(180f, 2000f);
			Assert.That(AddonFoldoutReorder.ClampLocalYToParent(parent, cell, 40f), Is.EqualTo(40f).Within(1f),
				"A 2000px open Camera settings must still let the header follow the pointer.");
			Assert.That(AddonFoldoutReorder.ClampLocalYToParent(parent, cell, 4000f), Is.LessThan(120f));
		} finally {
			Object.DestroyImmediate(parentGo);
			Object.DestroyImmediate(cellGo);
		}
	}

	[Test]
	public void ApplyFloatingFoldoutRect_PivotsAtTheHeader() {
		var parentGo = new GameObject("FloatParent", typeof(RectTransform));
		var cellGo = new GameObject("Foldout_Settings", typeof(RectTransform));
		try {
			var parent = parentGo.GetComponent<RectTransform>();
			parent.sizeDelta = new Vector2(240f, 400f);
			var cell = cellGo.GetComponent<RectTransform>();
			cell.SetParent(parent, false);
			cell.sizeDelta = new Vector2(240f, 300f);
			AddonFoldoutReorder.ApplyFloatingFoldoutRect(parent, cell);
			Assert.That(cell.pivot.y, Is.EqualTo(1f).Within(0.01f),
				"Floating pivot must be the header (top), not the center of the open body.");
		} finally {
			Object.DestroyImmediate(parentGo);
			Object.DestroyImmediate(cellGo);
		}
	}

	[Test]
	public void ComputeInsertSlot_UsesHeaderNotOpenBodyCenter() {
		var parent = new GameObject("HeaderSlotHost", typeof(RectTransform));
		try {
			var a = MakeFoldout(parent.transform, "A").GetComponent<RectTransform>();
			var b = MakeFoldout(parent.transform, "B").GetComponent<RectTransform>();
			a.sizeDelta = new Vector2(200f, 32f);
			a.localPosition = new Vector3(0f, 80f, 0f);
			b.sizeDelta = new Vector2(200f, 800f);
			b.localPosition = new Vector3(0f, -300f, 0f);
			var headerB = b.Find("FoldoutHeader_B") as RectTransform;
			headerB.sizeDelta = new Vector2(200f, 32f);
			headerB.anchorMin = headerB.anchorMax = new Vector2(0.5f, 1f);
			headerB.pivot = new Vector2(0.5f, 1f);
			headerB.anchoredPosition = Vector2.zero;
			var others = new List<RectTransform> { a, b };
			Assert.That(AddonFoldoutReorder.SortY(b), Is.GreaterThan(b.localPosition.y + 200f),
				"Sort Y must be the header at the top of B, not the body center at localPosition.");
			// Pointer below both headers (y=50) but still above B's body center (y=-300):
			// header-based insert is already slot 2; a center-based insert would still be 1.
			Assert.That(AddonFoldoutReorder.ComputeInsertSlot(others, 50f), Is.EqualTo(2));
		} finally {
			Object.DestroyImmediate(parent);
		}
	}

	[Test]
	public void ComputeInsertSlot_UsesCentersAboveThePointer() {
		var parent = new GameObject("InsertHost", typeof(RectTransform));
		try {
			var a = MakeFoldout(parent.transform, "A").GetComponent<RectTransform>();
			var b = MakeFoldout(parent.transform, "B").GetComponent<RectTransform>();
			var c = MakeFoldout(parent.transform, "C").GetComponent<RectTransform>();
			a.localPosition = new Vector3(0f, 100f, 0f);
			b.localPosition = new Vector3(0f, 0f, 0f);
			c.localPosition = new Vector3(0f, -100f, 0f);
			var others = new List<RectTransform> { a, b, c };
			Assert.That(AddonFoldoutReorder.ComputeInsertSlot(others, 150f), Is.EqualTo(0));
			Assert.That(AddonFoldoutReorder.ComputeInsertSlot(others, 50f), Is.EqualTo(1));
			Assert.That(AddonFoldoutReorder.ComputeInsertSlot(others, -50f), Is.EqualTo(2));
			Assert.That(AddonFoldoutReorder.ComputeInsertSlot(others, -150f), Is.EqualTo(3));
			var gap = new GameObject(AddonFoldoutReorder.PLACEHOLDER_NAME, typeof(RectTransform));
			gap.transform.SetParent(parent.transform, false);
			Assert.That(AddonFoldoutReorder.MovePlaceholderToSlot(gap.transform, others, 0), Is.True);
			Assert.That(gap.transform.GetSiblingIndex(), Is.EqualTo(0));
			Assert.That(AddonFoldoutReorder.MovePlaceholderToSlot(gap.transform, others, 3), Is.True);
			Assert.That(gap.transform.GetSiblingIndex(), Is.GreaterThan(c.GetSiblingIndex()));
		} finally {
			Object.DestroyImmediate(parent);
		}
	}

	[Test]
	public void AddFoldout_WiresReorderHandleAndComponent() {
		var host = new GameObject("FoldoutWireHost");
		try {
			var mgr = host.AddComponent<AddonUI_MGR>();
			var field = typeof(AddonUI_MGR).GetField("_addonUIElements",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			var dict = (System.Collections.IDictionary)field.GetValue(mgr);
			const string addonId = "FoldoutWireAddon";
			dict[addonId] = new List<GameObject>();

			var panel = new GameObject("AddonPanel_Wire", typeof(RectTransform));
			panel.transform.SetParent(host.transform, false);
			((List<GameObject>)dict[addonId]).Add(panel);
			string panelId = panel.GetInstanceID().ToString();

			string cameraContentId = mgr.AddFoldout(addonId, panelId, "Camera settings", startOpen: true);
			mgr.AddFoldout(addonId, cameraContentId, "Presets", startOpen: true);

			var settings = FindNamed(panel.transform, "Foldout_Camera settings");
			Assert.That(settings, Is.Not.Null);
			var header = settings.Find("FoldoutHeader_Camera settings");
			Assert.That(header, Is.Not.Null);
			Assert.That(header.Find("ReorderHandle"), Is.Null,
				"No side grip — drag the header the same way as a CommandRibbon tab.");
			Assert.That(header.GetComponent<AddonFoldoutReorder>(), Is.Null,
				"Reorder is off until the Add-on Manager host pref is on (no IBeginDrag on locked headers).");
			Assert.That(header.GetComponent<Button>().onClick.GetPersistentEventCount() >= 0);
			var presets = FindNamed(settings, "Foldout_Presets");
			Assert.That(presets, Is.Not.Null, "Presets must nest under Camera settings, not the panel root.");
			Assert.That(presets.parent.name, Does.StartWith("FoldoutContent_Camera settings"));
			Assert.That(presets.parent.parent, Is.EqualTo(settings));
			var presetHeader = presets.Find("FoldoutHeader_Presets");
			Assert.That(presetHeader, Is.Not.Null);
			Assert.That(presetHeader.Find("ReorderHandle"), Is.Null,
				"Nested Presets must stay under Camera settings — no shuffle grip to drag it out.");
			Assert.That(presetHeader.GetComponent<AddonFoldoutReorder>(), Is.Null);

			var owned = (List<GameObject>)dict[addonId];
			AddonFoldoutReorder.RefreshUnder(addonId, owned, enabled: true);
			var reorder = header.GetComponent<AddonFoldoutReorder>();
			Assert.That(reorder, Is.Not.Null);
			Assert.That(reorder.foldoutRoot, Is.EqualTo(settings));
			Assert.That(presetHeader.GetComponent<AddonFoldoutReorder>(), Is.Null,
				"Nested Presets must never receive a drag handler.");
			AddonFoldoutReorder.RefreshUnder(addonId, owned, enabled: false);
			Assert.That(header.GetComponent<AddonFoldoutReorder>(), Is.Null,
				"Turning the host pref off must strip the drag handler immediately (not deferred Destroy).");
		} finally {
			Object.DestroyImmediate(host);
		}
	}

	[Test]
	public void GrowNotes_PullGripDisablesParentScrollWhileDragging() {
		var host = new GameObject("GrowScrollHost");
		try {
			var canvas = host.AddComponent<Canvas>();
			var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
			scrollGo.transform.SetParent(host.transform, false);
			var scroll = scrollGo.GetComponent<ScrollRect>();
			scroll.enabled = true;
			var content = new GameObject("Content", typeof(RectTransform));
			content.transform.SetParent(scrollGo.transform, false);
			scroll.content = content.GetComponent<RectTransform>();

			var mgr = host.AddComponent<AddonUI_MGR>();
			var field = typeof(AddonUI_MGR).GetField("_addonUIElements",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			var dict = (System.Collections.IDictionary)field.GetValue(mgr);
			const string addonId = "GrowScrollAddon";
			dict[addonId] = new List<GameObject>();
			((List<GameObject>)dict[addonId]).Add(content);
			string panelId = content.GetInstanceID().ToString();

			mgr.AddTextInput(addonId, panelId, "Notes",
				"- one\n- two\n- three",
				readOnly: true, grow: true);

			var row = FindNamed(content.transform, "TextInput_Notes");
			Assert.That(row, Is.Not.Null);
			var grip = row.Find("ResizeGrip");
			Assert.That(grip, Is.Not.Null);
			Assert.That(grip.Find("PullBar"), Is.Not.Null, "Notes need a visible pull-down bar.");
			var sizer = grip.GetComponent<AddonGrowTextField>();
			Assert.That(sizer.gripHeight, Is.GreaterThanOrEqualTo(20f));
			Assert.That(sizer.maxFieldHeight, Is.EqualTo(1400f));
			Assert.That(sizer.startCompact, Is.True, "Before Generate notes must start short so the pull bar is on screen.");
			var notesLe = row.Find("InputField").GetComponent<LayoutElement>();
			sizer.Refit();
			Assert.That(notesLe.preferredHeight, Is.EqualTo(sizer.minFieldHeight).Within(0.5f),
				"Compact notes stay at the floor until the user pulls the bar.");

			var fieldLe = row.Find("InputField").GetComponent<LayoutElement>();
			fieldLe.preferredHeight = 120f;
			var esGo = new GameObject("EventSystem");
			esGo.transform.SetParent(host.transform, false);
			var es = esGo.AddComponent<EventSystem>();
			var drag = new PointerEventData(es) { delta = new Vector2(0f, -80f) };
			var mmb = new PointerEventData(es) {
				button = PointerEventData.InputButton.Middle,
				delta = new Vector2(0f, -80f)
			};
			sizer.OnBeginDrag(mmb);
			Assert.That(scroll.enabled, Is.True, "Middle-mouse must not grab the notes pull bar.");
			sizer.OnBeginDrag(drag);
			Assert.That(scroll.enabled, Is.False, "Panel scroll must not steal the notes pull-down.");
			sizer.OnDrag(drag);
			Assert.That(fieldLe.preferredHeight, Is.GreaterThan(120f));
			sizer.OnEndDrag(drag);
			Assert.That(scroll.enabled, Is.True);

			sizer.OnBeginDrag(drag);
			Assert.That(scroll.enabled, Is.False);
			sizer.OnPointerUp(drag);
			Assert.That(scroll.enabled, Is.True,
				"Pointer up without EndDrag must still release the panel scroll.");
			sizer.OnBeginDrag(drag);
			Assert.That(scroll.enabled, Is.False);
			var onDisable = typeof(AddonGrowTextField).GetMethod("OnDisable",
				System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
			Assert.That(onDisable, Is.Not.Null);
			onDisable.Invoke(sizer, null);
			Assert.That(scroll.enabled, Is.True,
				"Disabling the grip mid-drag must not leave the panel unable to scroll.");
			Assert.That(canvas != null);
		} finally {
			PlayerPrefs.DeleteKey("spz.addon.growHeight.GrowScrollAddon.Notes");
			Object.DestroyImmediate(host);
		}
	}

	static Transform MakeFoldout(Transform parent, string label) {
		var root = new GameObject(AddonFoldoutReorder.FoldoutNamePrefix + label, typeof(RectTransform));
		root.transform.SetParent(parent, false);
		var header = new GameObject("FoldoutHeader_" + label, typeof(RectTransform));
		header.transform.SetParent(root.transform, false);
		return root.transform;
	}

	static Transform FindNamed(Transform root, string name) {
		if (root.name == name) return root;
		for (int i = 0; i < root.childCount; i++) {
			var hit = FindNamed(root.GetChild(i), name);
			if (hit != null) return hit;
		}
		return null;
	}
}
