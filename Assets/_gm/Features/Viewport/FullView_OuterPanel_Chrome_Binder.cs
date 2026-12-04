using UnityEngine;

namespace spz {

	/// <summary>
	/// Outer columns and overlays can still draw when skeleton widths hit zero (no clipping).
	/// Hides mirrored <see cref="RightColumn_UI"/>, <see cref="Left_Column_SD_Placement_UI"/> / <see cref="Left_Column_3D_Placement_UI"/> roots,
	/// optional <see cref="CommandRibbon_UI"/> when not under a right column,
	/// the top <see cref="ExportSave_UI_MGR"/> bar (SAVE 2K, +, launch buttons), and <see cref="Connection_MGR"/> viewport-top strip.
	/// Does <b>not</b> hide <see cref="MainViewport_UI"/> <c>innerLeftRibbonRect</c> / <c>innerRightRibbonRect</c> — those viewport
	/// vertical tool ribbons stay visible in on-screen full view (see <see cref="ViewportFullViewOnScreen_Driver"/> doc).
	/// This binder follows <see cref="ViewportFullViewOnScreen_Driver.IsActive"/> — the same flag set by
	/// JSON-RPC <c>spz.cmd.set_editor_layout</c> (<c>center_max</c>, <c>viewport_focus</c>, <c>fullscreen_center</c>, or explicit
	/// <c>left_visible</c>/<c>right_visible</c>) after <see cref="Global_Skeleton_UI.SetSidePanelVisibility"/>, and by the in-app full-view control.
	/// </summary>
	public static class FullView_OuterPanel_Chrome_Binder {

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		static void ResetStatics() {
			// Enter Play Mode Options can clear ActiveChanged while this binder stays "initialized".
			ViewportFullViewOnScreen_Driver.ActiveChanged -= OnFullViewActiveChanged;
		}

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		static void Init() {
			ViewportFullViewOnScreen_Driver.ActiveChanged -= OnFullViewActiveChanged;
			ViewportFullViewOnScreen_Driver.ActiveChanged += OnFullViewActiveChanged;
			SyncChromeToDriver();
		}

		/// <summary>Re-apply column / overlay chrome for the current driver state (e.g. UI spawned after the first full-view apply).</summary>
		public static void SyncChromeToDriver() {
			var sk = Global_Skeleton_UI.instance;
			if (sk != null && sk.TryGetSidePanelVisibility(out bool left, out bool right)) {
				ApplyOuterPanelChromeForSideState(left, right);
				return;
			}
			// Skeleton not ready: keep legacy all-or-nothing pass.
			ApplyRightOuterPanelChrome(ViewportFullViewOnScreen_Driver.IsActive);
		}

		static void OnFullViewActiveChanged(bool fullViewOn) {
			// Recompute from real column widths, not the bool alone — "open right" from fullscreen
			// leaves the driver inactive but the left column is still collapsed.
			SyncChromeToDriver();
		}

		/// <summary>
		/// Per-side visibility: when only the right column is open (left width 0), we must still hide
		/// mirrored left-column chrome, otherwise it snaps back to alpha=1 and reads as blank/phantom UI.
		/// </summary>
		static void ApplyOuterPanelChromeForSideState(bool leftVisible, bool rightVisible) {
			bool overlayRight = ViewportFullViewOnScreen_Driver.IsRightDockOverlay;
			bool hideRightColumn = !rightVisible && !overlayRight;
			bool hideLeftMirror = !leftVisible;
			// Center-only FULL SRN, or OPEN RIGHT overlay: keep SAVE 2K / connection hidden so
			// the main cell keeps fullscreen height. Layout-open-right (JSON-RPC) still shows them.
			bool hideTopAndConnection = (!leftVisible && !rightVisible) || overlayRight;
			// SD SERV chip ("2D" + signal) lives in the connection strip. Keep it visible in FULL SRN and
			// OPEN RIGHT — ServChipOverGear moves it to sit on top of the Settings gear (falls back to corner adaptation if no gear).
			bool hideConnectionStrip = false;
			// Free-floating command strip (not parented under the right column): show only when the left SD column
			// is visible (default layout). When the left column is collapsed (!left) — center full view, or OPEN RIGHT
			// with the paint column — the docked ribbon in RightColumn is canonical; the duplicate floater was on
			// the wrong side if we unhid it for OPEN RIGHT.
			bool hideFloatingCommandRibbon = !leftVisible;

			var cols = Object.FindObjectsByType<RightColumn_UI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			for (int i = 0; i < cols.Length; i++) {
				var col = cols[i];
				if (col == null) {
					continue;
				}
				ApplyCanvasGroupHide(col.gameObject, hideRightColumn);
				if (!hideRightColumn && overlayRight) {
					var rt = col.transform as RectTransform;
					if (rt != null)
						Global_Skeleton_UI.instance?.Place_onto_RightColumn(rt);
				}
			}

			var leftSd = Object.FindObjectsByType<Left_Column_SD_Placement_UI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			for (int i = 0; i < leftSd.Length; i++) {
				var c = leftSd[i];
				if (c == null || c.MirroredColumnRoot == null) {
					continue;
				}
				ApplyCanvasGroupHide(c.MirroredColumnRoot.gameObject, hideLeftMirror);
			}
			var left3d = Object.FindObjectsByType<Left_Column_3D_Placement_UI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			for (int i = 0; i < left3d.Length; i++) {
				var c = left3d[i];
				if (c == null || c.MirroredColumnRoot == null) {
					continue;
				}
				ApplyCanvasGroupHide(c.MirroredColumnRoot.gameObject, hideLeftMirror);
			}

			var ribbon = CommandRibbon_UI.instance;
			if (ribbon != null) {
				var rgo = ribbon.gameObject;
				if (rgo.GetComponentInParent<RightColumn_UI>(true) == null) {
					ApplyCanvasGroupHide(rgo, hideFloatingCommandRibbon);
				}
			}

			// Top strip (SAVE 2K etc.): hidden only in true center (both columns collapsed) or OPEN RIGHT.
			var topBar = ExportSave_UI_MGR.instance;
			if (topBar != null) {
				ApplyCanvasGroupHide(topBar.gameObject, hideTopAndConnection);
			}

			var conn = Connection_MGR.instance;
			if (conn != null && conn.ViewportTopConnectionStrip != null) {
				ApplyConnectionStripVisibility(conn.ViewportTopConnectionStrip, hideConnectionStrip);
			}

			// Viewport tool ribbons (Gen Art / workflow strips) always stay on.
			var mainVp = MainViewport_UI.instance;
			if (mainVp != null) {
				if (mainVp.innerLeftRibbonRect != null) {
					ApplyCanvasGroupHide(mainVp.innerLeftRibbonRect.gameObject, false);
				}
				if (mainVp.innerRightRibbonRect != null) {
					ApplyCanvasGroupHide(mainVp.innerRightRibbonRect.gameObject, false);
				}
			}
		}

