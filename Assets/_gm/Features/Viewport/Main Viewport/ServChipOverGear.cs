using UnityEngine;

namespace spz {

	/// <summary>Pure math for <see cref="ServChipOverGear"/> (EditMode-testable).</summary>
	public static class ServChipOverGear_Math {
		/// <summary>FULL SRN and OPEN RIGHT both change the visible viewport corner, so the chip adapts; default layout stays authored.</summary>
		public static bool ShouldAdaptToViewport(bool fullViewActive, bool rightDockOverlay) =>
			fullViewActive || rightDockOverlay;

		/// <summary>
		/// Right edge the chip may reach, in screen space. Starts from the default-placement edge, then moves left
		/// past the OPEN RIGHT overlay's inner edge and past the right-edge inner ribbon (with a clear gap).
		/// Only ever moves left, same rule as the axis gizmo dock.
		/// </summary>
		public static float ClampRightEdge(float desiredRight, bool overlayActive, float overlayInnerEdge,
			bool ribbonFound, float ribbonLeft, float gap) {
			float x = desiredRight;
			if (overlayActive && overlayInnerEdge < x) {
				x = overlayInnerEdge;
			}
			if (ribbonFound) {
				x = Mathf.Min(x, ribbonLeft - Mathf.Max(0f, gap));
			}
			return x;
		}

		/// <summary>Keeps a chip of <paramref name="width"/> inside [<paramref name="minX"/>, <paramref name="maxX"/>]; the upper bound wins.</summary>
		public static float ClampInsideRange(float right, float minX, float maxX, float width) =>
			Mathf.Min(maxX, Mathf.Max(minX + width, right));

		/// <summary>AnchoredPosition delta on a non-stretched child so a point at <paramref name="selfLocalInParent"/> lands on <paramref name="targetLocalInParent"/>.</summary>
		public static Vector2 AnchoredDeltaToAlign(Vector2 selfLocalInParent, Vector2 targetLocalInParent) =>
			targetLocalInParent - selfLocalInParent;

		/// <summary>
		/// Screen-space center for a chip of <paramref name="chipHeight"/> sitting directly on top of a gear whose
		/// horizontal center is <paramref name="gearCenterX"/> and top edge is <paramref name="gearTopY"/>.
		/// Screen Y grows upward, so "on top" means a larger Y.
		/// </summary>
		public static Vector2 CenterAboveGear(float gearCenterX, float gearTopY, float chipHeight, float gap) =>
			new Vector2(gearCenterX, gearTopY + Mathf.Max(0f, gap) + chipHeight * 0.5f);
	}

	/// <summary>
	/// SD/3D SERV chip ("2D" + signal). In the default layout it keeps its authored placement, and that offset is
	/// recorded relative to the main viewport's top-right corner. In on-screen full view / OPEN RIGHT the chip is
	/// centered horizontally on the Settings gear and sits directly on top of it. If the gear is not available, it
	/// falls back to the adaptive corner placement (stops short of the right-edge ribbon and OPEN RIGHT overlay).
	/// When the adaptive mode ends the authored spot is restored. Position only — no BoundChrome.
	/// </summary>
	[DefaultExecutionOrder(8000)]
	public sealed class ServChipOverGear : MonoBehaviour {

		/// <summary>Screen pixels between the gear's top edge and the chip's bottom edge. 0 = flush on top.</summary>
		const float GearStackGapPx = 0f;

		RectTransform _rt;
		RectTransform _visual;
		Settings_UI _settingsUi;
		Vector2 _baseAnchored;
		bool _shifted;
		bool _hasAuthoredOffset;
		/// <summary>Authored chip top-right minus main viewport top-right, in screen pixels (default placement).</summary>
		Vector2 _authoredOffsetScreen;
		bool _hubBound;
		bool _applying;
		readonly Vector3[] _worldCorners = new Vector3[4];

		/// <summary>Idempotent: one follower per ConnectionPanel host. <paramref name="visual"/> is the 2D chip face.</summary>
		public static ServChipOverGear Attach(Component host, RectTransform visual = null) {
			if (host == null) return null;
			var rt = host.transform as RectTransform;
			if (rt == null) return null;
			var follower = rt.GetComponent<ServChipOverGear>();
			if (follower == null) follower = rt.gameObject.AddComponent<ServChipOverGear>();
			follower._rt = rt;
			follower._visual = visual != null ? visual : rt;
			return follower;
		}

