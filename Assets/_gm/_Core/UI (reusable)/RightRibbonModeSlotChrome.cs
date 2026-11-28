using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace spz {

	/// <summary>
	/// Inner-right workflow slot (RIGHT RIBBON canvas) is shared by SD paint and Gen3D tools.
	/// The authored slot <c>bg</c> plus stretch-fill Gen3D hover chrome otherwise leave the
	/// full SD column behind the compact 3D tool stack.
	/// </summary>
	public static class RightRibbonModeSlotChrome {

		const float MinHugHeight = 1f;
		const float SlotFillEpsilon = 2f;
		const float VisualPadPx = 4f;
		static readonly List<Graphic> GraphicScratch = new List<Graphic>(64);
		static readonly Vector3[] CornerScratch = new Vector3[4];

		public struct AuthoredRect {
			public Vector2 anchorMin;
			public Vector2 anchorMax;
			public Vector2 pivot;
			public Vector2 anchoredPosition;
			public Vector2 sizeDelta;
			public Vector2 offsetMin;
			public Vector2 offsetMax;

			public static AuthoredRect StretchFallback() {
				return new AuthoredRect {
					anchorMin = Vector2.zero,
					anchorMax = Vector2.one,
					pivot = new Vector2(0.5f, 0.5f),
					anchoredPosition = Vector2.zero,
					sizeDelta = Vector2.zero,
					offsetMin = Vector2.zero,
					offsetMax = Vector2.zero,
				};
			}

			public static AuthoredRect Capture(RectTransform rt) {
				return new AuthoredRect {
					anchorMin = rt.anchorMin,
					anchorMax = rt.anchorMax,
					pivot = rt.pivot,
					anchoredPosition = rt.anchoredPosition,
					sizeDelta = rt.sizeDelta,
					offsetMin = rt.offsetMin,
					offsetMax = rt.offsetMax,
				};
			}

			public void Restore(RectTransform rt) {
				rt.anchorMin = anchorMin;
				rt.anchorMax = anchorMax;
				rt.pivot = pivot;
				// Stretch slot: offsets are authoritative. sizeDelta after a hug would
				// shrink the restored column (hug height as vertical inset).
				rt.offsetMin = offsetMin;
				rt.offsetMax = offsetMax;
			}
		}

		public static bool LooksLikeStretchSlot(RectTransform rt) {
			if (rt == null) return false;
			return rt.anchorMin.y <= 0.01f && rt.anchorMax.y >= 0.99f;
		}

		/// <summary>
		/// Snapshot stretch-slot geometry before <see cref="UiCanvasGroupModeStrip.Tick"/>
		/// deactivates the Gen3D canvas group. Never snapshot an already-hugged top strip
		/// (script recompile / domain-reload-off would otherwise freeze hug as authored).
		/// </summary>
		public static void CaptureAuthoredIfNeeded(
			RectTransform strip,
			ref AuthoredRect authored,
			ref bool captured) {
			if (strip == null || captured)
				return;
			if (!LooksLikeStretchSlot(strip))
				return;
			authored = AuthoredRect.Capture(strip);
			captured = true;
		}

		/// <param name="showGen3dStrip">True when DimensionMode is gen-3D (this strip owns the slot).</param>
		public static void TickSharedSlotBackground(GameObject sharedBg, bool showGen3dStrip) {
			if (sharedBg == null) return;
			bool show = !showGen3dStrip;
			if (sharedBg.activeSelf != show)
				sharedBg.SetActive(show);
		}

		/// <summary>
		/// Pin the Gen3D tools strip to the top of the right ribbon and size it to its
		/// vertical layout — do not stretch an empty SD-height plate behind the tools.
		/// </summary>
		public static void HugStripToTopContent(
			RectTransform strip,
			bool hug,
			ref AuthoredRect authored,
			ref bool captured) {
			if (strip == null) return;
			CaptureAuthoredIfNeeded(strip, ref authored, ref captured);
			if (!hug) {
				if (captured && !LooksLikeStretchSlot(strip))
					authored.Restore(strip);
				// Restore stretch first — while hugged, inner `bg` is not full-bleed vs the slot
				// so a plate hidden on hug-fail would never be found/re-enabled.
				SetInnerFullBleedPlates(strip, visible: true);
				return;
			}

			// 3D tools already have cell faces. The hover-zone `bg` is the leftover SD column.
			SetInnerFullBleedPlates(strip, visible: false);

			// Pin once from slot-sized geometry. Re-hugging after pin measures percentage-
			// anchored children against a shrinking parent and loops (rolling layout).
			if (!LooksLikeStretchSlot(strip))
				return;

			AuthoredRect basis = captured ? authored : AuthoredRect.StretchFallback();
			float h = PreferredContentHeight(strip);
			if (h < MinHugHeight)
				return;

			strip.anchorMin = new Vector2(basis.anchorMin.x, 1f);
			strip.anchorMax = new Vector2(basis.anchorMax.x, 1f);
			strip.pivot = new Vector2(basis.pivot.x, 1f);
			strip.anchoredPosition = new Vector2(basis.anchoredPosition.x, 0f);
			strip.sizeDelta = new Vector2(basis.sizeDelta.x, h);
		}

		public static float PreferredContentHeight(RectTransform strip) {
			if (strip == null) return 0f;
			float slotH = SlotHeight(strip);
			// Tool graphics first — stretch sections report near-slot preferred height.
			float visual = VisualContentHeight(strip, slotH);
			if (visual >= MinHugHeight)
				return visual;
			var vlg = FindSlotVerticalGroup(strip);
			if (vlg == null)
				return 0f;
			float intrinsic = SumNonIgnoredChildPreferred(vlg);
			float compact = CompactHeight(intrinsic, slotH);
			if (compact >= MinHugHeight)
				return compact;

			var vlgRt = vlg.transform as RectTransform;
			// Rebuild only before the first hug. After the strip is pinned, a per-frame
			// rebuild restomps Nomad stacked-cell layout.
			if (vlgRt != null && LooksLikeStretchSlot(strip))
				LayoutRebuilder.ForceRebuildLayoutImmediate(vlgRt);
			float laidOut = SumNonIgnoredChildRectHeight(vlg, slotH);
			float fromRects = CompactHeight(laidOut, slotH);
			if (fromRects >= MinHugHeight)
				return fromRects;
			return VisualContentHeight(strip, slotH);
		}

		static VerticalLayoutGroup FindSlotVerticalGroup(RectTransform strip) {
			if (strip == null) return null;
			var self = strip.GetComponent<VerticalLayoutGroup>();
			if (self != null) return self;
			for (int i = 0; i < strip.childCount; i++) {
				var vlg = strip.GetChild(i).GetComponent<VerticalLayoutGroup>();
				if (vlg != null) return vlg;
			}
			return strip.GetComponentInChildren<VerticalLayoutGroup>(true);
		}

		static float CompactHeight(float candidate, float slotH) {
			if (candidate < MinHugHeight)
				return 0f;
			if (slotH >= MinHugHeight && candidate >= slotH - SlotFillEpsilon)
				return 0f;
			return candidate;
		}

		static float SlotHeight(RectTransform strip) {
			var slot = strip != null ? strip.parent as RectTransform : null;
			return slot != null ? slot.rect.height : 0f;
		}

		public static float SumNonIgnoredChildPreferred(VerticalLayoutGroup vlg) {
			if (vlg == null) return 0f;
			float sum = vlg.padding.top + vlg.padding.bottom;
			int counted = 0;
			var t = vlg.transform;
			for (int i = 0; i < t.childCount; i++) {
				var child = t.GetChild(i) as RectTransform;
				if (!IsLayoutParticipant(child))
					continue;
				float childH = IntrinsicChildHeight(child);
				if (childH < MinHugHeight)
					continue;
				if (counted > 0)
					sum += vlg.spacing;
				sum += childH;
				counted++;
			}
			return counted > 0 ? sum : 0f;
		}

		static float SumNonIgnoredChildRectHeight(VerticalLayoutGroup vlg, float slotH) {
			if (vlg == null) return 0f;
			float sum = vlg.padding.top + vlg.padding.bottom;
			int counted = 0;
			var t = vlg.transform;
			for (int i = 0; i < t.childCount; i++) {
				var child = t.GetChild(i) as RectTransform;
				if (!IsLayoutParticipant(child))
					continue;
				float childH = child.rect.height;
				if (childH < MinHugHeight)
					continue;
				if (slotH >= MinHugHeight && childH >= slotH - SlotFillEpsilon)
					continue;
				if (counted > 0)
					sum += vlg.spacing;
				sum += childH;
				counted++;
			}
			return counted > 0 ? sum : 0f;
		}

		static bool IsLayoutParticipant(RectTransform child) {
			if (child == null || !child.gameObject.activeInHierarchy)
				return false;
			var ignorer = child.GetComponent<ILayoutIgnorer>();
			return ignorer == null || !ignorer.ignoreLayout;
		}

		static float IntrinsicChildHeight(RectTransform child) {
			float min = LayoutUtility.GetMinHeight(child);
			float pref = LayoutUtility.GetPreferredHeight(child);
			var le = child.GetComponent<LayoutElement>();
			if (le != null && !le.ignoreLayout) {
				if (le.minHeight > 0f)
					min = Mathf.Max(min, le.minHeight);
				if (le.preferredHeight > 0f)
					pref = Mathf.Max(pref, le.preferredHeight);
			}
			float nested = 0f;
			var nestedVlg = child.GetComponent<VerticalLayoutGroup>();
			if (nestedVlg != null)
				nested = SumNonIgnoredChildPreferred(nestedVlg);
			float h = Mathf.Max(min, pref, nested);
			float parentH = child.parent is RectTransform p ? p.rect.height : 0f;
			if (parentH >= MinHugHeight && h >= parentH - SlotFillEpsilon)
				return nested >= MinHugHeight && nested < parentH - SlotFillEpsilon ? nested : 0f;
			return h;
		}

		/// <summary>
		/// Union of painted tool graphics in strip-local space. Skips stretch-fill plates
		/// (the hover-zone <c>bg</c>) so empty SD-height chrome is not counted as content.
		/// </summary>
		public static float VisualContentHeight(RectTransform strip, float slotH) {
			if (strip == null) return 0f;
			GraphicScratch.Clear();
			strip.GetComponentsInChildren(false, GraphicScratch);
			float minY = float.PositiveInfinity;
			float maxY = float.NegativeInfinity;
			bool any = false;
			for (int i = 0; i < GraphicScratch.Count; i++) {
				var g = GraphicScratch[i];
				if (g == null || !g.enabled)
					continue;
				var rt = g.rectTransform;
				if (rt == null || rt == strip)
					continue;
				if (IsFullBleedPlate(rt, strip, slotH))
					continue;
				rt.GetWorldCorners(CornerScratch);
				for (int c = 0; c < 4; c++) {
					Vector3 local = strip.InverseTransformPoint(CornerScratch[c]);
					minY = Mathf.Min(minY, local.y);
					maxY = Mathf.Max(maxY, local.y);
				}
				any = true;
			}
			GraphicScratch.Clear();
			if (!any)
				return 0f;
			return CompactHeight(maxY - minY + VisualPadPx, slotH);
		}

		/// <summary>
		/// Stretch-fill chrome of the slot / hover zone — not a tool face that merely
		/// stretch-fills its own compact cell (Nomad stacked cells).
		/// </summary>
		public static bool IsFullBleedPlate(RectTransform rt, RectTransform strip, float slotH) {
			if (rt == null || strip == null)
				return false;
			if (rt == strip)
				return true;
			if (slotH >= MinHugHeight && rt.rect.height >= slotH - SlotFillEpsilon)
				return true;
			if (!LooksLikeStretchSlot(rt))
				return false;
			var parent = rt.parent as RectTransform;
			if (parent == null)
				return false;
			if (parent == strip)
				return true;
			return slotH >= MinHugHeight && parent.rect.height >= slotH - SlotFillEpsilon;
		}

		/// <summary>
		/// Hover-zone <c>bg</c> (ignore-layout stretch Image). Hidden when hug cannot
		/// shrink the strip so an empty SD column does not remain behind the tools.
		/// </summary>
		public static void SetInnerFullBleedPlates(RectTransform strip, bool visible) {
			if (strip == null) return;
			float slotH = SlotHeight(strip);
			var vlg = FindSlotVerticalGroup(strip);
			Transform root = vlg != null ? vlg.transform : strip;
			for (int i = 0; i < root.childCount; i++) {
				var child = root.GetChild(i) as RectTransform;
				if (child == null)
					continue;
				var ignorer = child.GetComponent<ILayoutIgnorer>();
				bool namedBg = child.name == "bg";
				bool ignoreLayout = ignorer != null && ignorer.ignoreLayout;
				if (!namedBg && !ignoreLayout)
					continue;
				if (!namedBg && !IsFullBleedPlate(child, strip, slotH))
					continue;
				if (child.gameObject.activeSelf != visible)
					child.gameObject.SetActive(visible);
			}
		}

		public static GameObject FindSharedSlotBackground(Transform ribbonScript) {
			if (ribbonScript == null || ribbonScript.parent == null)
				return null;
			var bg = ribbonScript.parent.Find("bg");
			return bg != null ? bg.gameObject : null;
		}
	}
}
