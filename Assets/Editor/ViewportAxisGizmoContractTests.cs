using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using spz;

/// <summary>
/// Viewport orientation gizmo (ViewportAxisGizmoSPZ add-on): projection math, widget build, viewport-only add-on
/// wiring, and the RPC + Python package that ship with it.
/// </summary>
public sealed class ViewportAxisGizmoContractTests {

	static string RepoPath(string relative) =>
		Path.GetFullPath(Path.Combine(Application.dataPath, "..", relative));

	static string ReadRepo(string relative) {
		string path = RepoPath(relative);
		Assert.That(File.Exists(path), Is.True, path);
		return File.ReadAllText(path);
	}

	#region math

	[Test]
	public void IdentityView_PutsXRightYUpAndZBehindTheCenter() {
		const float radius = 40f;
		Vector2 x = ViewportAxisGizmo_Math.AxisHandleOffset(Quaternion.identity, Vector3.right, radius);
		Vector2 y = ViewportAxisGizmo_Math.AxisHandleOffset(Quaternion.identity, Vector3.up, radius);
		Vector2 z = ViewportAxisGizmo_Math.AxisHandleOffset(Quaternion.identity, Vector3.forward, radius);

		Assert.That(x.x, Is.EqualTo(radius).Within(0.001f), "+X must sit to the right of the gizmo center.");
		Assert.That(x.y, Is.EqualTo(0f).Within(0.001f));
		Assert.That(y.y, Is.EqualTo(radius).Within(0.001f), "+Y must sit above the gizmo center.");
		Assert.That(z.magnitude, Is.LessThan(0.001f), "+Z points away from a default camera, so it collapses onto the center.");

		Assert.That(ViewportAxisGizmo_Math.TowardsViewer01(Quaternion.identity, Vector3.forward), Is.EqualTo(0f).Within(0.001f));
		Assert.That(ViewportAxisGizmo_Math.TowardsViewer01(Quaternion.identity, Vector3.back), Is.EqualTo(1f).Within(0.001f));
	}

	[Test]
	public void CornerDock_ShiftsLeftWhenOpenRightOverlayCoversInnerTopRight() {
		Vector2 parentTr = new Vector2(960f, 540f);
		Vector2 innerTr = new Vector2(960f, 540f);
		const float margin = 8f;
		Vector2 hidden = ViewportAxisGizmo_Math.CornerDockAnchoredPosition(
			parentTr, innerTr, overlayActive: false, overlayInnerEdgeParentLocalX: 560f, margin);
		Assert.That(hidden, Is.EqualTo(new Vector2(-margin, -margin)),
			"HIDE RIGHT / no overlay must stay on the inner image corner.");

		Vector2 open = ViewportAxisGizmo_Math.CornerDockAnchoredPosition(
			parentTr, innerTr, overlayActive: true, overlayInnerEdgeParentLocalX: 560f, margin);
		Assert.That(open.x, Is.EqualTo(560f - 960f - margin).Within(0.001f),
			"OPEN RIGHT overlay must pull the gizmo onto the leftover 3D picture.");
		Assert.That(open.y, Is.EqualTo(-margin).Within(0.001f));

		Vector2 letterboxed = ViewportAxisGizmo_Math.CornerDockAnchoredPosition(
			parentTr, new Vector2(400f, 540f), overlayActive: true, overlayInnerEdgeParentLocalX: 560f, margin);
		Assert.That(letterboxed.x, Is.EqualTo(400f - 960f - margin).Within(0.001f),
			"A letterboxed inner image already left of the overlay must not jump right onto the strip.");
	}

	[Test]
	public void CornerDock_KeepsClearGapLeftOfRightEdgeRibbon() {
		// Ribbon left edge sits at 900 (parent local). The dock edge at 960 must move to 900 - gap.
		float edge = ViewportAxisGizmo_Math.EdgeLeftOfRibbon(960f, 900f);
		Assert.That(edge, Is.EqualTo(900f - ViewportAxisGizmo_Math.RibbonGapPx).Within(0.001f),
			"The gizmo must stop a fixed gap short of the inner right ribbon.");
		Assert.That(ViewportAxisGizmo_Math.RibbonGapPx, Is.GreaterThan(0f));

		// Ribbon further right than the edge (no overlap) must not push the gizmo anywhere.
		Assert.That(ViewportAxisGizmo_Math.EdgeLeftOfRibbon(560f, 1200f), Is.EqualTo(560f).Within(0.001f));

		// Dynamic: a moved ribbon (OPEN RIGHT inset grows) moves the dock edge with it.
		float moved = ViewportAxisGizmo_Math.EdgeLeftOfRibbon(960f, 700f, 12f);
		Assert.That(moved, Is.EqualTo(688f).Within(0.001f));

		// Full dock position: the gap plus margin sit between the gizmo and the ribbon.
		Vector2 parentTr = new Vector2(960f, 540f);
		Vector2 dock = ViewportAxisGizmo_Math.CornerDockAnchoredPosition(
			parentTr, new Vector2(edge, 540f), false, 0f, 8f);
		Assert.That(dock.x, Is.EqualTo(edge - 960f - 8f).Within(0.001f));
	}

	[Test]
	public void HandlesNearTheViewerAreBiggerBrighterAndDrawnLast() {
		Assert.That(ViewportAxisGizmo_Math.HandleScale(1f), Is.GreaterThan(ViewportAxisGizmo_Math.HandleScale(0f)));
		Assert.That(ViewportAxisGizmo_Math.HandleAlpha(1f, true), Is.GreaterThan(ViewportAxisGizmo_Math.HandleAlpha(0f, true)));
		Assert.That(ViewportAxisGizmo_Math.HandleAlpha(1f, false), Is.LessThan(ViewportAxisGizmo_Math.HandleAlpha(1f, true)),
			"Negative axes stay dimmer than their labelled positive twin.");
		Assert.That(ViewportAxisGizmo_Math.DrawOrderKey(1f), Is.GreaterThan(ViewportAxisGizmo_Math.DrawOrderKey(0.5f)));
	}

	[Test]
	public void SnapPose_LooksBackAtThePivotFromTheClickedAxis() {
		var pivot = new Vector3(2f, 3f, -4f);
		foreach (Vector3 axis in ViewportAxisGizmo_Math.AxisDirections) {
			float distance = ViewportAxisGizmo_Math.SnapDistance(pivot + axis * 7f, pivot);
			Assert.That(distance, Is.EqualTo(7f).Within(0.001f), "Snapping keeps the current framing distance.");

			Vector3 pos = ViewportAxisGizmo_Math.CameraPositionForAxis(pivot, axis, distance);
			Quaternion rot = ViewportAxisGizmo_Math.CameraRotationForAxis(axis);
			Vector3 toPivot = (pivot - pos).normalized;
			Assert.That(Vector3.Dot(rot * Vector3.forward, toPivot), Is.EqualTo(1f).Within(0.001f),
				$"Camera snapped to {axis} must look back at the pivot.");
		}
	}

	[Test]
	public void SnapFraming_KeepsTheZoomInFrontOfTheCamera() {
		// Bounds center sits off to the side. Euclidean distance is the long "home" radius;
		// the zoom the user sees is the short depth along the view.
		Vector3 pivot = new Vector3(6f, 0f, 0f);
		Vector3 cam = new Vector3(0f, 2f, -1.25f);
		ViewportAxisGizmo_Math.ResolveSnapFraming(cam, Vector3.forward, pivot, out Vector3 framed, out float distance);

		float homeRadius = Vector3.Distance(cam, pivot);
		Assert.That(distance, Is.EqualTo(1.25f).Within(0.001f),
			"Axis snap must keep the current view depth, not fly back out to the bounds center.");
		Assert.That(distance, Is.LessThan(homeRadius - 1f));
		Assert.That(Vector3.Distance(framed, new Vector3(0f, 2f, 0f)), Is.LessThan(0.001f),
			"The look-at stays on the view ray so the snap does not recenter onto the bounds center.");

		Vector3 dest = ViewportAxisGizmo_Math.CameraPositionForAxis(framed, Vector3.right, distance);
		Assert.That(Vector3.Distance(dest, framed), Is.EqualTo(distance).Within(0.001f),
			"The snapped camera stays at the current zoom from the framed point.");
		Quaternion rot = ViewportAxisGizmo_Math.CameraRotationForAxis(Vector3.right);
		Assert.That(Vector3.Dot(rot * Vector3.forward, (framed - dest).normalized), Is.EqualTo(1f).Within(0.001f));
	}

