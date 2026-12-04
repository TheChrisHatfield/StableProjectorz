using UnityEngine;

namespace spz {

	/// <summary>Pure math for <see cref="OpenRightOverlay_CornerInset"/> (EditMode-testable).</summary>
	public static class OpenRightOverlay_CornerInset_Math {
		/// <summary>X in the launcher's parent space when the OPEN RIGHT paint overlay covers the right edge.</summary>
		public static float AnchoredXWithOverlay(float baseX, float overlayInset) =>
			baseX - Mathf.Max(0f, overlayInset);
	}

	/// <summary>
	/// Keeps a viewport corner launcher (Settings gear, thank-you, help eye) clear of the inner right ribbon.
	/// Two cases shift the launcher left by the covering width and restore its authored position afterwards:
	/// (1) OPEN RIGHT paints the paint column over the fullscreen main cell, so the shift is the overlay width;
	/// (2) full view (FULL SRN) pins the inner right ribbon to the screen edge, so the shift is that ribbon's
	/// footprint (width + edge pad). Position only — no BoundChrome, so the Nomad theme silo is not involved.
	/// Caveat: the launcher must not be driven by a LayoutGroup on its parent, or layout will overwrite the shift
	/// (a one-time warning is logged when that is detected).
	/// </summary>
	public sealed class OpenRightOverlay_CornerInset : MonoBehaviour {

		RectTransform _rt;
		Vector2 _baseAnchored;
		Vector2 _lastWritten;
		bool _shifted;

		/// <summary>Idempotent: one follower per launcher RectTransform.</summary>
		public static OpenRightOverlay_CornerInset Attach(Component launcher) {
			if (launcher == null) return null;
			var rt = launcher.transform as RectTransform;
			if (rt == null) return null;
			var follower = rt.GetComponent<OpenRightOverlay_CornerInset>();
			if (follower == null) follower = rt.gameObject.AddComponent<OpenRightOverlay_CornerInset>();
			follower._rt = rt;
			return follower;
		}

		bool _warnedLayoutParent;

		void LateUpdate() {
			if (_rt == null) return;
			if (!_warnedLayoutParent && _rt.parent != null && _rt.parent.GetComponent<UnityEngine.UI.LayoutGroup>() != null) {
				_warnedLayoutParent = true;
				Debug.LogWarning($"[OpenRightOverlay_CornerInset] '{name}' has a LayoutGroup parent; layout may overwrite the corner shift.", this);
			}
			float inset = 0f;
			var sk = Global_Skeleton_UI.instance;
			if (sk != null && ViewportFullViewOnScreen_Driver.IsRightDockOverlay)
				inset = sk.GetRightDockOverlayWidth();
			else if (ViewportFullViewOnScreen_Driver.IsActive) {
				// Full view: the inner right ribbon is pinned to the screen edge and would cover these corner
				// launchers. Shift them left past that ribbon (width + edge pad) so they stay visible.
				var vp = MainViewport_UI.instance;
				if (vp != null)
					inset = vp.GetFullViewRightRibbonFootprintPx();
			}

			if (inset <= 0f) {
				// Overlay off: restore the authored spot. While unshifted, keep the snapshot current so the next
				// OPEN RIGHT shifts from the real layout position.
				if (_shifted) {
					Restore();
				} else {
					_baseAnchored = _rt.anchoredPosition;
				}
				return;
			}

			if (_shifted && _rt.anchoredPosition != _lastWritten) {
				// Layout (or anything else) moved the launcher while the overlay was up: that new spot is the
				// authored base now, so a later restore does not snap back to a stale position.
				_shifted = false;
			}
			if (!_shifted) {
				// Snapshot before the first mutation (never after writing the shifted value).
				_baseAnchored = _rt.anchoredPosition;
				_shifted = true;
			}
			Vector2 want = new Vector2(
				OpenRightOverlay_CornerInset_Math.AnchoredXWithOverlay(_baseAnchored.x, inset),
				_baseAnchored.y);
			if (_rt.anchoredPosition != want)
				_rt.anchoredPosition = want;
			_lastWritten = want;
		}

		void OnDisable() {
			// Launcher hidden mid-overlay: put it back so a later show is not offset.
			if (_rt != null && _shifted)
				Restore();
		}

		void Restore() {
			if (_rt.anchoredPosition == _lastWritten)
				_rt.anchoredPosition = _baseAnchored;
			_shifted = false;
		}
	}
}//end namespace
