using UnityEngine;

namespace spz {

	/// <summary>
	/// Dimension / mode strips that share one skeleton slot must not crossfade both CanvasGroups
	/// in place — the outgoing panel ghosts under the incoming one (3D↔SD left column litmus).
	/// Hide snaps off; show snaps on so the returning mode is clickable the same frame.
	/// </summary>
	public static class UiCanvasGroupModeStrip {

		/// <param name="show">True = this strip owns the slot for the current DimensionMode.</param>
		public static void Tick(CanvasGroup cg, bool show, float fadeInSpeed) {
			if (cg == null) return;
			// fadeInSpeed kept so existing call sites stay source-compatible. Show snaps:
			// a fade left blocksRaycasts on while interactable stayed false, so SD/paint
			// stayed blocked after 3D↔SD and after a project reload re-enabled the strip.
			_ = fadeInSpeed;
			if (show) {
				if (!cg.gameObject.activeSelf)
					cg.gameObject.SetActive(true);
				cg.alpha = 1f;
				cg.blocksRaycasts = true;
				cg.interactable = true;
			}
			else {
				// Instant hide — do not leave a semi-transparent twin under the other mode's strip.
				cg.interactable = false;
				cg.blocksRaycasts = false;
				cg.alpha = 0f;
				if (cg.gameObject.activeSelf)
					cg.gameObject.SetActive(false);
			}
		}
	}
}