	[Test]
	public void SnapFraming_LookingStraightAtThePivotKeepsThatDistance() {
		Vector3 pivot = new Vector3(2f, -1f, 4f);
		Vector3 cam = pivot + new Vector3(0f, 3f, -4f);
		Vector3 fwd = (pivot - cam).normalized;
		ViewportAxisGizmo_Math.ResolveSnapFraming(cam, fwd, pivot, out Vector3 framed, out float distance);
		Assert.That(distance, Is.EqualTo(Vector3.Distance(cam, pivot)).Within(0.001f));
		Assert.That(Vector3.Distance(framed, pivot), Is.LessThan(0.001f));
	}

	[Test]
	public void SnapFraming_FallsBackToThePivotWhenItIsBehindTheCamera() {
		Vector3 pivot = new Vector3(0f, 0f, -5f);
		Vector3 cam = Vector3.zero;
		ViewportAxisGizmo_Math.ResolveSnapFraming(cam, Vector3.forward, pivot, out Vector3 framed, out float distance);
		Assert.That(framed, Is.EqualTo(pivot));
		Assert.That(distance, Is.EqualTo(5f).Within(0.001f));
	}

	[Test]
	public void VerticalAxisFlightDoesNotUseAnUpVectorParallelToTheStick() {
		Assert.That(CameraFocus.PivotUpForFlight(Vector3.right), Is.EqualTo(Vector3.up),
			"Side-axis snaps keep world up.");
		Assert.That(CameraFocus.PivotUpForFlight(Vector3.up), Is.EqualTo(Vector3.forward),
			"Top view cannot LookAt with world up — that returns identity and parks the camera on the default front axis.");
		Assert.That(CameraFocus.PivotUpForFlight(Vector3.down), Is.EqualTo(Vector3.forward));
		Assert.That(Mathf.Abs(Vector3.Dot(CameraFocus.PivotUpForFlight(Vector3.up), Vector3.up)), Is.LessThan(0.01f));
	}

	[Test]
	public void LanternFramingDistanceUsesFovAndNeverGoesInfinite() {
		var bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
		float at60 = CameraFocus.FramingDistance(bounds, 60f);
		float at20 = CameraFocus.FramingDistance(bounds, 20f);
		Assert.That(at20, Is.GreaterThan(at60),
			"A tighter FOV must stand farther back so the mesh still fills the view.");
		Assert.That(float.IsFinite(CameraFocus.FramingDistance(bounds, 0f)), Is.True,
			"FOV 0 must not send the lantern fly to infinity (the authored home zoom).");
		Assert.That(CameraFocus.FramingDistance(bounds, 0f), Is.GreaterThan(0.2f));
	}

	[Test]
	public void ClickingTheAlignedAxisFlipsToTheOppositeSide() {
		foreach (Vector3 axis in ViewportAxisGizmo_Math.AxisDirections) {
			Quaternion rot = ViewportAxisGizmo_Math.CameraRotationForAxis(axis);
			Assert.That(ViewportAxisGizmo_Math.IsViewAlignedToAxis(rot, axis), Is.True,
				$"Snap pose for {axis} must count as aligned to that handle.");
			Assert.That(ViewportAxisGizmo_Math.IsViewAlignedToAxis(rot, -axis), Is.False,
				"The opposite handle is not aligned while looking from this side.");

			Vector3 flipped = ViewportAxisGizmo_Math.ResolveClickedSnapAxis(rot, axis);
			Assert.That(flipped, Is.EqualTo(-axis),
				"Blender gizmo: click the axis you are already on → opposite side.");

			Vector3 keep = ViewportAxisGizmo_Math.ResolveClickedSnapAxis(rot, -axis);
			Assert.That(keep, Is.EqualTo(-axis),
				"Clicking the opposite handle from an aligned view still snaps to that opposite side.");
		}

		Quaternion identity = Quaternion.identity; // looks down +Z, so aligned to -Z (camera at origin looking forward)
		Assert.That(ViewportAxisGizmo_Math.IsViewAlignedToAxis(identity, Vector3.back), Is.True,
			"Default Unity camera looks along +Z, which is the snap pose for the -Z handle.");
		Assert.That(ViewportAxisGizmo_Math.ResolveClickedSnapAxis(identity, Vector3.back), Is.EqualTo(Vector3.forward));
		Assert.That(ViewportAxisGizmo_Math.ResolveClickedSnapAxis(identity, Vector3.right), Is.EqualTo(Vector3.right),
			"A click on an axis you are not on must keep that axis.");
	}

	[Test]
	public void TopAndBottomViewsUseAZUpHintSoLookRotationStaysValid() {
		Assert.That(ViewportAxisGizmo_Math.UpHintForAxis(Vector3.up), Is.EqualTo(Vector3.forward));
		Assert.That(ViewportAxisGizmo_Math.UpHintForAxis(Vector3.down), Is.EqualTo(Vector3.back));
		Assert.That(ViewportAxisGizmo_Math.UpHintForAxis(Vector3.right), Is.EqualTo(Vector3.up));
	}

	#endregion

	#region widget

	static RectTransform NewHost() {
		var go = new GameObject("GizmoHost", typeof(RectTransform));
		var rt = go.GetComponent<RectTransform>();
		rt.sizeDelta = new Vector2(1280f, 720f);
		return rt;
	}

	[Test]
	public void BuildInto_DocksTopRightWithLanternCenterAndSixAxisHandles() {
		RectTransform host = NewHost();
		try {
			var spec = new ViewportAxisGizmo_Spec(120f, 16f, string.Empty, ViewportAxisGizmo_UI.OverviewCommandId);
			ViewportAxisGizmo_UI gizmo = ViewportAxisGizmo_UI.BuildInto(host, spec);
			Assert.That(gizmo, Is.Not.Null);

			RectTransform root = gizmo.RootRect;
			Assert.That(root.name, Is.EqualTo(ViewportAxisGizmo_UI.RootName));
			Assert.That(root.anchorMin, Is.EqualTo(new Vector2(1f, 1f)), "Gizmo anchors to the viewport's top-right corner.");
			Assert.That(root.anchorMax, Is.EqualTo(new Vector2(1f, 1f)));
			Assert.That(root.sizeDelta, Is.EqualTo(new Vector2(120f, 120f)));
			Assert.That(root.anchoredPosition, Is.EqualTo(new Vector2(-16f, -16f)));

			Assert.That(root.GetComponent<MainViewport_RaycastBlocker>(), Is.Not.Null,
				"Paint / orbit must not fire under the gizmo.");
			Assert.That(gizmo, Is.InstanceOf<UnityEngine.EventSystems.IBeginDragHandler>(),
				"Blender gizmo: LMB-drag the sphere must orbit, so the root must receive drag events.");
			Assert.That(gizmo, Is.InstanceOf<UnityEngine.EventSystems.IDragHandler>());
			Assert.That(gizmo, Is.InstanceOf<UnityEngine.EventSystems.IEndDragHandler>());
			var backdrop = root.Find(ViewportAxisGizmo_UI.BackdropName);
			Assert.That(backdrop, Is.Not.Null, "Soft circular plate behind the axes (not the lantern square badge).");
			Assert.That(backdrop.GetComponent<Image>().raycastTarget, Is.True);
			Assert.That(backdrop.GetComponent<Image>().sprite, Is.EqualTo(UiRuntimeSprites.CircleFilled));

			var center = root.Find(ViewportAxisGizmo_UI.CenterName);
			Assert.That(center, Is.Not.Null, "The lantern overview button lives in the middle of the gizmo.");
			Assert.That(center.GetComponent<Button>(), Is.Not.Null);
			var centerImg = center.GetComponent<Image>();
			Assert.That(centerImg.sprite, Is.Not.Null);
			Assert.That(centerImg.color, Is.EqualTo(ViewportAxisGizmo_UI.CenterGlyphTint),
				"Lantern stays the soft grey glyph — axis discs punch solid instead.");
			Assert.That(centerImg.color.a, Is.LessThan(1f));
			Assert.That(centerImg.alphaHitTestMinimumThreshold, Is.GreaterThan(0f),
				"Transparent lantern pixels must pass clicks through to the axis handle underneath.");

			int handles = 0;
			foreach (Transform child in root) {
				if (child.name.StartsWith(ViewportAxisGizmo_UI.HandlePrefix, StringComparison.Ordinal)) {
					handles++;
					Assert.That(child.GetComponent<Button>(), Is.Not.Null, $"{child.name} must be clickable to snap the view.");
				}
			}
			Assert.That(handles, Is.EqualTo(6), "+X/-X/+Y/-Y/+Z/-Z.");
			foreach (string label in new[] { "+X", "+Y", "+Z" }) {
				Assert.That(root.Find(ViewportAxisGizmo_UI.HandlePrefix + label), Is.Not.Null);
			}
		}
		finally {
			UnityEngine.Object.DestroyImmediate(host.gameObject);
		}
	}

