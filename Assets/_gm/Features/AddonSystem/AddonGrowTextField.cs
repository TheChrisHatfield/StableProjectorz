using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace spz {

	/// <summary>
	/// Multiline add-on prompt field. Height follows the text, and the bottom grip
	/// can pull it taller without covering the rest of the panel.
	/// </summary>
	public sealed class AddonGrowTextField : MonoBehaviour, IBeginDragHandler, IDragHandler {

		public LayoutElement rowLe;
		public LayoutElement fieldLe;
		public TMP_InputField field;
		public float labelHeight = 16f;
		public float gripHeight = 8f;
		public float minFieldHeight = 72f;
		public float maxFieldHeight = 200f;

		float _userFloor;
		bool _floorReady;
		bool _userSized;

		void EnsureFloor() {
			if (_floorReady) return;
			_userFloor = minFieldHeight;
			_floorReady = true;
		}

		public void Refit() {
			if (fieldLe == null || rowLe == null || field == null || field.textComponent == null)
				return;
			EnsureFloor();
			float content = MeasureContentHeight();
			// A drag chooses the height, including shorter than the text (the mask clips).
			// Until then the box follows the prompt so a saved subject is not stuck on one line.
			float fieldH = _userSized
				? Mathf.Clamp(_userFloor, minFieldHeight, maxFieldHeight)
				: Mathf.Clamp(Mathf.Max(content, _userFloor), minFieldHeight, maxFieldHeight);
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

		public void OnBeginDrag(PointerEventData eventData) {
			EnsureFloor();
			if (fieldLe != null)
				_userFloor = fieldLe.preferredHeight;
			if (eventData != null)
				eventData.Use();
		}

		public void OnDrag(PointerEventData eventData) {
			if (eventData == null) return;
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