		void OnEnable() {
			BindLateHub();
			// Layout rebuilds and the strip re-place (Connection_MGR.Update) can run after LateUpdate and snap the
			// chip back to its authored spot. Re-apply right before canvases render so the final position wins.
			Canvas.willRenderCanvases += Apply;
		}

		void OnDisable() {
			if (_hubBound && LateUpdate_callbacks_MGR.instance != null)
				LateUpdate_callbacks_MGR.instance.onLateUpdate -= Apply;
			_hubBound = false;
			Canvas.willRenderCanvases -= Apply;
			if (_rt != null && _shifted)
				Restore();
		}

		void LateUpdate() {
			Apply();
		}

		void BindLateHub() {
			if (_hubBound) return;
			if (LateUpdate_callbacks_MGR.instance == null) return;
			LateUpdate_callbacks_MGR.instance.onLateUpdate += Apply;
			_hubBound = true;
		}

		void Apply() {
			if (_applying || _rt == null) return;
			_applying = true;
			try {
				BindLateHub();
				var vis = _visual != null ? _visual : _rt;
				MainViewport_UI mainVp = MainViewport_UI.instance;
				RectTransform viewport = mainVp != null ? mainVp.mainViewportRect : null;
				Rect vpScreen = default;
				Rect visScreen = default;
				if (viewport == null || !TryGetScreenRect(viewport, out vpScreen) || !TryGetScreenRect(vis, out visScreen)) {
					return;
				}

				// Unshifted = authored placement. Remember it (and its offset from the viewport corner) before any adapt write.
				if (!_shifted) {
					_baseAnchored = _rt.anchoredPosition;
					_authoredOffsetScreen = new Vector2(visScreen.xMax, visScreen.yMax) - new Vector2(vpScreen.xMax, vpScreen.yMax);
					_hasAuthoredOffset = true;
				}

				bool adapt = ServChipOverGear_Math.ShouldAdaptToViewport(
					ViewportFullViewOnScreen_Driver.IsActive,
					ViewportFullViewOnScreen_Driver.IsRightDockOverlay);
				if (!adapt) {
					if (_shifted)
						Restore();
					return;
				}
				if (!_hasAuthoredOffset) return;
				_shifted = true;

				// Full view / OPEN RIGHT: sit exactly on top of the Settings gear, centered on its horizontal axis.
				if (TryGetGearScreenRect(out Rect gearScreen)) {
					Vector2 onGear = ServChipOverGear_Math.CenterAboveGear(gearScreen.center.x, gearScreen.yMax, visScreen.height, GearStackGapPx);
					Vector2 gearDelta = onGear - visScreen.center;
					if (gearDelta.sqrMagnitude < 0.25f) return;
					ApplyScreenDelta(vis, visScreen.center, gearDelta);
					return;
				}

				// Gear unavailable: keep the authored offset from the viewport's top-right and adapt to the edges.
				float desiredRight = vpScreen.xMax + _authoredOffsetScreen.x;
				float desiredTop = vpScreen.yMax + _authoredOffsetScreen.y;

				// Adapt to the OPEN RIGHT overlay edge and the right-edge inner ribbon, like the axis gizmo.
				bool overlayActive = false;
				float overlayX = 0f;
				var sk = Global_Skeleton_UI.instance;
				if (sk != null && sk.TryGetRightDockOverlayInnerEdgeWorld(out Vector3 overlayWorld)) {
					overlayX = RectTransformUtility.WorldToScreenPoint(CanvasCam(viewport), overlayWorld).x;
					overlayActive = true;
				}
				bool ribbonFound = TryGetRightEdgeRibbonLeftScreenX(mainVp, vpScreen, out float ribbonLeft);
				float gap = ProjectUiScale.Space(2) * RootScaleFactor(_rt);

				float right = ServChipOverGear_Math.ClampRightEdge(desiredRight, overlayActive, overlayX, ribbonFound, ribbonLeft, gap);
				right = ServChipOverGear_Math.ClampInsideRange(right, vpScreen.xMin, vpScreen.xMax, visScreen.width);
				float top = Mathf.Min(desiredTop, vpScreen.yMax);
				top = Mathf.Max(top, vpScreen.yMin + visScreen.height);

				Vector2 delta = new Vector2(right - visScreen.xMax, top - visScreen.yMax);
				if (delta.sqrMagnitude < 0.25f) return;
				ApplyScreenDelta(vis, visScreen.center, delta);
			} finally {
				_applying = false;
			}
		}