	[Test]
	public void AxesBecomeSolidWhenHoveringLanternOrCollapsedOnCenter() {
		Assert.That(ViewportAxisGizmo_Math.IsCollapsedOntoCenter(Vector2.zero, 24f), Is.True);
		Assert.That(ViewportAxisGizmo_Math.IsCollapsedOntoCenter(new Vector2(40f, 0f), 24f), Is.False);

		var p = ViewportAxisGizmo_Palette.SpzDefault;
		Color softPlusX = p.HandleColor(true, 0.35f);
		Color solidPlusX = p.HandleColorSolid(true);
		Assert.That(solidPlusX.a, Is.EqualTo(1f));
		Assert.That(solidPlusX.a, Is.GreaterThan(softPlusX.a),
			"Solid reveal must be more opaque than a mid-depth soft handle.");

		string ui = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/ViewportAxisGizmo_UI.cs");
		Assert.That(ui, Does.Contain("CenterPointerRelay"));
		Assert.That(ui, Does.Contain("SetCenterPointerHover"));
		Assert.That(ui, Does.Contain("HandleColorSolid"));
		Assert.That(ui, Does.Contain("solidReveal"));

		RectTransform host = NewHost();
		try {
			ViewportAxisGizmo_UI gizmo = ViewportAxisGizmo_UI.BuildInto(host, ViewportAxisGizmo_Spec.Default);
			var centerImg = gizmo.RootRect.Find(ViewportAxisGizmo_UI.CenterName).GetComponent<Image>();
			var plusX = gizmo.RootRect.Find(ViewportAxisGizmo_UI.HandlePrefix + "+X").GetComponent<Image>();
			var minusZ = gizmo.RootRect.Find(ViewportAxisGizmo_UI.HandlePrefix + "-Z").GetComponent<Image>();

			gizmo.ApplyOrientation(Quaternion.identity);
			Assert.That(centerImg.color, Is.EqualTo(ViewportAxisGizmo_UI.CenterGlyphTint),
				"Lantern must stay soft even when ±Z park on it.");
			Assert.That(minusZ.color, Is.EqualTo(p.HandleColorSolid(false)),
				"A handle landed on the center must go solid so it stays readable under the soft lantern.");

			gizmo.ApplyOrientation(Quaternion.Euler(28f, 42f, 0f));
			Color softX = plusX.color;
			Assert.That(softX.a, Is.LessThan(1f),
				"Three-quarter view with no hover keeps depth-softened handles.");

			gizmo.SetCenterPointerHover(true);
			Assert.That(centerImg.color, Is.EqualTo(ViewportAxisGizmo_UI.CenterGlyphTint),
				"Hovering the lantern must NOT punch the lantern — only the other objects.");
			Assert.That(plusX.color, Is.EqualTo(p.HandleColorSolid(true)),
				"Hovering the lantern makes the axis discs solid.");
			gizmo.SetCenterPointerHover(false);
			Assert.That(plusX.color, Is.EqualTo(softX),
				"Leaving the lantern restores the soft depth-based handle colors.");
		}
		finally {
			UnityEngine.Object.DestroyImmediate(host.gameObject);
		}
	}

	[Test]
	public void ApplyOrientation_MovesHandlesAndSortsNearOnesOnTop() {
		RectTransform host = NewHost();
		try {
			ViewportAxisGizmo_UI gizmo = ViewportAxisGizmo_UI.BuildInto(host, ViewportAxisGizmo_Spec.Default);
			gizmo.ApplyOrientation(Quaternion.identity);

			RectTransform root = gizmo.RootRect;
			var plusX = (RectTransform)root.Find(ViewportAxisGizmo_UI.HandlePrefix + "+X");
			var minusX = (RectTransform)root.Find(ViewportAxisGizmo_UI.HandlePrefix + "-X");
			var minusZ = (RectTransform)root.Find(ViewportAxisGizmo_UI.HandlePrefix + "-Z");
			var plusZ = (RectTransform)root.Find(ViewportAxisGizmo_UI.HandlePrefix + "+Z");

			Assert.That(plusX.anchoredPosition.x, Is.GreaterThan(0f));
			Assert.That(minusX.anchoredPosition.x, Is.LessThan(0f));
			Assert.That(minusZ.GetSiblingIndex(), Is.GreaterThan(plusZ.GetSiblingIndex()),
				"-Z faces the default camera, so it must draw over the axis pointing away.");

			// Yaw 90°: the camera now looks down +X, so the X handles collapse onto the center and -X is the near one.
			gizmo.ApplyOrientation(Quaternion.Euler(0f, 90f, 0f));
			Assert.That(Mathf.Abs(plusX.anchoredPosition.x), Is.LessThan(1f));
			Assert.That(minusX.GetSiblingIndex(), Is.GreaterThan(plusX.GetSiblingIndex()));
		}
		finally {
			UnityEngine.Object.DestroyImmediate(host.gameObject);
		}
	}

	[Test]
	public void LanternStaysOnTopOfTheHandleThatCollapsesOntoTheCenter() {
		RectTransform host = NewHost();
		try {
			ViewportAxisGizmo_UI gizmo = ViewportAxisGizmo_UI.BuildInto(host, ViewportAxisGizmo_Spec.Default);
			RectTransform root = gizmo.RootRect;
			var center = (RectTransform)root.Find(ViewportAxisGizmo_UI.CenterName);
			var minusZ = (RectTransform)root.Find(ViewportAxisGizmo_UI.HandlePrefix + "-Z");

			// Default front view: -Z faces the camera and projects onto the gizmo center, right over the lantern.
			gizmo.ApplyOrientation(Quaternion.identity);
			Assert.That(minusZ.anchoredPosition.magnitude, Is.LessThan(1f));
			Assert.That(center.GetSiblingIndex(), Is.GreaterThan(minusZ.GetSiblingIndex()),
				"The lantern must stay clickable and visible instead of being covered by the collapsed handle.");

			gizmo.ApplyOrientation(Quaternion.Euler(35f, 140f, 0f));
			Assert.That(center.GetSiblingIndex(), Is.EqualTo(root.childCount - 1),
				"Every orientation pass must leave the lantern as the topmost sibling.");
		}
		finally {
			UnityEngine.Object.DestroyImmediate(host.gameObject);
		}
	}

