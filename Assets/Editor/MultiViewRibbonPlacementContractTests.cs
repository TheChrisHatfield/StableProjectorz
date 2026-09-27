using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using spz;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Restoring cameras with no POV list must keep the current count.
/// A null POV toggle must not throw when the edit brush asks which view is on.
/// </summary>
public sealed class MultiViewRibbonPlacementContractTests {

	[Test]
	public void Restore_KeepsCountWhenPlacementDataIsMissingOrEmpty() {
		var root = new GameObject("MultiViewPlacement");
		root.SetActive(false);
		try {
			var ribbon = root.AddComponent<MultiView_Ribbon_UI>();
			SetWanted(ribbon, 3);
			InvokeRestore(ribbon, null);
			Assert.That(Wanted(ribbon), Is.EqualTo(3));

			var empty = new GenData2D(
				GenerationData_Kind.TemporaryDummyNoPics,
				false,
				Vector3.zero,
				null);
			InvokeRestore(ribbon, empty);
			Assert.That(Wanted(ribbon), Is.EqualTo(3));

			var one = new CameraPovInfo(true, Vector3.zero, Quaternion.identity, 50f, Vector2.zero);
			var placed = new GenData2D(
				GenerationData_Kind.TemporaryDummyNoPics,
				false,
				Vector3.zero,
				new List<CameraPovInfo> { one });
			InvokeRestore(ribbon, placed);
			Assert.That(Wanted(ribbon), Is.EqualTo(1));
		}
		finally {
			Object.DestroyImmediate(root);
		}
	}

	[Test]
	public void CurrentPov_IsZeroWhenTheToggleListIsMissing() {
		var root = new GameObject("MultiViewPov");
		root.SetActive(false);
		try {
			var ribbon = root.AddComponent<MultiView_Ribbon_UI>();
			Assert.That(ribbon.currentPovIx, Is.EqualTo(0));
			Assert.That(ribbon._isShowGrid, Is.False);

			var pov = new GameObject("POV", typeof(RectTransform), typeof(Image), typeof(Toggle));
			pov.transform.SetParent(root.transform, false);
			pov.transform.SetSiblingIndex(2);
			var toggle = pov.GetComponent<Toggle>();
			toggle.isOn = true;
			typeof(MultiView_Ribbon_UI).GetField(
				"_editPOV_toggles", BindingFlags.Instance | BindingFlags.NonPublic)
				.SetValue(ribbon, new List<Toggle> { null, toggle });
			Assert.That(ribbon.currentPovIx, Is.EqualTo(5 - pov.transform.GetSiblingIndex()));
		}
		finally {
			Object.DestroyImmediate(root);
		}
	}

	[Test]
	public void EnsurePovToggles_SkipsAMissingSlot() {
		var root = new GameObject("MultiViewNullPov");
		root.SetActive(false);
		try {
			var ribbon = root.AddComponent<MultiView_Ribbon_UI>();
			typeof(MultiView_Ribbon_UI).GetField(
				"_editPOV_toggles", BindingFlags.Instance | BindingFlags.NonPublic)
				.SetValue(ribbon, new List<Toggle> { null, null });
			var method = typeof(MultiView_Ribbon_UI).GetMethod(
				"LateUpdate_EnsureEditPOV_Toggles", BindingFlags.Instance | BindingFlags.NonPublic);
			Assert.DoesNotThrow(() => method.Invoke(ribbon, null));
		}
		finally {
			Object.DestroyImmediate(root);
		}
	}

	static void SetWanted(MultiView_Ribbon_UI ribbon, int n) {
		typeof(MultiView_Ribbon_UI).GetField(
			"_wantedNumCams", BindingFlags.Instance | BindingFlags.NonPublic)
			.SetValue(ribbon, n);
	}

	static int Wanted(MultiView_Ribbon_UI ribbon) {
		return (int)typeof(MultiView_Ribbon_UI).GetField(
			"_wantedNumCams", BindingFlags.Instance | BindingFlags.NonPublic)
			.GetValue(ribbon);
	}

	static void InvokeRestore(MultiView_Ribbon_UI ribbon, GenData2D gen) {
		typeof(MultiView_Ribbon_UI).GetMethod(
			"OnCameraPlacements_Restored", BindingFlags.Instance | BindingFlags.NonPublic)
			.Invoke(ribbon, new object[] { gen });
	}
}
