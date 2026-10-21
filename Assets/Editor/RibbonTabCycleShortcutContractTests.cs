using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using spz;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tab / Shift+Tab cycles Command Ribbon strip tabs (built-ins + add-ons). Wheel needs a wide
/// Graphic on the overflow viewport so empty gaps do not lose the scroll to the 3D view.
/// Spec micro: ribbon tab strip overflow + keyboard strip navigation.
/// </summary>
public sealed class RibbonTabCycleShortcutContractTests {

	static string Read(params string[] parts)
		=> File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void TabsGroup_CanCycleActiveTabInStripOrder() {
		var host = new GameObject("TabsHost");
		try {
			var group = host.AddComponent<TabsGroup_UI>();
			var a = MakeTab(host.transform, "art list", selected: true);
			var b = MakeTab(host.transform, "paint", selected: false);
			var c = MakeTab(host.transform, "addon_demo", selected: false);
			InjectTabs(group, a, b, c);

			var next = group.TryCycleActiveTab(+1);
			Assert.That(next, Is.SameAs(b));
			Assert.That(b.IsVisuallySelectedAsActiveTab(), Is.True);
			Assert.That(a.IsVisuallySelectedAsActiveTab(), Is.False);

			var prev = group.TryCycleActiveTab(-1);
			Assert.That(prev, Is.SameAs(a));
			Assert.That(a.IsVisuallySelectedAsActiveTab(), Is.True);

			group.TryCycleActiveTab(+1);
			group.TryCycleActiveTab(+1);
			var wrap = group.TryCycleActiveTab(+1);
			Assert.That(wrap, Is.SameAs(a), "forward from last tab wraps to first");
		}
		finally {
			Object.DestroyImmediate(host);
		}
	}

	[Test]
	public void TabsGroup_FirstCycleWithNothingSelected_LandsOnAnEndTab() {
		var host = new GameObject("TabsHostNone");
		try {
			var group = host.AddComponent<TabsGroup_UI>();
			var a = MakeTab(host.transform, "art list", selected: false);
			var b = MakeTab(host.transform, "paint", selected: false);
			var c = MakeTab(host.transform, "addon_demo", selected: false);
			InjectTabs(group, a, b, c);

			var next = group.TryCycleActiveTab(+1);
			Assert.That(next, Is.SameAs(a), "Tab with no selection must open the first strip tab");
			Assert.That(a.IsVisuallySelectedAsActiveTab(), Is.True);

			a.Toggle(false);
			b.Toggle(false);
			c.Toggle(false);
			var prev = group.TryCycleActiveTab(-1);
			Assert.That(prev, Is.SameAs(c), "Shift+Tab with no selection must open the last strip tab");
		}
		finally {
			Object.DestroyImmediate(host);
		}
	}

	[Test]
	public void CommandRibbon_SourceWiresTabShortcutAndWheelCatcher() {
		string ribbon = Read("Assets", "_gm", "Layouts", "RightPanel", "CommandRibbon_UI.cs");
		Assert.That(ribbon, Does.Contain("KeyCode.Tab"));
		Assert.That(ribbon, Does.Contain("TryCycleActiveTab"));
		Assert.That(ribbon, Does.Contain("RevealRibbonTabInStripScroll(_tabGroup.GetActiveTabOrNull())"));
		Assert.That(ribbon, Does.Contain("clickArtList_toggle_manual() { TrySwitchRibbonTabByTitle(\"art list\"); }"));
		Assert.That(ribbon, Does.Contain("if (addonTabWasSelected)"));
		Assert.That(ribbon, Does.Contain("TrySwitchRibbonTabByTitle"));
		Assert.That(ribbon, Does.Contain("EnsureRibbonTabStripWheelCatcher"));
		Assert.That(ribbon, Does.Contain("isSomeInputFieldActive"));
		string tabs = Read("Assets", "_gm", "_Core", "UI (reusable)", "Widgets and Gadgets", "Tabs", "TabsGroup_UI.cs");
		Assert.That(tabs, Does.Contain("TryCycleActiveTab"));
		Assert.That(tabs, Does.Contain("GetActiveTabOrNull"));
		string mgr = Read("Assets", "_gm", "Features", "AddonSystem", "AddonManager_UI.cs");
		Assert.That(mgr, Does.Contain("EnsureAddonListWheelCatcher"));
	}

	static TabsGroupElem_UI MakeTab(Transform parent, string title, bool selected) {
		var go = new GameObject(title);
		go.transform.SetParent(parent, false);
		var active = new GameObject("Active");
		active.transform.SetParent(go.transform, false);
		active.SetActive(selected);
		var inactive = new GameObject("Inactive");
		inactive.transform.SetParent(go.transform, false);
		inactive.SetActive(!selected);
		var elem = go.AddComponent<TabsGroupElem_UI>();
		elem.InitForRuntime(title, null);
		elem.SetRuntimeActiveHighlight(active);
		return elem;
	}

	static void InjectTabs(TabsGroup_UI group, params TabsGroupElem_UI[] tabs) {
		var field = typeof(TabsGroup_UI).GetField("_tabs", BindingFlags.Instance | BindingFlags.NonPublic);
		Assert.That(field, Is.Not.Null);
		field.SetValue(group, new List<TabsGroupElem_UI>());
		foreach (var t in tabs)
			group.AddTab(t);
	}
}