	[Test]
	public void TryAttachIsIdempotentAndTeardownRemovesTheWidget() {
		RectTransform host = NewHost();
		try {
			ViewportAxisGizmo_UI.BuildInto(host, ViewportAxisGizmo_Spec.Default);
			ViewportAxisGizmo_UI found = ViewportAxisGizmo_UI.FindUnder(host);
			Assert.That(found, Is.Not.Null);

			var respec = new ViewportAxisGizmo_Spec(150f, 24f, string.Empty, ViewportAxisGizmo_UI.OverviewCommandId);
			found.ApplySpec(respec);
			Assert.That(found.RootRect.sizeDelta, Is.EqualTo(new Vector2(150f, 150f)));
			Assert.That(host.GetComponentsInChildren<ViewportAxisGizmo_UI>(true).Length, Is.EqualTo(1),
				"Re-attaching must refresh the existing gizmo, not stack a second one.");

			ViewportAxisGizmo_UI.TeardownAllForAddonDisabled();
			Assert.That(ViewportAxisGizmo_UI.FindUnder(host), Is.Null, "Disabling the add-on removes the gizmo.");
		}
		finally {
			UnityEngine.Object.DestroyImmediate(host.gameObject);
		}
	}

	[Test]
	public void GizmoMovesToTheRealViewportRectInsteadOfDuplicating() {
		RectTransform early = NewHost();
		RectTransform inner = NewHost();
		try {
			// Attach that happened before the inner aspect-fitted rect existed.
			var spec = new ViewportAxisGizmo_Spec(120f, 16f, string.Empty, ViewportAxisGizmo_UI.OverviewCommandId);
			ViewportAxisGizmo_UI gizmo = ViewportAxisGizmo_UI.BuildInto(early, spec);

			Assert.That(gizmo.EnsureHostedUnder(inner), Is.True, "The widget must follow the viewport rect it belongs on.");
			Assert.That(gizmo.RootRect.parent, Is.EqualTo((Transform)inner));
			Assert.That(early.GetComponentsInChildren<ViewportAxisGizmo_UI>(true).Length, Is.EqualTo(0),
				"No stale copy may stay behind on the old rect.");
			Assert.That(inner.GetComponentsInChildren<ViewportAxisGizmo_UI>(true).Length, Is.EqualTo(1));
			Assert.That(gizmo.RootRect.anchorMin, Is.EqualTo(new Vector2(1f, 1f)), "Re-hosting re-applies the corner dock.");
			Assert.That(gizmo.RootRect.anchoredPosition, Is.EqualTo(new Vector2(-16f, -16f)));

			Assert.That(gizmo.EnsureHostedUnder(inner), Is.False, "Steady state must not touch the hierarchy.");
			Assert.That(gizmo.EnsureHostedUnder(null), Is.False, "A missing viewport must not orphan the widget.");
			Assert.That(ViewportAxisGizmo_UI.FindAnyLiveGizmo(), Is.EqualTo(gizmo),
				"Attach reuses the live widget wherever it is parented, so it cannot build a second one.");
		}
		finally {
			UnityEngine.Object.DestroyImmediate(early.gameObject);
			UnityEngine.Object.DestroyImmediate(inner.gameObject);
		}
	}

	[Test]
	public void RetiredGizmoIsNeverHandedBackWhileItsDestroyIsStillPending() {
		RectTransform host = NewHost();
		try {
			ViewportAxisGizmo_UI gizmo = ViewportAxisGizmo_UI.BuildInto(host, ViewportAxisGizmo_Spec.Default);
			gizmo.MarkTornDown();

			Assert.That(ViewportAxisGizmo_UI.FindAnyLiveGizmo(), Is.Null,
				"A re-enable in the same frame must build a fresh widget, not refresh the dying one.");
			Assert.That(ViewportAxisGizmo_UI.FindUnder(host), Is.Null);
			Assert.That(ViewportAxisGizmo_UI.IsAnyMountedGizmo(), Is.False);
			Assert.That(gizmo.gameObject.activeSelf, Is.False);

			gizmo.RefreshFromCamera();
			Assert.That(gizmo.EnsureHostedUnder(host), Is.False,
				"The retired widget must not parent itself back onto the viewport for its last frame.");
			Assert.That(gizmo.RootRect.parent, Is.Null);
			UnityEngine.Object.DestroyImmediate(gizmo.gameObject);
		}
		finally {
			UnityEngine.Object.DestroyImmediate(host.gameObject);
		}
	}

	[Test]
	public void SpecClampsSizeAndDefaultsTheCenterCommand() {
		var tiny = new ViewportAxisGizmo_Spec(1f, -5f, null, null);
		Assert.That(tiny.SizePx, Is.InRange(64f, 240f));
		Assert.That(tiny.MarginPx, Is.GreaterThanOrEqualTo(0f));
		Assert.That(tiny.CenterCommandId, Is.EqualTo(ViewportAxisGizmo_UI.OverviewCommandId));
		Assert.That(new ViewportAxisGizmo_Spec(9999f, 0f, null, "custom").SizePx, Is.LessThanOrEqualTo(240f));
	}

	#endregion

	[Test]
	public void OverviewFramesTheWholeSceneAndFailsHonestlyWhenEmpty() {
		Assert.That(ViewportAxisGizmo_CameraOps.HasSomethingToFrame(), Is.False,
			"EditMode has no ModelsHandler_3D, so the lantern must know there is nothing to frame.");

		string ops = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/ViewportAxisGizmo_CameraOps.cs");
		Assert.That(ops, Does.Contain("HasSomethingToFrame()"),
			"TryOverview must check the scene before claiming success.");
		Assert.That(ops, Does.Contain("Nothing loaded to frame"),
			"The lantern click must tell the user why overview did nothing.");
		Assert.That(ops, Does.Contain("return focus.Frame_Bounds_maybe"),
			"TryOverview success must be the fly actually starting, not a leftover true after a silent no-op.");
		Assert.That(ops, Does.Contain("GetTotalBounds_ofAllMeshes"),
			"Overview must frame every loaded mesh (whole scene), not selectedMeshes only.");
		Assert.That(ops, Does.Contain("TryGetNavigationLockedCamera"),
			"Multiview: mid-orbit the gizmo must ride the nav lock, not the corner under the cursor.");
		Assert.That(ops, Does.Contain("_curr_viewCamera"),
			"Corner-docked gizmo must drive the marked-current camera, not NearestToCursor (rightmost-column bias).");
		Assert.That(ops, Does.Not.Contain("NearestToCursor()"),
			"Idle gizmo clicks must not Voronoi the cursor — the cursor is always over the top-right chrome.");
	}

	[Test]
	public void MultiviewNavLockPromotesCurrentViewCamera() {
		string mgr = ReadRepo("Assets/_gm/Features/Camera/UserCameras_MGR.cs");
		Assert.That(mgr, Does.Contain("SetCurrViewCamera(cameraIndex)"),
			"LockNavigationCamera must promote the locked column to current so the gizmo survives after orbit ends.");
	}

