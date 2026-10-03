using System.IO;
using NUnit.Framework;

public sealed class TabsGroupClickWireContractTests {

	[Test]
	public void RuntimeTabs_WireClickIdempotentlyAndUnsubscribeOnRemove() {
		string elem = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "_Core", "UI (reusable)", "Widgets and Gadgets", "Tabs", "TabsGroupElem_UI.cs"));
		string group = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "_Core", "UI (reusable)", "Widgets and Gadgets", "Tabs", "TabsGroup_UI.cs"));
		Assert.That(elem, Does.Contain("void WireButton(Button btn)"));
		Assert.That(elem, Does.Contain("InitForRuntime"));
		Assert.That(elem, Does.Contain("SetRuntimeActiveHighlight"));
		Assert.That(elem, Does.Contain("RemoveListener(OnClicked)"));
		Assert.That(group, Does.Contain("tabElem.onClicked -= OnTabClicked"));
		Assert.That(group, Does.Contain("tab.onClicked -= act"));
		string ribbon = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Layouts", "RightPanel", "CommandRibbon_UI.cs"));
		int ensure = ribbon.IndexOf("void EnsurePaintTabExists()", System.StringComparison.Ordinal);
		Assert.That(ensure, Is.GreaterThan(0));
		string ensureBody = ribbon.Substring(ensure, System.Math.Min(2800, ribbon.Length - ensure));
		Assert.That(ensureBody, Does.Contain("SubscribeForTab(\"paint\", On_Paint_Toggle)"));
	}
}
