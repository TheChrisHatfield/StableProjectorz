using System.Reflection;
using NUnit.Framework;
using spz;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Project load under Nomad must clear DEP depth preview (black silhouette overlay).
/// FileBrowser click-through can re-enable DEP after a single next-frame clear — suppress must restart.
/// </summary>
public sealed class LeftRibbonDepthPreviewLoadTests {

	[Test]
	public void EnsureDepthPreviewOffClearsToggleWithoutNotify() {
		var root = new GameObject("LeftRibbonDepthLoad");
		root.SetActive(false);
		try {
			var ui = root.AddComponent<LeftRibbon_UI>();
			var togGo = new GameObject("DEP", typeof(RectTransform), typeof(Image), typeof(Toggle));
			togGo.transform.SetParent(root.transform, false);
			var toggle = togGo.GetComponent<Toggle>();
			toggle.targetGraphic = togGo.GetComponent<Image>();
			toggle.isOn = true;
			bool notified = false;
			toggle.onValueChanged.AddListener(_ => notified = true);

			SetPrivate(ui, "_toggleDepthMode_button", toggle);
			ui.EnsureDepthPreviewOff();

			Assert.That(toggle.isOn, Is.False);
			Assert.That(notified, Is.False, "SetIsOnWithoutNotify must not re-fire load side effects");
		}
		finally {
			Object.DestroyImmediate(root);
		}
	}

	[Test]
	public void BeginEnsureDepthPreviewOffAfterLoad_RestartsSuppressCoroutine() {
		var root = new GameObject("LeftRibbonDepthLoadRestart");
		try {
			var ui = root.AddComponent<LeftRibbon_UI>();
			var togGo = new GameObject("DEP", typeof(RectTransform), typeof(Image), typeof(Toggle));
			togGo.transform.SetParent(root.transform, false);
			var toggle = togGo.GetComponent<Toggle>();
			toggle.targetGraphic = togGo.GetComponent<Image>();
			toggle.isOn = true;
			SetPrivate(ui, "_toggleDepthMode_button", toggle);

			ui.BeginEnsureDepthPreviewOffAfterLoad();
			Assert.That(toggle.isOn, Is.False, "sync clear on begin");

			var crtField = typeof(LeftRibbon_UI).GetField("_depthPreviewOffAfterLoadCrt",
				BindingFlags.Instance | BindingFlags.NonPublic);
			Assert.That(crtField, Is.Not.Null);
			var first = crtField.GetValue(ui) as Coroutine;
			Assert.That(first, Is.Not.Null, "suppress coroutine must start when active");

			toggle.isOn = true; // simulate FileBrowser click-through re-arming DEP
			ui.BeginEnsureDepthPreviewOffAfterLoad();
			Assert.That(toggle.isOn, Is.False, "second begin must clear again");
			var second = crtField.GetValue(ui) as Coroutine;
			Assert.That(second, Is.Not.Null);
			Assert.That(second, Is.Not.SameAs(first), "must Stop+restart so late click-through is covered");
		}
		finally {
			Object.DestroyImmediate(root);
		}
	}

	[Test]
	public void CoEnsureDepthPreviewOffAfterLoad_WaitsForFileBrowserAndMultiFrame() {
		string leftRibbon = System.IO.Path.Combine(Application.dataPath,
			"_gm/Features/Viewport/Main Viewport/LeftRibbon_UI.cs");
		string helper = System.IO.Path.Combine(Application.dataPath,
			"_gm/Features/Save Load Import Export/ProjectSaveLoad_Helper.cs");
		Assert.That(System.IO.File.Exists(leftRibbon), Is.True, leftRibbon);
		Assert.That(System.IO.File.Exists(helper), Is.True, helper);

		string ribbonSrc = System.IO.File.ReadAllText(leftRibbon);
		Assert.That(ribbonSrc, Does.Contain("KeyMousePenInput.isFileBrowserOpen()"));
		Assert.That(ribbonSrc, Does.Contain("BeginEnsureDepthPreviewOffAfterLoad"));
		Assert.That(ribbonSrc, Does.Contain("for (int i = 0; i < 8; i++)"),
			"must clear across multiple frames after FileBrowser closes");

		string helperSrc = System.IO.File.ReadAllText(helper);
		Assert.That(helperSrc, Does.Contain("BeginEnsureDepthPreviewOffAfterLoad()"),
			"end-of-apply must re-assert DEP off after other UI Load paths");
	}

	[Test]
	public void SaveAndLoad_SkipMissingDepthWidgetsAndStillClearPreview() {
		var root = new GameObject("LeftRibbonSave");
		root.SetActive(false);
		try {
			var ui = root.AddComponent<LeftRibbon_UI>();
			var togGo = new GameObject("DEP", typeof(RectTransform), typeof(Image), typeof(Toggle));
			togGo.transform.SetParent(root.transform, false);
			var toggle = togGo.GetComponent<Toggle>();
			toggle.isOn = true;
			SetPrivate(ui, "_toggleDepthMode_button", toggle);

			var spz = new StableProjectorz_SL();
			Assert.DoesNotThrow(() => ui.Save(spz));
			Assert.That(spz.mainViewWindow_ToolsRibbon, Is.Not.Null);

			ui.Load(null);
			Assert.That(toggle.isOn, Is.False, "missing save data must still clear DEP");
		}
		finally {
			Object.DestroyImmediate(root);
		}
	}

	static void SetPrivate(object target, string fieldName, object value) {
		var f = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
		Assert.That(f, Is.Not.Null, fieldName);
		f.SetValue(target, value);
	}
}