	[Test]
	public void ForcedOverviewDoesNotDropOnModifiersOrNullDimensionMode() {
		string focus = ReadRepo("Assets/_gm/Features/Camera/Navigation/CameraFocus.cs");
		int method = focus.IndexOf("public bool Frame_Bounds_maybe(", StringComparison.Ordinal);
		Assert.That(method, Is.GreaterThan(0));
		string body = focus.Substring(method, Math.Min(1800, focus.Length - method));
		Assert.That(body, Does.Contain("if(!forceTheFocus){"),
			"Lantern forceTheFocus must skip F-key / Ctrl / Shift gates that are meant for the keyboard shortcut.");
		Assert.That(body, Does.Contain("dim != null"),
			"IsGizmoUsable treats a missing DimensionMode as usable — Frame_Bounds must not NRE on instance.");
		Assert.That(body, Does.Contain("Coroutines_MGR.instance == null"),
			"Overview must not NRE if the coroutine host is not in the scene yet.");

		int restore = focus.IndexOf("public bool Restore_CameraPlacement(", StringComparison.Ordinal);
		Assert.That(restore, Is.GreaterThan(0));
		string restoreBody = focus.Substring(restore, Math.Min(1100, focus.Length - restore));
		Assert.That(restoreBody, Does.Contain("return false"),
			"Restore must report failure so axis snap cannot claim success after a silent no-op.");
		Assert.That(restoreBody, Does.Contain("Coroutines_MGR.instance == null"),
			"Axis snap uses Restore_CameraPlacement — a missing coroutine host must no-op, not NRE.");
		Assert.That(restoreBody, Does.Contain("_tempPivot == null"),
			"Restore must not NRE if Awake has not created the selfie-stick yet.");

		int fly = focus.IndexOf("bool FlyToFrameBounds(", StringComparison.Ordinal);
		Assert.That(fly, Is.GreaterThan(0));
		string flyBody = focus.Substring(fly, Math.Min(1600, focus.Length - fly));
		Assert.That(flyBody, Does.Contain("PivotUpForFlight(pivotToCamera_dir)"),
			"F / lantern destination rotation must use the same vertical up hint as the selfie-stick LookAt.");
		Assert.That(flyBody, Does.Contain("_tempPivot == null"),
			"Lantern/F fly must not start a selfie-stick lerp before Awake created the temp pivot.");

		int lerp = focus.IndexOf("IEnumerator LerpFlyCamera_crtn(", StringComparison.Ordinal);
		Assert.That(lerp, Is.GreaterThan(0));
		string lerpBody = focus.Substring(lerp, Math.Min(1600, focus.Length - lerp));
		Assert.That(lerpBody, Does.Contain("skip_and_onlyDoEvent"), "Import-at-boot still dispatches the focus event.");
		int skip = lerpBody.IndexOf("if(skip_and_onlyDoEvent)", StringComparison.Ordinal);
		Assert.That(skip, Is.GreaterThan(0));
		string skipBody = lerpBody.Substring(skip, Math.Min(280, lerpBody.Length - skip));
		Assert.That(skipBody, Does.Contain("_lerpFlyCamera_crtn = null"),
			"skip-only focus must clear isFlyingCamera; yield break alone leaves Restore/F-key blocked.");
		Assert.That(lerpBody, Does.Contain("dur < 0.01f"),
			"A zero restoration duration must not divide unscaledTime by 0 and never release isFlyingCamera.");
		Assert.That(focus, Does.Contain("elapsed01 >= 1f"),
			"The fly must end when elapsed time passes the duration — float == 1 never hits and isFlyingCamera stays true.");
		Assert.That(focus, Does.Contain("FramingDistance("),
			"F / lantern must not teleport the camera to +Z just to compute a FOV distance.");
		int editMode = focus.IndexOf("void OnStartEditMode_MultiView(", StringComparison.Ordinal);
		Assert.That(editMode, Is.GreaterThan(0));
		string editBody = focus.Substring(editMode, Math.Min(700, focus.Length - editMode));
		Assert.That(editBody, Does.Contain("if (_tempPivot == null)"),
			"Multiview reparent during a fly must not NRE if the selfie-stick is already gone.");

		int focusSel = focus.IndexOf("public void Focus_Selection_maybe(", StringComparison.Ordinal);
		Assert.That(focusSel, Is.GreaterThan(0));
		string focusSelBody = focus.Substring(focusSel, Math.Min(2200, focus.Length - focusSel));
		Assert.That(focusSelBody, Does.Contain("if(!forceTheFocus){"),
			"Import forceTheFocus must skip F-key / Ctrl / Shift the same way the lantern does.");
		Assert.That(focusSelBody, Does.Contain("dimSel != null"),
			"F-key must not NRE when DimensionMode is not in the scene (same contract as Frame_Bounds_maybe).");
		Assert.That(focusSelBody, Does.Contain("ModelsHandler_3D.instance == null"),
			"F-key must not NRE while models are still loading.");
	}

	[Test]
	public void AxisSnapPivotFallsBackToWholeSceneWhenNothingSelected() {
		string ops = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/ViewportAxisGizmo_CameraOps.cs");
		Assert.That(ops, Does.Contain("GetTotalBounds_ofSelectedMeshes"),
			"Axis snap should prefer the selection pivot when something is selected.");
		Assert.That(ops, Does.Contain("GetTotalBounds_ofAllMeshes"),
			"With nothing selected, snap must orbit the loaded scene — not silent world origin.");
		Assert.That(ops, Does.Contain("ResolveSnapFraming"),
			"Axis snap must keep the current view depth, not the straight-line distance that recenters onto a home radius.");
		Assert.That(ops, Does.Contain("return focus.Restore_CameraPlacement"),
			"TrySnapToAxis success must be Restore actually starting, not a leftover true after a silent no-op.");
		Assert.That(ops, Does.Contain("Coroutines_MGR.instance == null"),
			"TrySnapToAxis must not report success when Restore_CameraPlacement will no-op.");
		Assert.That(ViewportAxisGizmo_CameraOps.ResolvePivot(), Is.EqualTo(Vector3.zero),
			"EditMode has no models; pivot stays at origin without inventing a bounds center.");
	}

	[Test]
	public void GizmoClickAndDragMatchBlenderNavigationGizmo() {
		string ops = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/ViewportAxisGizmo_CameraOps.cs");
		Assert.That(ops, Does.Contain("ResolveClickedSnapAxis"),
			"Axis click must flip when already aligned (Blender: click same axis → opposite side).");
		Assert.That(ops, Does.Contain("BeginGizmoOrbit"),
			"LMB drag on the sphere must start an orbit, not fall through to paint.");
		Assert.That(ops, Does.Contain("TryOrbitByScreenDelta"));
		Assert.That(ops, Does.Contain("InterruptCurrentFly"),
			"Starting a gizmo orbit mid-snap must abort the lerp or the camera fights itself.");
		Assert.That(ops, Does.Contain("StopCurrentOrbitIfAny"),
			"Gizmo stealIfHeldByOther must also stop Alt+LMB or both turntables fight on the same transform.");
		Assert.That(ops, Does.Contain("AbortConflictingNavGestures"),
			"Axis click and lantern frame must abort orbit/pan/fly, not only gizmo-sphere drag.");
		Assert.That(ops, Does.Contain("StopCurrentPanIfAny"));
		Assert.That(ops, Does.Contain("StopCurrentMoveIfAny"));
		Assert.That(ops, Does.Contain("ApplyTurntableDeltaPixels"),
			"Gizmo orbit must reuse the same turntable as Alt+LMB.");

		string ui = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/ViewportAxisGizmo_UI.cs");
		Assert.That(ui, Does.Contain("IBeginDragHandler"));
		Assert.That(ui, Does.Contain("ICancelHandler"),
			"A cancelled pointer (overlay / focus loss) must drop the gizmo nav lock, not only OnEndDrag.");
		Assert.That(ui, Does.Contain("eligibleForClick = false"),
			"A drag must not also fire the axis/lantern Button onClick.");
		Assert.That(ui, Does.Contain("EndGizmoOrbitIfArmed"));
		Assert.That(ui, Does.Contain("void OnDisable()"),
			"Disabling the widget (UV hide / teardown SetActive) must drop the nav lock before Destroy runs.");
		int refresh = ui.IndexOf("public void RefreshFromCamera()", StringComparison.Ordinal);
		Assert.That(refresh, Is.GreaterThan(0));
		string refreshBody = ui.Substring(refresh, Math.Min(2200, ui.Length - refresh));
		Assert.That(refreshBody, Does.Contain("EndGizmoOrbitIfArmed()"),
			"Switching off 3D nav mid-gizmo-drag must release the camera lock, not only hide the chrome.");
		int tear = ui.IndexOf("public void MarkTornDown()", StringComparison.Ordinal);
		Assert.That(tear, Is.GreaterThan(0));
		string tearBody = ui.Substring(tear, Math.Min(500, ui.Length - tear));
		Assert.That(tearBody, Does.Contain("EndGizmoOrbitIfArmed()"),
			"Add-on disable must drop the orbit lock immediately, not wait for delayed Destroy.");

		string focus = ReadRepo("Assets/_gm/Features/Camera/Navigation/CameraFocus.cs");
		Assert.That(focus, Does.Contain("public void InterruptCurrentFly()"));

		string orbit = ReadRepo("Assets/_gm/Features/Camera/Navigation/CameraOrbit.cs");
		Assert.That(orbit, Does.Contain("if (_tempPivot == null)"),
			"Alt+Ctrl face-snap must not NRE if the orbit selfie-stick has not been created yet.");
		Assert.That(orbit, Does.Contain("Destroy(_tempPivot.gameObject)"),
			"Orbit temp pivot must not leak when the view camera is destroyed.");
	}

