using System.Reflection;
using NUnit.Framework;
using spz;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// The FOV prefab ships without an EventTrigger. Awake must add one so a drag
/// arms FOV compensation once, and so setup does not throw before theme subscribe.
/// </summary>
public sealed class FovSliderDragTriggerContractTests {

	[TearDown]
	public void TearDown() {
		SpzUiThemeOps.ResetTheme();
	}

	[Test]
	public void Awake_AddsDragTriggerWhenThePrefabHasNone() {
		var root = new GameObject("Fov");
		root.SetActive(false);
		var sliderGo = new GameObject("slider", typeof(RectTransform));
		sliderGo.transform.SetParent(root.transform, false);
		sliderGo.SetActive(false);
		MultiView_CamerasFOV fov = null;
		try {
			var snapping = sliderGo.AddComponent<SliderUI_Snapping>();
			fov = root.AddComponent<MultiView_CamerasFOV>();
			typeof(MultiView_CamerasFOV).GetField(
				"_camera_FOV_slider", BindingFlags.Instance | BindingFlags.NonPublic)
				.SetValue(fov, snapping);

			typeof(MultiView_CamerasFOV).GetMethod(
				"Awake", BindingFlags.Instance | BindingFlags.NonPublic)
				.Invoke(fov, null);

			var trigger = sliderGo.GetComponent<EventTrigger>();
			Assert.That(trigger, Is.Not.Null);
			Assert.That(trigger.triggers, Is.Not.Null);
			Assert.That(trigger.triggers.Count, Is.EqualTo(2));
			Assert.That(trigger.triggers[0].eventID, Is.EqualTo(EventTriggerType.PointerDown));
			Assert.That(trigger.triggers[1].eventID, Is.EqualTo(EventTriggerType.PointerUp));
		}
		finally {
			// Awake was invoked by hand on an inactive root, so Unity never runs OnDestroy and the
			// ThemeChanged subscription would outlive the test. Run the teardown ourselves.
			if (fov != null) {
				typeof(MultiView_CamerasFOV).GetMethod(
					"OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)
					.Invoke(fov, null);
			}
			Object.DestroyImmediate(root);
		}
	}
}
