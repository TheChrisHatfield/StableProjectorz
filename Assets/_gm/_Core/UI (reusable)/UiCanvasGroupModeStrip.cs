using UnityEngine;

namespace spz {

	/// <summary>
	/// Shared skeleton slots (right ribbon, left column) must not keep both mode strips
	/// visible — that stacks the SD workflow (no color / color / total obj) on the 3D tools.
	/// Outgoing snaps off. Incoming fades in once with MoveTowards (does not reset alpha
	/// each tick, so the 2D↔3D transition does not loop).
	/// </summary>
	public static class UiCanvasGroupModeStrip {

		/// <param name="show">True = this strip owns the slot for the current DimensionMode.</param>
		public static void Tick(CanvasGroup cg, bool show, float fadeInSpeed) {
			if (cg == null) return;
			if (!show) {
				cg.interactable = false;
				cg.blocksRaycasts = false;
				cg.alpha = 0f;
				if (cg.gameObject.activeSelf)
					cg.gameObject.SetActive(false);
				return;
			}

			if (!cg.gameObject.activeSelf) {
				cg.gameObject.SetActive(true);
				// Inactive leftover often still has alpha 1 — without this the incoming 3D/SD strip pops, no fade.
				if (cg.alpha >= 0.999f)
					cg.alpha = 0f;
			}
			cg.blocksRaycasts = true;
			cg.interactable = true;

			float dt = Time.unscaledDeltaTime;
			if (dt <= 0f)
				dt = 1f;
			float speed = Mathf.Max(0.01f, fadeInSpeed);
			cg.alpha = Mathf.MoveTowards(cg.alpha, 1f, dt * speed);
		}
	}
}