	[Test]
	public void TurntableOrbitYawKeepsLookingAtPivot() {
		var go = new GameObject("GizmoOrbitCam");
		try {
			go.transform.position = new Vector3(0f, 0f, -5f);
			go.transform.LookAt(Vector3.zero);
			Vector3 before = go.transform.position;
			CameraOrbit.ApplyTurntableDeltaNormalized(go.transform, Vector3.zero, new Vector2(0.08f, 0f), 300f);
			Assert.That(go.transform.position.y, Is.EqualTo(before.y).Within(0.001f),
				"Yaw around world up must not lift the camera.");
			Assert.That((go.transform.position - before).sqrMagnitude, Is.GreaterThan(0.0001f),
				"A non-zero delta must actually orbit.");
			Assert.That(Vector3.Dot(go.transform.forward, -go.transform.position.normalized), Is.GreaterThan(0.99f),
				"Turntable must keep the camera looking at the pivot.");
		}
		finally {
			UnityEngine.Object.DestroyImmediate(go);
		}
	}

	[Test]
	public void IdleViewDoesNoPerFrameWorkButSizeChangesReproject() {
		RectTransform host = NewHost();
		try {
			ViewportAxisGizmo_UI gizmo = ViewportAxisGizmo_UI.BuildInto(host, ViewportAxisGizmo_Spec.Default);
			var rotation = Quaternion.Euler(20f, 55f, 0f);

			Assert.That(gizmo.ApplyOrientation(rotation), Is.True, "First pass for a new rotation must project.");
			Assert.That(gizmo.ApplyOrientation(rotation), Is.False,
				"A static camera must not re-sort the canvas hierarchy or re-generate TMP meshes every frame.");
			Assert.That(gizmo.ApplyOrientation(Quaternion.Euler(20f, 55.005f, 0f)), Is.False,
				"Sub-pixel jitter must not churn the hierarchy either.");
			Assert.That(gizmo.ApplyOrientation(Quaternion.Euler(20f, 70f, 0f)), Is.True,
				"A real orbit must still re-project.");

			// Theme silo: an idle camera must still scrub spilled tints back to authored axis RGB.
			var xHandle = gizmo.RootRect.Find(ViewportAxisGizmo_UI.HandlePrefix + "+X");
			Assert.That(xHandle, Is.Not.Null);
			var xImg = xHandle.GetComponent<Image>();
			Color authored = xImg.color;
			xImg.color = Color.magenta;
			Assert.That(gizmo.ApplyOrientation(Quaternion.Euler(20f, 70f, 0f)), Is.False,
				"Same rotation stays idle for layout, but…");
			Assert.That(xImg.color, Is.EqualTo(authored),
				"…authored axis colors must be reasserted so Nomad/BoundChrome spill cannot stick.");

			gizmo.ApplySpec(new ViewportAxisGizmo_Spec(200f, 20f, string.Empty, null));
			Assert.That(gizmo.ApplyOrientation(Quaternion.Euler(20f, 70f, 0f)), Is.True,
				"A resize changes the orbit radius, so the cached projection must be discarded.");

			var center = (RectTransform)gizmo.RootRect.Find(ViewportAxisGizmo_UI.CenterName);
			Assert.That(center.GetSiblingIndex(), Is.EqualTo(gizmo.RootRect.childCount - 1),
				"Skipping redundant re-sorts must not lose the lantern-on-top rule.");
		}
		finally {
			UnityEngine.Object.DestroyImmediate(host.gameObject);
		}
	}

	[Test]
	public void SnapRecordsAUsableFovAndRetargetsAnInFlightCameraMove() {
		Assert.That(ViewportAxisGizmo_CameraOps.ResolveFov(null), Is.InRange(1f, 179f),
			"A snap POV must never carry the -1 sentinel that ViewCamera_FOV starts with.");

		string ops = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/ViewportAxisGizmo_CameraOps.cs");
		Assert.That(ops, Does.Contain("interruptCurrentFly: true"),
			"A second axis click during the fly animation must retarget instead of being silently dropped.");
		Assert.That(ops, Does.Contain("ResolveFov(cam)"));

		string focus = ReadRepo("Assets/_gm/Features/Camera/Navigation/CameraFocus.cs");
		Assert.That(focus, Does.Contain("bool interruptCurrentFly=false"),
			"Existing POV-restore callers must keep the old drop-if-busy behaviour by default.");
		Assert.That(focus, Does.Contain("public bool isFlyingCamera"));

		string fov = ReadRepo("Assets/_gm/Features/Camera/View/ViewCamera_FOV.cs");
		Assert.That(fov, Does.Contain("Coroutines_MGR.instance == null"),
			"POV FOV restore rides the same fly duration — a missing coroutine host must no-op, not NRE.");
		Assert.That(fov, Does.Contain("elapsed01 >= 1f"));
		Assert.That(fov, Does.Contain("_viewCamera.myCamera == null"),
			"SetFieldOfView is called from Restore_FOV_crtn while the view camera may already be gone.");
	}

	#region rpc + add-on wiring

	[Test]
	public void RelativeCenterIconResolvesInsideStreamingAssets() {
		string resolved = ViewportAxisGizmo_AddonBridge.ResolveIconPath("Addons/ViewportAxisGizmoSPZ/lantern.png");
		Assert.That(resolved, Does.StartWith(Application.streamingAssetsPath));
		Assert.That(File.Exists(resolved), Is.True, "The shipped lantern must resolve when given the StreamingAssets-relative path.");
		Assert.That(ViewportAxisGizmo_AddonBridge.ResolveIconPath(null),
			Is.EqualTo(ViewportAxisGizmo_AddonBridge.DefaultCenterIconPath));
	}

	[Test]
	public void ReattachWithANewCenterIconUpdatesTheLanternSprite() {
		RectTransform host = NewHost();
		try {
			var first = new ViewportAxisGizmo_Spec(104f, 8f, ViewportAxisGizmo_AddonBridge.DefaultCenterIconPath, null);
			ViewportAxisGizmo_UI gizmo = ViewportAxisGizmo_UI.BuildInto(host, first);
			var centerImg = gizmo.RootRect.Find(ViewportAxisGizmo_UI.CenterName).GetComponent<Image>();
			Sprite firstSprite = centerImg.sprite;
			Assert.That(firstSprite, Is.Not.Null);

			string missing = Path.Combine(Application.streamingAssetsPath, "Addons", "ViewportAxisGizmoSPZ", "does-not-exist.png");
			gizmo.ApplySpec(new ViewportAxisGizmo_Spec(104f, 8f, missing, null));
			Assert.That(centerImg.sprite, Is.Not.Null);
			Assert.That(centerImg.sprite, Is.Not.EqualTo(firstSprite),
				"A re-attach with a different center_icon must refresh the lantern, not keep the first sprite.");
			Assert.That(centerImg.sprite, Is.EqualTo(UiRuntimeSprites.GetLineIcon(StudioLineIcon.Bullseye)),
				"A missing icon must fall back to the line icon instead of leaving a stale lantern.");

			gizmo.ApplySpec(new ViewportAxisGizmo_Spec(104f, 8f, missing, null));
			Assert.That(centerImg.sprite, Is.EqualTo(UiRuntimeSprites.GetLineIcon(StudioLineIcon.Bullseye)),
				"Repeating the same path must be a no-op, not thrash the sprite.");
		}
		finally {
			UnityEngine.Object.DestroyImmediate(host.gameObject);
		}
	}

