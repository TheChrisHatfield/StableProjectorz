using System.IO;
using NUnit.Framework;

/// <summary>
/// Built-in ribbon tabs must retry panel-ref resolution on click; ControlNet being assigned
/// must not skip Art/Mesh/Paint lookup.
/// </summary>
public sealed class CommandRibbonPanelResolveContractTests {

	[Test]
	public void TabToggles_RetryResolveAndDoNotBailOnControlNetAlone() {
		string path = Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Layouts", "RightPanel", "CommandRibbon_UI.cs");
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("StripHostParent(strip)"));
		Assert.That(src, Does.Contain("void TryAssignRibbonPanelBySiblingName"));
		int method = src.IndexOf("void TryResolvePanelRefs()", System.StringComparison.Ordinal);
		int assign = src.IndexOf("TryAssignRibbonPanelBySiblingName", method, System.StringComparison.Ordinal);
		int cnSkip = src.IndexOf("if (_SD_ControlNets_List_Panel != null) return;", method, System.StringComparison.Ordinal);
		Assert.That(assign, Is.GreaterThan(method));
		Assert.That(cnSkip, Is.GreaterThan(assign),
			"ControlNet skip must run after sibling name assignment so Art/Mesh/Paint can still resolve.");
		string art = Body(src, "void OnArtList_Toggle(");
		Assert.That(art, Does.Contain("TryResolvePanelRefs()"));
		string mesh = Body(src, "void On_3D_Meshes_Toggle(");
		Assert.That(mesh, Does.Contain("TryResolvePanelRefs()"));
		string cn = Body(src, "void On_ControlNets_Toggle(");
		Assert.That(cn, Does.Contain("TryResolvePanelRefs()"));
		string bg = Body(src, "void OnArtBgList_Toggle(");
		Assert.That(bg, Does.Contain("TryResolvePanelRefs()"));
	}

	static string Body(string src, string sig) {
		int i = src.IndexOf(sig, System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThan(0), sig);
		return src.Substring(i, System.Math.Min(280, src.Length - i));
	}
}
