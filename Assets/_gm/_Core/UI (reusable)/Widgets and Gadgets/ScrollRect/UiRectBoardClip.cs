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

		/// <summary>Every Unity slider under <paramref name="root"/> clips its handle and icon to that slider's rect.</summary>
		public static void EnsureSliders(Transform root) {
			if (root == null) return;
			var sliders = root.GetComponentsInChildren<Slider>(true);
			for (int i = 0; i < sliders.Length; i++) {
				if (sliders[i] == null) continue;
				Ensure(sliders[i].transform as RectTransform);
			}
		}
	}
}