	[Test]
	public void BareLanternFilenameResolvesInsideTheAddonFolder() {
		// Python docs say relative names resolve inside the add-on folder; a bare filename must not silently
		// look under StreamingAssets root and then fall back to the Bullseye line icon.
		string resolved = ViewportAxisGizmo_AddonBridge.ResolveIconPath("lantern.png");
		Assert.That(resolved, Is.EqualTo(ViewportAxisGizmo_AddonBridge.DefaultCenterIconPath));
		Assert.That(File.Exists(resolved), Is.True);
	}

	[Test]
	public void DomainReloadOffClearsAndDestroysCachedLanternTextures() {
		string src = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/ViewportAxisGizmo_UI.cs");
		int reset = src.IndexOf("static void ResetStatics()", StringComparison.Ordinal);
		Assert.That(reset, Is.GreaterThan(0));
		string body = src.Substring(reset, Math.Min(900, src.Length - reset));
		Assert.That(body, Does.Contain("CenterSpriteCache"));
		Assert.That(body, Does.Contain("Destroy(kvp.Value)"),
			"Domain-reload-off Play Mode must Destroy cached sprites, not only drop the dictionary entries.");
		Assert.That(body, Does.Contain("Destroy(tex)"),
			"The Texture2D behind each lantern sprite must be released too.");
	}

	[Test]
	public void ThemeSilo_GizmoGatesNomadAndRestoresSpzPalette() {
		string src = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/ViewportAxisGizmo_UI.cs");
		Assert.That(src, Does.Contain("ShouldRecolorBoundChrome"),
			"Nomad restyle must gate on ShouldRecolorBoundChrome.");
		Assert.That(src, Does.Contain("RestoreBoundChromeUnder(_root)"),
			"Leave / Restore SPZ must unwind BoundChrome under the gizmo root.");
		Assert.That(src, Does.Contain("ApplyBoundChromeIconTint"),
			"Lantern glyph must use IconTint (no SolidSquare flatten).");
		Assert.That(src, Does.Contain("ApplyBoundChromeTmp"),
			"Axis letter labels get Nomad Roboto/color behind the gate without strip tracking.");
		Assert.That(src, Does.Not.Contain("ApplyBoundChromeCompactToolLabelTmp"),
			"CompactToolLabel replaces Bold with UpperCase — wrong for single-letter axis discs.");
		Assert.That(src, Does.Contain("ViewportAxisGizmo_Palette.SpzDefault"),
			"Builtin leave must reassert the authored SPZ cool-grey palette.");
		Assert.That(src, Does.Not.Contain("ApplyBoundChromeSelectable"),
			"Circular handles must not go through SolidSquare selectable chrome.");
		Assert.That(src, Does.Contain("ReassertAuthoredAxisColors"),
			"Idle ApplyOrientation must scrub spilled tints without hierarchy/TMP churn.");
	}

	[Test]
	public void SpzDefaultPaletteIsCoolGreyNotBlenderPrimaryRgb() {
		var p = ViewportAxisGizmo_Palette.SpzDefault;
		Assert.That(p.Backdrop.a, Is.GreaterThan(0.2f).And.LessThan(0.7f),
			"Soft circular plate stays translucent charcoal glass.");
		Assert.That(p.FacingAccent.b, Is.GreaterThan(p.FacingAccent.r),
			"SPZ facing cue is sky-blue accent, not a red Blender +X ball.");
		Assert.That(Vector3.Distance(
				new Vector3(p.PositiveIdle.r, p.PositiveIdle.g, p.PositiveIdle.b),
				new Vector3(p.NegativeIdle.r, p.NegativeIdle.g, p.NegativeIdle.b)),
			Is.LessThan(0.35f),
			"Axis identity is letter labels — fills stay in one cool-grey family.");
		Color near = p.HandleColor(true, 1f);
		Color far = p.HandleColor(true, 0f);
		Assert.That(near.b, Is.GreaterThan(far.b),
			"Handles nearer the viewer pick up the sky accent.");
	}

	[Test]
	public void NomadPaletteUsesGoldAccentAndWarmLantern() {
		var tokens = new SpzUiThemeOps.ThemeTokens {
			panelBg = new Color(0.12f, 0.12f, 0.14f, 0.95f),
			controlBg = new Color(0.16f, 0.16f, 0.18f, 1f),
			fieldBg = new Color(0.07f, 0.07f, 0.09f, 1f),
			accent = new Color(0.95f, 0.79f, 0.31f, 1f), // #F2CA50
			textPrimary = new Color(0.89f, 0.89f, 0.91f, 1f),
			textMuted = new Color(0.82f, 0.77f, 0.69f, 1f),
			border = new Color(0.6f, 0.56f, 0.49f, 0.4f),
			iconTint = new Color(0.82f, 0.77f, 0.69f, 1f),
		};
		var p = ViewportAxisGizmo_Palette.FromThemeTokens(tokens);
		Assert.That(p.FacingAccent.r, Is.GreaterThan(p.FacingAccent.b),
			"Nomad facing cue is gold, not SPZ sky blue.");
		Assert.That(p.CenterTint.r, Is.GreaterThan(0.5f),
			"Nomad lantern picks up warm sand/gold from iconTint×accent.");
	}

	[Test]
	public void LanternLoadConvertsOpaqueBadgeToTintableMonoGlyph() {
		string src = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/ViewportAxisGizmo_UI.cs");
		Assert.That(src, Does.Contain("ConvertToTintableMonoGlyph"),
			"Shipped lantern.png is a full-color opaque square — load must strip it to a white+alpha silhouette.");
		Assert.That(src, Does.Contain("CenterGlyphTint"),
			"Center image must multiply a soft grey translucent tint.");
		Assert.That(src, Does.Contain("v2-circle-mask"),
			"Cache version must invalidate old square-bracket conversions.");

		var tex = new Texture2D(8, 8, TextureFormat.RGBA32, false);
		try {
			// Navy square badge with bright “lantern” blob in the middle + bright corner brackets
			// (the ugly square frame the user asked to remove — must die under the circle mask).
			Color navy = new Color(0.05f, 0.08f, 0.20f, 1f);
			Color ink = new Color(0.95f, 0.70f, 0.20f, 1f);
			Color bracket = new Color(0.90f, 0.92f, 0.95f, 1f);
			for (int y = 0; y < 8; y++) {
				for (int x = 0; x < 8; x++) {
					bool mid = x >= 3 && x <= 4 && y >= 3 && y <= 4;
					bool cornerBracket = (x <= 1 && y <= 1) || (x >= 6 && y <= 1) || (x <= 1 && y >= 6) || (x >= 6 && y >= 6);
					tex.SetPixel(x, y, mid ? ink : (cornerBracket ? bracket : navy));
				}
			}
			tex.Apply();
			ViewportAxisGizmo_UI.ConvertToTintableMonoGlyph(tex);
			Color corner = tex.GetPixel(0, 0);
			Color midPx = tex.GetPixel(3, 3);
			Assert.That(corner.a, Is.LessThan(0.08f),
				"Corner brackets / square frame outside the circle must be fully masked out.");
			Assert.That(midPx.a, Is.GreaterThan(0.5f), "Round lantern body must keep ink alpha.");
			Assert.That(midPx.r, Is.EqualTo(1f).Within(0.01f), "RGB must be white so grey Image tint multiplies cleanly.");
		}
		finally {
			UnityEngine.Object.DestroyImmediate(tex);
		}
	}