		/// <summary>Moves the follower in its parent's local space so the visual center shifts by <paramref name="screenDelta"/> on screen.</summary>
		void ApplyScreenDelta(RectTransform vis, Vector2 visCenterScreen, Vector2 screenDelta) {
			var parent = _rt.parent as RectTransform;
			if (parent == null || vis == null) return;
			Camera parentCam = CanvasCam(parent);
			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, visCenterScreen, parentCam, out Vector2 fromLocal))
				return;
			if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, visCenterScreen + screenDelta, parentCam, out Vector2 toLocal))
				return;
			Vector2 want = _rt.anchoredPosition + ServChipOverGear_Math.AnchoredDeltaToAlign(fromLocal, toLocal);
			if ((want - _rt.anchoredPosition).sqrMagnitude > 0.01f)
				_rt.anchoredPosition = want;
		}

		/// <summary>Left edge (screen X) of the active inner ribbon on the right half of the viewport. False when none is active.</summary>
		static bool TryGetRightEdgeRibbonLeftScreenX(MainViewport_UI viewport, Rect vpScreen, out float leftX) {
			leftX = 0f;
			if (viewport == null) return false;
			bool found = false;
			RectTransform[] ribbons = { viewport.innerLeftRibbonRect, viewport.innerRightRibbonRect };
			float midX = vpScreen.center.x;
			for (int i = 0; i < ribbons.Length; i++) {
				RectTransform ribbon = ribbons[i];
				if (ribbon == null || !ribbon.gameObject.activeInHierarchy) continue;
				if (!TryGetScreenRectStatic(ribbon, out Rect r)) continue;
				if (r.width < 1f || r.center.x <= midX) continue;
				if (!found || r.xMin < leftX) {
					leftX = r.xMin;
					found = true;
				}
			}
			return found;
		}

		float RootScaleFactor(Transform t) {
			var canvas = t != null ? t.GetComponentInParent<Canvas>() : null;
			return canvas != null ? Mathf.Max(0.0001f, canvas.rootCanvas.scaleFactor) : 1f;
		}

		bool TryGetScreenRect(RectTransform rt, out Rect screenRect) => TryGetScreenRectStatic(rt, out screenRect);

		/// <summary>Screen rect of the active Settings gear launcher. False when Settings is missing or the gear is inactive.</summary>
		bool TryGetGearScreenRect(out Rect gearScreen) {
			gearScreen = default;
			if (_settingsUi == null)
				_settingsUi = UnityEngine.Object.FindObjectOfType<Settings_UI>(true);
			RectTransform gear = _settingsUi != null ? _settingsUi.GearLauncherRect : null;
			if (gear == null || !gear.gameObject.activeInHierarchy) return false;
			return TryGetScreenRectStatic(gear, out gearScreen);
		}

		static bool TryGetScreenRectStatic(RectTransform rt, out Rect screenRect) {
			screenRect = default;
			if (rt == null) return false;
			Camera cam = CanvasCam(rt);
			var corners = new Vector3[4];
			rt.GetWorldCorners(corners);
			float minX = float.MaxValue;
			float minY = float.MaxValue;
			float maxX = float.MinValue;
			float maxY = float.MinValue;
			for (int i = 0; i < corners.Length; i++) {
				Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, corners[i]);
				minX = Mathf.Min(minX, screen.x);
				minY = Mathf.Min(minY, screen.y);
				maxX = Mathf.Max(maxX, screen.x);
				maxY = Mathf.Max(maxY, screen.y);
			}
			screenRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
			return true;
		}

		static Camera CanvasCam(Transform t) {
			if (t == null) return null;
			var canvas = t.GetComponentInParent<Canvas>();
			if (canvas == null) return null;
			canvas = canvas.rootCanvas;
			if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
				return null;
			return canvas.worldCamera;
		}

		void Restore() {
			_rt.anchoredPosition = _baseAnchored;
			_shifted = false;
		}
	}
}
