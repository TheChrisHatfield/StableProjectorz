using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace spz {

	/// <summary>
	/// Multiline add-on prompt field. Height follows the text, and the bottom grip
	/// can pull it taller without covering the rest of the panel.
	/// </summary>
	public sealed class AddonGrowTextField : MonoBehaviour,
		IBeginDragHandler, IDragHandler, IEndDragHandler, IInitializePotentialDragHandler,
		IPointerUpHandler, ICancelHandler {

		public LayoutElement rowLe;
		public LayoutElement fieldLe;
		public TMP_InputField field;
		public float labelHeight = 16f;
		public float gripHeight = 8f;
		public float minFieldHeight = 72f;
		public float maxFieldHeight = 480f;
		public string persistKey;
		/// <summary>
		/// Read-only notes start at <see cref="minFieldHeight"/> so the pull bar stays on screen;
		/// the user drags it open. Editable prompts still grow to their text until the first pull.
		/// </summary>
		public bool startCompact;

		float _userFloor;
		bool _floorReady;
		bool _userSized;
		bool _dragging;
		ScrollRect _parentScroll;
		bool _scrollWasEnabled = true;

		void EnsureFloor() {
			if (_floorReady) return;
			_userFloor = minFieldHeight;
			if (!string.IsNullOrEmpty(persistKey) && PlayerPrefs.HasKey(persistKey)) {
				_userFloor = Mathf.Clamp(PlayerPrefs.GetFloat(persistKey, minFieldHeight),
					minFieldHeight, maxFieldHeight);
				_userSized = true;
			}
			_floorReady = true;
		}

		public void Refit() {
			if (fieldLe == null || rowLe == null || field == null || field.textComponent == null)
				return;
			EnsureFloor();
			float content = MeasureContentHeight();
			// A drag chooses the height, including shorter than the text (the mask clips).
			// Editable prompts follow the text until the first pull. Compact notes stay at the
			// floor so the pull bar is reachable instead of sitting under a 1400px HELP dump.
			float fieldH;
			if (_userSized)
				fieldH = Mathf.Clamp(_userFloor, minFieldHeight, maxFieldHeight);
			else if (startCompact)
				fieldH = Mathf.Clamp(_userFloor, minFieldHeight, maxFieldHeight);
			else
				fieldH = Mathf.Clamp(Mathf.Max(content, _userFloor), minFieldHeight, maxFieldHeight);
			float rowH = labelHeight + fieldH + gripHeight;
			if (Mathf.Abs(fieldLe.preferredHeight - fieldH) < 0.5f
				&& Mathf.Abs(rowLe.preferredHeight - rowH) < 0.5f)
				return;
			fieldLe.minHeight = minFieldHeight;
			fieldLe.preferredHeight = fieldH;
			fieldLe.flexibleHeight = 0f;
			rowLe.minHeight = labelHeight + minFieldHeight + gripHeight;
			rowLe.preferredHeight = rowH;
			rowLe.flexibleHeight = 0f;
			var rowRt = rowLe.transform as RectTransform;
			if (rowRt != null)
				LayoutRebuilder.MarkLayoutForRebuild(rowRt);
		}

		public bool HasLayoutWidth() {
			if (field == null || field.textComponent == null) return false;
			if (field.textComponent.rectTransform.rect.width >= 8f) return true;
			var fieldRt = field.transform as RectTransform;
			return fieldRt != null && fieldRt.rect.width >= 24f;
		}

		public void OnInitializePotentialDrag(PointerEventData eventData) {
			if (eventData != null)
				eventData.useDragThreshold = false;
		}

		public void OnBeginDrag(PointerEventData eventData) {
			if (_dragging) return;
			if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
				return;
			_dragging = true;
			EnsureFloor();
			if (fieldLe != null)
				_userFloor = fieldLe.preferredHeight;
			HoldScroll();
			if (eventData != null)
				eventData.Use();
		}

		public void OnDrag(PointerEventData eventData) {
			if (!_dragging || eventData == null) return;
			eventData.Use();
			_userSized = true;
			EnsureFloor();
			float scale = 1f;
			var canvas = GetComponentInParent<Canvas>();
			if (canvas != null && canvas.scaleFactor > 0.01f)
				scale = canvas.scaleFactor;
			// Screen delta.y is up-positive; pulling the grip down grows the field.
			_userFloor = Mathf.Clamp(_userFloor - eventData.delta.y / scale, minFieldHeight, maxFieldHeight);
			Refit();
		}

		public void OnEndDrag(PointerEventData eventData) {
			if (!_dragging) return;
			if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
				return;
			if (eventData != null)
				eventData.Use();
			FinishDrag(persist: true);
		}

		public void OnPointerUp(PointerEventData eventData) {
			if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
				return;
			if (_dragging) FinishDrag(persist: true);
		}

		public void OnCancel(BaseEventData eventData) {
			if (_dragging) FinishDrag(persist: false);
		}

		void OnDisable() {
			if (_dragging)
				FinishDrag(persist: false);
			else
				ReleaseScroll();
		}

		void OnDestroy() {
			if (_dragging)
				FinishDrag(persist: false);
			else
				ReleaseScroll();
		}

		void FinishDrag(bool persist) {
			_dragging = false;
			ReleaseScroll();
			if (persist && _userSized && !string.IsNullOrEmpty(persistKey)) {
				PlayerPrefs.SetFloat(persistKey, _userFloor);
				PlayerPrefs.Save();
			}
			if (rowLe == null) return;
			var rowRt = rowLe.transform as RectTransform;
			if (rowRt != null)
				LayoutRebuilder.MarkLayoutForRebuild(rowRt);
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
			_parentScroll.enabled = _scrollWasEnabled;
			_parentScroll.StopMovement();
			_parentScroll = null;
		}

		float MeasureContentHeight() {
			var text = field.textComponent;
			float width = text.rectTransform.rect.width;
			if (width < 8f) {
				var fieldRt = field.transform as RectTransform;
				if (fieldRt != null)
					width = fieldRt.rect.width - 16f;
			}
			if (width < 8f || text.font == null)
				return minFieldHeight;
			string body = string.IsNullOrEmpty(field.text) ? " " : field.text;
			Vector2 pref = text.GetPreferredValues(body, width, 0f);
			return pref.y + 16f;
		}
	}
}
