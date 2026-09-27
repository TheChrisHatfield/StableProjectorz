using UnityEngine;
using UnityEngine.UI;

namespace spz {

	/// <summary>
	/// Keeps scrolling rows and slider icons inside the rect that owns them.
	/// A missing mask lets wheel-scroll and drag draw past the left panel.
	/// </summary>
	public static class UiRectBoardClip {
		public static void Ensure(RectTransform board) {
			if (board == null) return;
			if (board.GetComponent<RectMask2D>() != null) return;
			if (board.GetComponent<Mask>() != null) return;
			board.gameObject.AddComponent<RectMask2D>();
		}

		/// <summary>
		/// Axis-aligned sliders clip their handle to the track.
		/// A 90-degree slider (FOV, camera count) has a negative cross-axis size; RectMask2D
		/// on that rect hides the track and the knob and leaves only the header label.
		/// </summary>
		public static void EnsureSliders(Transform root) {
			if (root == null) return;
			var sliders = root.GetComponentsInChildren<Slider>(true);
			for (int i = 0; i < sliders.Length; i++) {
				if (sliders[i] == null) continue;
				var rt = sliders[i].transform as RectTransform;
				if (!CanMaskSlider(rt)) {
					var existing = rt != null ? rt.GetComponent<RectMask2D>() : null;
					if (existing != null)
						Object.DestroyImmediate(existing);
					continue;
				}
				Ensure(rt);
			}
		}

		public static bool CanMaskSlider(RectTransform slider) {
			if (slider == null) return false;
			float z = Mathf.DeltaAngle(0f, slider.localEulerAngles.z);
			if (Mathf.Abs(z) > 1f) return false;
			return true;
		}
	}
}
