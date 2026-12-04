using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace spz {

	/// <summary>
	/// Drag a foldout header to shuffle it among sibling foldouts, same gesture as
	/// <see cref="RibbonTabDragReorder_UI"/> on the CommandRibbon (float + placeholder gap,
	/// no side grip). Order is stored in PlayerPrefs per add-on so the next register restores it.
	/// </summary>
	public sealed class AddonFoldoutReorder : MonoBehaviour,
		IBeginDragHandler, IDragHandler, IEndDragHandler, IInitializePotentialDragHandler,
		IPointerUpHandler, ICancelHandler {

		public const string PrefsKeyPrefix = "spz.addon.foldoutOrder.";
		public const string FoldoutNamePrefix = "Foldout_";
		public const string HeaderNamePrefix = "FoldoutHeader_";
		public const string ContentNamePrefix = "FoldoutContent_";
		public const string PLACEHOLDER_NAME = "FoldoutDragSlotPlaceholder";
		const float kSlotSwapMarginPx = 10f;

		static int _activeDragCount;

		public static bool IsDraggingAnyFoldout => _activeDragCount > 0;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		static void ResetDragStatics() {
			_activeDragCount = 0;
		}

		public Transform foldoutRoot;
		public Button headerButton;
		public string addonId;
		public string foldoutLabel;

		ScrollRect _parentScroll;
		bool _scrollWasEnabled = true;
		bool _dragging;
		bool _suppressClick;
		int _startSibling;
		int _homeSiblingIndex;
		int _lastSlot;
		float _lastSwapLocalY;
		float _dragOffsetY;
		float _homeLocalX;
		bool _ignoreLayoutWas;
		bool _hadLayoutElement;
		bool _floatRectCaptured;
		bool _fitterWasEnabled;
		LayoutElement _layout;
		ContentSizeFitter _fitter;
		RectTransform _rootRt;
		GameObject _placeholder;
		Vector2 _savedAnchorMin;
		Vector2 _savedAnchorMax;
		Vector2 _savedPivot;
		Vector2 _savedSizeDelta;
		readonly List<RectTransform> _foldoutsBuffer = new List<RectTransform>();

		public bool ConsumedClickFromDrag() {
			if (!_suppressClick) return false;
			_suppressClick = false;
			return true;
		}

		public static string PrefsKey(string addonId) => PrefsKeyPrefix + (addonId ?? "");

		public static string PrefsKey(string addonId, Transform parent) {
			string parentName = parent != null ? parent.name : "";
			if (string.IsNullOrEmpty(parentName) || IsPanelScrollContentName(parentName))
				return PrefsKey(addonId);
			return PrefsKeyPrefix + (addonId ?? "") + "." + parentName;
		}

		static bool IsPanelScrollContentName(string name) =>
			name == "AddonScrollContent" || name == "Content";

		public static bool IsFoldoutRoot(Transform t) {
			if (t == null) return false;
			string n = t.name;
			if (!n.StartsWith(FoldoutNamePrefix, System.StringComparison.Ordinal)) return false;
			if (n.StartsWith(HeaderNamePrefix, System.StringComparison.Ordinal)) return false;
			if (n.StartsWith(ContentNamePrefix, System.StringComparison.Ordinal)) return false;
			return true;
		}

		public static string LabelOf(Transform foldoutRoot) {
			if (foldoutRoot == null) return "";
			string n = foldoutRoot.name;
			return n.StartsWith(FoldoutNamePrefix, System.StringComparison.Ordinal)
				? n.Substring(FoldoutNamePrefix.Length)
				: n;
		}

		public static Transform HeaderOf(Transform foldoutRoot) {
			if (foldoutRoot == null) return null;
			for (int i = 0; i < foldoutRoot.childCount; i++) {
				var c = foldoutRoot.GetChild(i);
				if (c != null && c.name.StartsWith(HeaderNamePrefix, System.StringComparison.Ordinal))
					return c;
			}
			return null;
		}

		/// <summary>
		/// Add or strip header drag handlers to match the Add-on Manager host pref.
		/// Leave <see cref="IBeginDragHandler"/> off when locked so header clicks still expand.
		/// </summary>
		public static void RefreshUnder(string addonId, IList<GameObject> elements, bool enabled) {
			if (string.IsNullOrEmpty(addonId) || elements == null)
				return;
			var seen = new HashSet<int>();
			for (int i = 0; i < elements.Count; i++) {
				var go = elements[i];
				if (go == null)
					continue;
				var nodes = go.GetComponentsInChildren<Transform>(true);
				for (int n = 0; n < nodes.Length; n++) {
					var root = nodes[n];
					if (root == null || !IsFoldoutRoot(root) || !seen.Add(root.GetInstanceID()))
						continue;
					var header = HeaderOf(root);
					if (header == null)
						continue;
					bool nested = root.parent != null
						&& root.parent.name.StartsWith(ContentNamePrefix, System.StringComparison.Ordinal);
					var existing = header.GetComponent<AddonFoldoutReorder>();
					if (nested || !enabled) {
						if (existing != null)
							UnityEngine.Object.DestroyImmediate(existing);
						continue;
					}
					if (existing == null)
						existing = header.gameObject.AddComponent<AddonFoldoutReorder>();
					existing.foldoutRoot = root;
					existing.headerButton = header.GetComponent<Button>();
					existing.addonId = addonId;
					existing.foldoutLabel = LabelOf(root);
				}
			}
		}

		public static void ApplySavedOrder(Transform parent, string addonId) {
			if (parent == null || string.IsNullOrEmpty(addonId)) return;
			string raw = PlayerPrefs.GetString(PrefsKey(addonId, parent), "");
			if (string.IsNullOrEmpty(raw) && IsPanelScrollContentName(parent.name))
				raw = PlayerPrefs.GetString(PrefsKey(addonId), "");
			if (string.IsNullOrEmpty(raw)) return;
			ApplyLabelOrder(parent, raw.Split('|'));
		}

		public static void SaveOrder(Transform parent, string addonId) {
			if (parent == null || string.IsNullOrEmpty(addonId)) return;
			var labels = new List<string>();
			for (int i = 0; i < parent.childCount; i++) {
				var c = parent.GetChild(i);
				if (IsFoldoutRoot(c))
					labels.Add(LabelOf(c));
			}
			if (labels.Count == 0) return;
			PlayerPrefs.SetString(PrefsKey(addonId, parent), string.Join("|", labels));
			PlayerPrefs.Save();
		}

		public static void ApplyLabelOrder(Transform parent, IList<string> labels) {
			if (parent == null || labels == null || labels.Count == 0) return;
			var foldouts = new List<Transform>();
			for (int i = 0; i < parent.childCount; i++) {
				var c = parent.GetChild(i);
				if (IsFoldoutRoot(c))
					foldouts.Add(c);
			}
			if (foldouts.Count < 2) return;

			var remaining = new Dictionary<string, Transform>(foldouts.Count);
			foreach (var f in foldouts) {
				string lab = LabelOf(f);
				if (!remaining.ContainsKey(lab))
					remaining[lab] = f;
			}
			var ordered = new List<Transform>(foldouts.Count);
			for (int i = 0; i < labels.Count; i++) {
				string lab = labels[i];
				if (string.IsNullOrEmpty(lab)) continue;
				if (remaining.TryGetValue(lab, out var t)) {
					ordered.Add(t);
					remaining.Remove(lab);
				}
			}
			foreach (var f in foldouts) {
				if (remaining.ContainsKey(LabelOf(f)))
					ordered.Add(f);
			}
			if (ordered.Count != foldouts.Count) return;

			var desired = new List<Transform>(parent.childCount);
			int fi = 0;
			for (int i = 0; i < parent.childCount; i++) {
				var c = parent.GetChild(i);
				desired.Add(IsFoldoutRoot(c) ? ordered[fi++] : c);
			}
			for (int i = 0; i < desired.Count; i++)
				desired[i].SetSiblingIndex(i);
		}

		public static void CollectFoldoutRects(Transform parent, List<RectTransform> dest, Transform exclude = null) {
			if (dest == null) return;
			dest.Clear();
			if (parent == null) return;
			for (int i = 0; i < parent.childCount; i++) {
				var c = parent.GetChild(i);
				if (c == null || c.name == PLACEHOLDER_NAME) continue;
				if (exclude != null && c == exclude) continue;
				if (!IsFoldoutRoot(c)) continue;
				var rt = c as RectTransform;
				if (rt != null)
					dest.Add(rt);
			}
		}

		/// <summary>
		/// Parent-local Y of the foldout's header (the tab), not the center of an open body.
		/// </summary>
		public static float SortY(RectTransform foldout) {
			if (foldout == null) return 0f;
			var header = HeaderOf(foldout) as RectTransform;
			var rt = header != null ? header : foldout;
			var parent = foldout.parent;
			if (parent == null) return foldout.localPosition.y;
			Vector3 world = rt.TransformPoint(rt.rect.center);
			return parent.InverseTransformPoint(world).y;
		}

		/// <summary>
		/// Insert slot for a foldout that is floating (not in the layout). Vertical lists grow downward
		/// (first sibling has the larger local Y). Uses header Y so a tall open section is passed when
		/// the pointer passes its tab, not its body midpoint. Result is 0..otherCount.
		/// </summary>
		public static int ComputeInsertSlot(IList<RectTransform> otherFoldouts, float pointerLocalY) {
			if (otherFoldouts == null) return 0;
			int slot = 0;
			for (int i = 0; i < otherFoldouts.Count; i++) {
				RectTransform cell = otherFoldouts[i];
				if (cell == null) continue;
				if (SortY(cell) >= pointerLocalY)
					slot++;
			}
			return slot;
		}

		public static bool MovePlaceholderToSlot(Transform placeholder, IList<RectTransform> otherFoldouts, int targetSlot) {
			if (placeholder == null || otherFoldouts == null) return false;
			int n = otherFoldouts.Count;
			if (targetSlot < 0 || (n == 0 && targetSlot != 0)) return false;
			if (n == 0) return false;
			int before = placeholder.GetSiblingIndex();
			if (targetSlot >= n)
				InsertAfter(placeholder, otherFoldouts[n - 1]);
			else
				InsertBefore(placeholder, otherFoldouts[targetSlot]);
			return placeholder.GetSiblingIndex() != before;
		}

		static void InsertBefore(Transform moving, Transform target) {
			if (moving == null || target == null || moving.parent != target.parent) return;
			int i = target.GetSiblingIndex();
			int cur = moving.GetSiblingIndex();
			if (cur < i) i--;
			if (cur != i)
				moving.SetSiblingIndex(i);
		}

		static void InsertAfter(Transform moving, Transform target) {
			if (moving == null || target == null || moving.parent != target.parent) return;
			int i = target.GetSiblingIndex();
			int cur = moving.GetSiblingIndex();
			int want = cur < i ? i : i + 1;
			if (cur != want)
				moving.SetSiblingIndex(want);
		}

		/// <summary>
		/// Keeps the foldout's top (header) inside the visible panel. Do not use the open
		/// section's full height — that pins a tall Camera settings block to the viewport center
		/// and the header cannot follow the pointer.
		/// </summary>
		public static float ClampLocalYToParent(RectTransform parent, RectTransform cell, float localY) {
			if (parent == null) return localY;
			GetParentLocalYClipRange(parent, out float bottom, out float top);
			const float pad = 8f;
			float min = bottom + pad;
			float max = top - pad;
			if (max < min) return (min + max) * 0.5f;
			return Mathf.Clamp(localY, min, max);
		}

		/// <summary>
		/// Viewport-local Y → signed scroll (positive = toward content top). Zero outside the edge zone.
		/// </summary>
		public static float ComputeViewportEdgeScroll(float localY, float yMin, float yMax, float zone) {
			if (zone < 1f || yMax <= yMin) return 0f;
			if (localY > yMax - zone)
				return Mathf.Clamp01((localY - (yMax - zone)) / zone);
			if (localY < yMin + zone)
				return -Mathf.Clamp01(((yMin + zone) - localY) / zone);
			return 0f;
		}

		public static void GetParentLocalYClipRange(RectTransform parent, out float bottom, out float top) {
			bottom = 0f;
			top = 0f;
			if (parent == null) return;
			RectTransform clip = parent;
			var scroll = parent.GetComponentInParent<ScrollRect>();
			if (scroll != null && scroll.viewport != null)
				clip = scroll.viewport;
			if (ReferenceEquals(clip, parent)) {
				bottom = parent.rect.yMin;
				top = parent.rect.yMax;
				return;
			}
			Vector3[] corners = new Vector3[4];
			clip.GetWorldCorners(corners);
			float y0 = parent.InverseTransformPoint(corners[0]).y;
			float y1 = parent.InverseTransformPoint(corners[2]).y;
			bottom = Mathf.Min(y0, y1);
			top = Mathf.Max(y0, y1);
		}

		public static void ApplyFloatingFoldoutRect(RectTransform parent, RectTransform cell) {
			if (parent == null || cell == null) return;
			float w = Mathf.Max(1f, Mathf.Abs(cell.rect.width));
			float h = Mathf.Max(1f, Mathf.Abs(cell.rect.height));
			// Pivot at the top so localPosition is the header, not the center of an open section.
			Vector3 worldTop = cell.TransformPoint(new Vector3(cell.rect.center.x, cell.rect.yMax, 0f));
			Vector3 localTop = parent.InverseTransformPoint(worldTop);
			cell.anchorMin = cell.anchorMax = new Vector2(0.5f, 0.5f);
			cell.pivot = new Vector2(0.5f, 1f);
			cell.sizeDelta = new Vector2(w, h);
			cell.localPosition = new Vector3(localTop.x, localTop.y, cell.localPosition.z);
		}

		public void OnInitializePotentialDrag(PointerEventData eventData) {
			if (eventData != null)
				eventData.useDragThreshold = true;
		}

		public void OnBeginDrag(PointerEventData eventData) {
			if (_dragging) return;
			if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
				return;
			if (foldoutRoot == null) return;
			var parent = foldoutRoot.parent as RectTransform;
			_rootRt = foldoutRoot as RectTransform;
			if (parent == null || _rootRt == null) return;
			Vector2 local = Vector2.zero;
			bool haveLocal = eventData != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
				parent, eventData.position, eventData.pressEventCamera, out local);

			_dragging = true;
			_activeDragCount++;
			_suppressClick = false;
			_startSibling = foldoutRoot.GetSiblingIndex();
			_homeSiblingIndex = _startSibling;
			_lastSlot = HomeSlot();
			HoldScroll();

			_layout = foldoutRoot.GetComponent<LayoutElement>();
			_hadLayoutElement = _layout != null;
			if (_layout == null)
				_layout = foldoutRoot.gameObject.AddComponent<LayoutElement>();
			_ignoreLayoutWas = _layout.ignoreLayout;
			_fitter = foldoutRoot.GetComponent<ContentSizeFitter>();
			_fitterWasEnabled = _fitter != null && _fitter.enabled;
			float gapH = LayoutUtility.GetPreferredHeight(_rootRt);
			if (gapH < 1.5f)
				gapH = Mathf.Abs(_rootRt.rect.height);
			if (_fitter != null)
				_fitter.enabled = false;
			EnsurePlaceholder(_layout, _rootRt, gapH);
			_layout.ignoreLayout = true;
			CaptureAndApplyFloatingRect(parent);
			_homeLocalX = _rootRt.localPosition.x;
			// Overlay canvases can fail the first conversion (null camera). A 0,0 fallback
			// makes dragOffset = position and the header jumps on the first real OnDrag.
			_dragOffsetY = haveLocal ? _rootRt.localPosition.y - local.y : 0f;
			_lastSwapLocalY = haveLocal ? local.y : _rootRt.localPosition.y;
			foldoutRoot.SetAsLastSibling();
			RebuildFrom(parent);
			if (eventData != null)
				eventData.Use();
		}

		void CaptureAndApplyFloatingRect(RectTransform parent) {
			if (_rootRt == null || parent == null) return;
			_savedAnchorMin = _rootRt.anchorMin;
			_savedAnchorMax = _rootRt.anchorMax;
			_savedPivot = _rootRt.pivot;
			_savedSizeDelta = _rootRt.sizeDelta;
			_floatRectCaptured = true;
			ApplyFloatingFoldoutRect(parent, _rootRt);
		}

		void RestoreFloatingRect() {
			if (_rootRt == null || !_floatRectCaptured) return;
			_rootRt.anchorMin = _savedAnchorMin;
			_rootRt.anchorMax = _savedAnchorMax;
			_rootRt.pivot = _savedPivot;
			_rootRt.sizeDelta = _savedSizeDelta;
			_floatRectCaptured = false;
		}

		public void OnDrag(PointerEventData eventData) {
			if (!_dragging || eventData == null || _rootRt == null || foldoutRoot == null) return;
			eventData.Use();
			var parent = foldoutRoot.parent as RectTransform;
			if (parent == null) return;
			// Scroll first, then sample the pointer in content space. Auto-scrolling the
			// parent that holds the floating header would otherwise drag it off the cursor.
			AutoScrollTowardPointer(eventData);
			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
				    parent, eventData.position, eventData.pressEventCamera, out Vector2 local))
				return;

			Vector3 pos = _rootRt.localPosition;
			pos.x = _homeLocalX;
			pos.y = ClampLocalYToParent(parent, _rootRt, local.y + _dragOffsetY);
			_rootRt.localPosition = pos;

			if (Mathf.Abs(local.y - _lastSwapLocalY) < kSlotSwapMarginPx) return;
			CollectFoldoutRects(parent, _foldoutsBuffer, foldoutRoot);
			int target = ComputeInsertSlot(_foldoutsBuffer, local.y);
			if (target == _lastSlot) {
				_lastSwapLocalY = local.y;
				return;
			}
			bool movedGap = _placeholder != null
				&& MovePlaceholderToSlot(_placeholder.transform, _foldoutsBuffer, target);
			_lastSlot = target;
			_lastSwapLocalY = local.y;
			if (movedGap)
				RebuildFrom(parent);
		}

		public void OnEndDrag(PointerEventData eventData) {
			if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
				return;
			FinishDrag(eventData, commit: true);
		}

		public void OnPointerUp(PointerEventData eventData) {
			if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
				return;
			if (_dragging) FinishDrag(eventData, commit: true);
		}

		public void OnCancel(BaseEventData eventData) {
			AbortDrag(rebuild: true);
		}

		void OnDisable() {
			AbortDrag(rebuild: false);
		}

		void OnDestroy() {
			AbortDrag(rebuild: false);
		}

		void AbortDrag(bool rebuild) {
			if (!_dragging) {
				ReleaseScroll();
				return;
			}
			EndDragState(commit: false);
			if (rebuild)
				RebuildFrom(foldoutRoot);
		}

		void FinishDrag(PointerEventData _, bool commit) {
			if (!_dragging) return;
			int beforeSibling = foldoutRoot != null ? foldoutRoot.GetSiblingIndex() : -1;
			EndDragState(commit);
			bool moved = foldoutRoot != null && foldoutRoot.GetSiblingIndex() != _startSibling;
			if (moved && commit) {
				_suppressClick = true;
				SaveOrder(foldoutRoot.parent, addonId);
				RebuildFrom(foldoutRoot);
			} else if (beforeSibling != (foldoutRoot != null ? foldoutRoot.GetSiblingIndex() : -1)) {
				RebuildFrom(foldoutRoot);
			}
		}

		void EndDragState(bool commit) {
			_dragging = false;
			if (_activeDragCount > 0) _activeDragCount--;
			ReleaseScroll();
			if (commit && _placeholder != null && _rootRt != null) {
				var gap = _placeholder.transform as RectTransform;
				if (gap != null) {
					Vector3 p = _rootRt.localPosition;
					p.x = _homeLocalX;
					p.y = gap.localPosition.y;
					_rootRt.localPosition = p;
				}
			}
			int placeholderSibling = _placeholder != null ? _placeholder.transform.GetSiblingIndex() : _homeSiblingIndex;
			DestroyPlaceholder();
			if (foldoutRoot != null && foldoutRoot.parent != null) {
				int last = Mathf.Max(0, foldoutRoot.parent.childCount - 1);
				if (commit)
					foldoutRoot.SetSiblingIndex(Mathf.Clamp(placeholderSibling, 0, last));
				else
					foldoutRoot.SetSiblingIndex(Mathf.Clamp(_homeSiblingIndex, 0, last));
			}
			if (_layout != null) {
				_layout.ignoreLayout = _ignoreLayoutWas;
				if (!_hadLayoutElement) {
					if (Application.isPlaying)
						Destroy(_layout);
					else
						DestroyImmediate(_layout);
				}
				_layout = null;
			}
			RestoreFloatingRect();
			if (_fitter != null) {
				_fitter.enabled = _fitterWasEnabled;
				_fitter = null;
			}
		}

		void DestroyPlaceholder() {
			if (_placeholder == null) return;
			Object.DestroyImmediate(_placeholder);
			_placeholder = null;
		}

		int HomeSlot() {
			if (foldoutRoot == null) return 0;
			CollectFoldoutRects(foldoutRoot.parent, _foldoutsBuffer);
			for (int i = 0; i < _foldoutsBuffer.Count; i++) {
				if (_foldoutsBuffer[i] != null && _foldoutsBuffer[i].transform == foldoutRoot)
					return i;
			}
			return 0;
		}

		void EnsurePlaceholder(LayoutElement src, RectTransform cell, float gapHeight) {
			DestroyPlaceholder();
			if (foldoutRoot == null || foldoutRoot.parent == null || src == null || cell == null) return;
			_placeholder = new GameObject(PLACEHOLDER_NAME);
			_placeholder.transform.SetParent(foldoutRoot.parent, false);
			_placeholder.AddComponent<RectTransform>();
			var le = _placeholder.AddComponent<LayoutElement>();
			float h = Mathf.Max(1f, gapHeight, Mathf.Abs(cell.rect.height));
			le.minHeight = h;
			le.preferredHeight = h;
			le.flexibleHeight = src.flexibleHeight;
			le.minWidth = src.minWidth;
			le.preferredWidth = src.preferredWidth;
			le.flexibleWidth = src.flexibleWidth > 0f ? src.flexibleWidth : 1f;
			_placeholder.transform.SetSiblingIndex(_homeSiblingIndex);
		}

		void AutoScrollTowardPointer(PointerEventData eventData) {
			if (eventData == null || _parentScroll == null) return;
			var viewport = _parentScroll.viewport;
			var content = _parentScroll.content;
			if (viewport == null || content == null) return;
			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
				    viewport, eventData.position, eventData.pressEventCamera, out Vector2 local))
				return;
			float signed = ComputeViewportEdgeScroll(local.y, viewport.rect.yMin, viewport.rect.yMax, 28f);
			if (Mathf.Abs(signed) < 0.01f) return;
			float overflow = Mathf.Max(0f, content.rect.height - viewport.rect.height);
			if (overflow < 1f) return;
			Vector2 ap = content.anchoredPosition;
			ap.y = Mathf.Clamp(ap.y - signed * 14f, 0f, overflow);
			content.anchoredPosition = ap;
		}

		void HoldScroll() {
			if (_parentScroll != null) return;
			_parentScroll = GetComponentInParent<ScrollRect>();
			if (_parentScroll == null) return;
			_scrollWasEnabled = _parentScroll.enabled;
			_parentScroll.enabled = false;
		}

		void ReleaseScroll() {
			if (_parentScroll == null) return;
			var content = _parentScroll.content;
			Vector2 kept = content != null ? content.anchoredPosition : Vector2.zero;
			_parentScroll.enabled = _scrollWasEnabled;
			_parentScroll.StopMovement();
			if (content != null)
				content.anchoredPosition = kept;
			_parentScroll = null;
		}

		static void RebuildFrom(Transform from) {
			if (from == null) return;
			for (var t = from as RectTransform; t != null; t = t.parent as RectTransform)
				LayoutRebuilder.ForceRebuildLayoutImmediate(t);
		}
	}
}