		static void ApplyRightOuterPanelChrome(bool hide) {
			var cols = Object.FindObjectsByType<RightColumn_UI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			for (int i = 0; i < cols.Length; i++) {
				var col = cols[i];
				if (col == null) {
					continue;
				}
				ApplyCanvasGroupHide(col.gameObject, hide);
			}

			var leftSd = Object.FindObjectsByType<Left_Column_SD_Placement_UI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			for (int i = 0; i < leftSd.Length; i++) {
				var c = leftSd[i];
				if (c == null || c.MirroredColumnRoot == null) {
					continue;
				}
				ApplyCanvasGroupHide(c.MirroredColumnRoot.gameObject, hide);
			}
			var left3d = Object.FindObjectsByType<Left_Column_3D_Placement_UI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
			for (int i = 0; i < left3d.Length; i++) {
				var c = left3d[i];
				if (c == null || c.MirroredColumnRoot == null) {
					continue;
				}
				ApplyCanvasGroupHide(c.MirroredColumnRoot.gameObject, hide);
			}

			var ribbon = CommandRibbon_UI.instance;
			if (ribbon != null) {
				var rgo = ribbon.gameObject;
				if (rgo.GetComponentInParent<RightColumn_UI>(true) == null) {
					ApplyCanvasGroupHide(rgo, hide);
				}
			}

			// Keep camera pins/indices visible in fullscreen. These are viewport guides, not outer chrome.
			// Their own scripts already gate fade/visibility based on interaction mode.

			// Top strip over the viewport/left: +, SAVE 2K, SD SERV, 3D SERV (ExportSave on same root as res controls).
			var topBar = ExportSave_UI_MGR.instance;
			if (topBar != null) {
				ApplyCanvasGroupHide(topBar.gameObject, hide);
			}

			var conn = Connection_MGR.instance;
			if (conn != null && conn.ViewportTopConnectionStrip != null) {
				ApplyConnectionStripVisibility(conn.ViewportTopConnectionStrip, hide: false);
			}

			// Viewport tool ribbons (Gen Art / workflow strips) always stay on — never part of the outer hide pass.
			// Also repairs alpha if an older build hid them during full view.
			var mainVp = MainViewport_UI.instance;
			if (mainVp != null) {
				if (mainVp.innerLeftRibbonRect != null) {
					ApplyCanvasGroupHide(mainVp.innerLeftRibbonRect.gameObject, false);
				}
				if (mainVp.innerRightRibbonRect != null) {
					ApplyCanvasGroupHide(mainVp.innerRightRibbonRect.gameObject, false);
				}
			}
		}

		/// <summary>
		/// Shows/hides the SERV connection strip. The strip is stretched over the whole main viewport, so when it is
		/// visible its own root graphic must not be a raycast target (it would swallow paint/viewport clicks). Only the
		/// child chips (SD SERV button, etc.) keep raycasts.
		/// </summary>
		static void ApplyConnectionStripVisibility(RectTransform strip, bool hide) {
			if (strip == null) {
				return;
			}
			ApplyCanvasGroupHide(strip.gameObject, hide);
			var rootGraphic = strip.GetComponent<UnityEngine.UI.Graphic>();
			if (rootGraphic != null) {
				rootGraphic.raycastTarget = false;
			}
		}

		static void ApplyCanvasGroupHide(UnityEngine.GameObject go, bool hide) {
			if (go == null) {
				return;
			}
			var cg = go.GetComponent<CanvasGroup>();
			if (cg == null) {
				cg = go.AddComponent<CanvasGroup>();
			}
			cg.alpha = hide ? 0f : 1f;
			cg.interactable = !hide;
			cg.blocksRaycasts = !hide;
		}
	}
}