	[Test]
	public void RefreshOnlyTouchesCanvasGroupWhenUsableStateFlips() {
		string src = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/ViewportAxisGizmo_UI.cs");
		int refresh = src.IndexOf("public void RefreshFromCamera()", StringComparison.Ordinal);
		Assert.That(refresh, Is.GreaterThan(0));
		string body = src.Substring(refresh, Math.Min(1400, src.Length - refresh));
		Assert.That(body, Does.Contain("Mathf.Approximately(_canvasGroup.alpha, wantedAlpha)"));
		Assert.That(body, Does.Contain("ApplyCornerDock(_spec.MarginPx)"),
			"Aspect fit moves the inner rect every frame — the corner dock must be re-applied.");
		Assert.That(body, Does.Contain("SetAsLastSibling()"),
			"Stay above MainViewport_UI_EventListener so axis/lantern clicks reach the buttons.");

		int dock = src.IndexOf("void ApplyCornerDock(float marginPx)", StringComparison.Ordinal);
		Assert.That(dock, Is.GreaterThan(0));
		string dockBody = src.Substring(dock, Math.Min(2200, src.Length - dock));
		Assert.That(dockBody, Does.Contain("if (_root.anchoredPosition != wanted)"),
			"Idle aspect-fit must not rewrite anchoredPosition every frame when the corner did not move.");
		Assert.That(dockBody, Does.Contain("TryGetRightDockOverlayInnerEdgeWorld"),
			"OPEN RIGHT overlay must re-pin the gizmo to the leftover 3D picture, not the covered inner corner.");
		Assert.That(dockBody, Does.Contain("CornerDockAnchoredPosition"),
			"Overlay vs inner-image clamp lives in the pure helper so HIDE RIGHT restores the image corner.");
	}

	[Test]
	public void GizmoParentsToMainViewportChromeNotTheSizeReference() {
		string src = ReadRepo("Assets/_gm/Features/Viewport/Main Viewport/ViewportAxisGizmo_UI.cs");
		int resolve = src.IndexOf("public static RectTransform ResolveViewportParent()", StringComparison.Ordinal);
		int dock = src.IndexOf("public static RectTransform ResolveDockReference()", StringComparison.Ordinal);
		Assert.That(resolve, Is.GreaterThan(0));
		Assert.That(dock, Is.GreaterThan(resolve));
		string parentBody = src.Substring(resolve, dock - resolve);
		Assert.That(parentBody, Does.Contain("mainViewportRect"));
		Assert.That(parentBody, Does.Not.Contain("innerViewportRect"),
			"The size-reference rect is the first sibling under the viewport — parenting there draws behind the view RT.");
		string dockBody = src.Substring(dock, Math.Min(500, src.Length - dock));
		Assert.That(dockBody, Does.Contain("innerViewportRect"),
			"Corner placement must still track the aspect-fitted image.");
		Assert.That(src, Does.Contain("ApplyCornerDock"));
	}

	[Test]
	public void AttachRpcReportsMountedAndVisibleSeparately() {
		string bridge = ReadRepo("Assets/_gm/Features/AddonSystem/ViewportAxisGizmo_AddonBridge.cs");
		Assert.That(bridge, Does.Contain("r[\"mounted\"] = mounted"));
		Assert.That(bridge, Does.Contain("r[\"visible\"] = visible"));
		Assert.That(bridge, Does.Contain("IsGizmoUsable()"),
			"visible must mean the canvas is shown (3D nav on), not merely that the GameObject is active.");
		Assert.That(bridge, Does.Contain("IsAnyMountedGizmo()"));
	}

	[Test]
	public void SocketServerPublishesAndDispatchesTheAttachCommand() {
		string src = ReadRepo("Assets/_gm/Features/AddonSystem/Addon_SocketServer.cs");
		Assert.That(src, Does.Contain("\"spz.ui.attach_viewport_axis_gizmo\""),
			"The capability list must advertise the gizmo attach so add-ons can feature-detect it.");
		Assert.That(src, Does.Contain("TryExecuteAttachViewportAxisGizmo(@params ?? new JObject())"),
			"Advertising without a dispatch branch would be scaffold-only.");
		Assert.That(src, Does.Contain("ViewportAxisGizmo_AddonBridge.TryAttachFromCore"));
	}

	[Test]
	public void AddonManagerTreatsTheGizmoAsViewportOnly() {
		Assert.That(Addon_MGR.IsViewportOnlyAddon(Addon_MGR.ViewportAxisGizmoAddonId), Is.True,
			"The gizmo lives on the viewport and must never create a Command Ribbon tab.");
		Assert.That(Addon_MGR.IsViewportOnlyAddon(Addon_MGR.RibbonOnlyFullscreenAddonId), Is.True);
		Assert.That(Addon_MGR.IsViewportOnlyAddon("GpuFlowSPZ"), Is.False);
		Assert.That(Addon_MGR.ViewportAxisGizmoAddonId, Is.EqualTo(ViewportAxisGizmo_AddonBridge.AddonId));
	}

	[Test]
	public void AddonManagerAttachesNativelyWhenPythonNeverRegisters() {
		string src = ReadRepo("Assets/_gm/Features/AddonSystem/Addon_MGR.cs");
		Assert.That(src, Does.Contain("StartEnsureViewportAxisGizmo"),
			"HTTP-off / register() failure must still attach the widget on the main thread.");
		Assert.That(src, Does.Contain("StopEnsureAndTeardownViewportAxisGizmo"),
			"Disable must stop the attach-retry coroutine before destroying the widget.");
		Assert.That(src, Does.Contain("ViewportAxisGizmo_UI.TeardownAllForAddonDisabled()"),
			"Turning the add-on off must remove the widget.");
		int ensure = src.IndexOf("IEnumerator CoEnsureViewportAxisGizmo()", StringComparison.Ordinal);
		Assert.That(ensure, Is.GreaterThan(0));
		string body = src.Substring(ensure, Math.Min(2800, src.Length - ensure));
		Assert.That(body, Does.Contain("TryAttachFromCore(null)"));
		int attachAt = body.IndexOf("TryAttachFromCore(null)", StringComparison.Ordinal);
		int recheckAt = body.IndexOf("if (!IsAddonEnabled(ViewportAxisGizmoAddonId))", attachAt, StringComparison.Ordinal);
		Assert.That(recheckAt, Is.GreaterThan(attachAt),
			"After TryAttach the loop must re-check enabled state so a mid-frame disable cannot leave a zombie.");
		Assert.That(body, Does.Contain("Keep watching"),
			"Once mounted the ensure loop must keep running so a MainViewport rebuild can re-attach.");
		Assert.That(body, Does.Contain("TeardownAllForAddonDisabled()"),
			"Noticing the dial is off inside the ensure loop must tear the widget down, not only yield break.");
	}

	[Test]
	public void AddonPackageShipsIconAndCallsTheAttachRpc() {
		string init = ReadRepo("Assets/StreamingAssets/Addons/ViewportAxisGizmoSPZ/__init__.py");
		Assert.That(init, Does.Contain("attach_viewport_axis_gizmo"));
		Assert.That(init, Does.Not.Contain("create_panel("), "Viewport-only add-on: no Command Ribbon tab.");

		string manifest = ReadRepo("Assets/StreamingAssets/Addons/ViewportAxisGizmoSPZ/addon.json");
		Assert.That(manifest, Does.Contain("\"version\""));
		Assert.That(manifest, Does.Contain("\"description\""));

		Assert.That(File.Exists(RepoPath("Assets/StreamingAssets/Addons/ViewportAxisGizmoSPZ/lantern.png")), Is.True,
			"The lantern glyph must ship with the add-on — the center button loads it from StreamingAssets.");

		string client = ReadRepo("Assets/StreamingAssets/AddonSystem/spz.py");
		Assert.That(client, Does.Contain("def attach_viewport_axis_gizmo("),
			"spz.py must expose the helper the add-on calls.");
	}

	#endregion
}
