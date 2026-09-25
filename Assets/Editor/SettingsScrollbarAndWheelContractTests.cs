using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using spz;

/// <summary>
/// Settings prefab ships a ScrollRect with no verticalScrollbar and no viewport graphic, so overflow
/// rows were unreachable except by hoping a child Graphic ate the wheel. Guards bar + wheel catcher.
/// </summary>
public sealed class SettingsScrollbarAndWheelContractTests {

	[Test]
	public void EnsureSettingsScrollChrome_WiresBarAndWheelCatcher() {
		var host = new GameObject("SettingsHost", typeof(RectTransform));
		try {
			var ui = host.AddComponent<Settings_UI>();
			var panel = new GameObject("Panel", typeof(RectTransform));
			panel.transform.SetParent(host.transform, false);
			SetPrivate(ui, "_settingsPanel_go", panel);

			var scrollGo = new GameObject("ScrollRect", typeof(RectTransform));
			scrollGo.transform.SetParent(panel.transform, false);
			var scroll = scrollGo.AddComponent<ScrollRect>();
			scroll.vertical = false;
			scroll.scrollSensitivity = 1f;
			var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
			content.transform.SetParent(scrollGo.transform, false);
			scroll.content = content.GetComponent<RectTransform>();

			var bar = ui.EnsureSettingsScrollChrome(scroll);
			Assert.That(bar, Is.Not.Null, "Ensure must build a scrollbar when none exists.");
			Assert.That(bar.handleRect, Is.Not.Null, "Handle must be draggable.");
			Assert.That(scroll.verticalScrollbar, Is.EqualTo(bar),
				"ScrollRect.verticalScrollbar must be assigned or the bar never moves.");
			Assert.That(scroll.vertical, Is.True);
			Assert.That(scroll.horizontal, Is.False);
			Assert.That(scroll.scrollSensitivity, Is.GreaterThanOrEqualTo(24f),
				"Prefab TMP fields use sensitivity 1 — that is too weak for the settings list.");
			Assert.That(scroll.GetComponent<Image>(), Is.Not.Null,
				"Wheel needs a Graphic on the ScrollRect so empty padding still receives IScrollHandler.");
			Assert.That(scroll.GetComponent<Image>().raycastTarget, Is.True,
				"Catcher must raycast or the camera steals the wheel through empty gaps.");
			Assert.That(scroll.GetComponent<ScrollRect>() as IScrollHandler, Is.Not.Null);

			var again = ui.EnsureSettingsScrollChrome(scroll);
			Assert.That(again, Is.EqualTo(bar), "Re-open must not stack a second bar.");
			Assert.That(scrollGo.GetComponentsInChildren<Scrollbar>(true).Length, Is.EqualTo(1));
		} finally {
			Object.DestroyImmediate(host);
		}
	}

	[Test]
	public void FixSettingsScrollReadability_EnsuresChrome() {
		var host = new GameObject("SettingsHost", typeof(RectTransform));
		try {
			var ui = host.AddComponent<Settings_UI>();
			var panel = new GameObject("Panel", typeof(RectTransform));
			panel.transform.SetParent(host.transform, false);
			SetPrivate(ui, "_settingsPanel_go", panel);

			var scrollGo = new GameObject("ScrollRect", typeof(RectTransform));
			scrollGo.transform.SetParent(panel.transform, false);
			var scroll = scrollGo.AddComponent<ScrollRect>();
			var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
			content.transform.SetParent(scrollGo.transform, false);
			scroll.content = content.GetComponent<RectTransform>();

			ui.FixSettingsScrollReadability();

			Assert.That(scroll.verticalScrollbar, Is.Not.Null,
				"Opening Settings must wire the bar, not wait for a prefab edit.");
			Assert.That(scroll.GetComponent<Image>() != null && scroll.GetComponent<Image>().raycastTarget, Is.True);
		} finally {
			Object.DestroyImmediate(host);
		}
	}

	[Test]
	public void OpenSettings_And_FixReadability_SourceWiresChrome() {
		string uiPath = Path.Combine(Application.dataPath, "_gm", "Features", "Settings", "Settings_UI.cs");
		string ui = File.ReadAllText(uiPath);
		Assert.That(ui, Does.Contain("EnsureSettingsScrollChrome(scrollRect)"),
			"FixSettingsScrollReadability must wire bar + wheel, not only row spacing.");
		Assert.That(ui, Does.Contain("EnsureSettingsWheelCatcher"),
			"Wheel over empty padding requires a raycast Graphic on the ScrollRect.");
		Assert.That(ui, Does.Not.Contain("Canvas.ForceUpdateCanvases()"),
			"Settings open must not canvas-wide rebuild — that flashes the ribbon window.");

		string mgrPath = Path.Combine(Application.dataPath, "_gm", "Features", "Settings", "Settings_MGR.cs");
		string mgr = File.ReadAllText(mgrPath);
		int open = mgr.IndexOf("void OnButton_OpenSettingsPanel()", System.StringComparison.Ordinal);
		Assert.That(open, Is.GreaterThan(0));
		string body = mgr.Substring(open, System.Math.Min(900, mgr.Length - open));
		Assert.That(body, Does.Contain("FixSettingsScrollReadability()"),
			"Gear open is the connectivity path — chrome must be ensured then, not only in Start.");
	}

	static void SetPrivate(object target, string fieldName, object value) {
		var f = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
		Assert.That(f, Is.Not.Null, fieldName);
		f.SetValue(target, value);
	}
}
