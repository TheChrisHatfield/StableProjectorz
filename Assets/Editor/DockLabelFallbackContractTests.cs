using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// FULL/SRN and OPEN/HIDE RIGHT dock labels must never vanish when switching Nomad <-> default theme.
/// Source contracts: every dock-face apply ends with a fallback pass, and the cached OPEN RIGHT label is
/// re-resolved when it is destroyed or moved out of the menu.
/// </summary>
public sealed class DockLabelFallbackContractTests {

	static string ReadRepo(string relative) =>
		File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", relative)));

	[Test]
	public void DockFaceApply_RunsFallbackAfterCore() {
		string src = ReadRepo("Assets/_gm/Features/StableDiffusion/WorkflowToolsRibbon SD/RibbonViewportFullViewOnScreen_Toggle_UI.cs");
		int wrapper = src.IndexOf("static void ApplyDockFaceChrome(RectTransform face", System.StringComparison.Ordinal);
		Assert.That(wrapper, Is.GreaterThan(0));
		string body = src.Substring(wrapper, System.Math.Min(700, src.Length - wrapper));
		Assert.That(body, Does.Contain("ApplyDockFaceChromeCore(face, ref iconImg, glyph, sculpt, t, forceFullSrnLabel);"));
		int fallback = body.IndexOf("EnsureDockLabelFallback(face, sculpt, forceFullSrnLabel);", System.StringComparison.Ordinal);
		int core = body.IndexOf("ApplyDockFaceChromeCore(", System.StringComparison.Ordinal);
		Assert.That(fallback, Is.GreaterThan(core),
			"The fallback must run after the core apply, or a theme swap can leave the label hidden.");
	}

	[Test]
	public void Fallback_RestoresTextEnabledAndCollapsedRect_AndOnlyFixesContrastUnderNomad() {
		string src = ReadRepo("Assets/_gm/Features/StableDiffusion/WorkflowToolsRibbon SD/RibbonViewportFullViewOnScreen_Toggle_UI.cs");
		int at = src.IndexOf("static void EnsureDockLabelFallback(", System.StringComparison.Ordinal);
		Assert.That(at, Is.GreaterThan(0));
		string body = src.Substring(at, System.Math.Min(1800, src.Length - at));
		Assert.That(body, Does.Contain("label.enabled = true;"));
		Assert.That(body, Does.Contain("string.IsNullOrWhiteSpace(label.text)"));
		Assert.That(body, Does.Contain("rt.rect.width < 2f"));
		int sculpt = body.IndexOf("if (!sculpt)", System.StringComparison.Ordinal);
		int contrast = body.IndexOf("label.color = ", System.StringComparison.Ordinal);
		Assert.That(sculpt, Is.GreaterThan(0));
		Assert.That(contrast, Is.GreaterThan(sculpt),
			"Color contrast must only change under Nomad (sculpt); the default theme stays authored.");
	}

	[Test]
	public void FullViewPrimaryLabel_SwitchesToExitCaptionWhileSessionOn_Source() {
		string src = ReadRepo("Assets/_gm/Features/StableDiffusion/WorkflowToolsRibbon SD/RibbonViewportFullViewOnScreen_Toggle_UI.cs");
		Assert.That(src, Does.Contain("ResolveFullViewDockLabel(bool sessionOn)"));
		Assert.That(src, Does.Contain("FULL\\nSCREEN\\nEXT"));
		Assert.That(src, Does.Contain("RefreshFullViewPrimaryLabel()"));
		int fill = src.IndexOf("void RefreshActiveFill()", System.StringComparison.Ordinal);
		Assert.That(fill, Is.GreaterThan(0));
		string fillBody = src.Substring(fill, System.Math.Min(900, src.Length - fill));
		Assert.That(fillBody, Does.Contain("RefreshFullViewPrimaryLabel()"),
			"Enter/leave full view must retitle the dock face, not only the fill tint");
		int refresh = src.IndexOf("void RefreshFullViewPrimaryLabel()", System.StringComparison.Ordinal);
		Assert.That(refresh, Is.GreaterThan(0));
		string refreshBody = src.Substring(refresh, System.Math.Min(1400, src.Length - refresh));
		Assert.That(refreshBody, Does.Not.Contain("EnsureDesignFontPt("),
			"EXT 11pt must not rewrite SpzUiThemeDesignFontPt or Restore SPZ keeps the shrunken face");
		Assert.That(refreshBody, Does.Contain("if (SpzUiThemeOps.ShouldRecolorBoundChrome)"),
			"Live fontSize write must be Nomad-gated; builtin keeps authored size");
		Assert.That(refreshBody, Does.Contain("tmp.fontSize = ResolveFullViewDockLabelPt(on)"));
	}

	[Test]
	public void OpenRightLabel_ReResolvesWhenCachedRefIsStale() {
		string src = ReadRepo("Assets/_gm/Features/StableDiffusion/WorkflowToolsRibbon SD/RibbonViewportFullViewOnScreen_Toggle_UI.cs");
		Assert.That(src, Does.Contain("!_openRightDockLabel.transform.IsChildOf(_fullViewMenuRt)"),
			"A cached OPEN RIGHT label that left the menu must be re-resolved, not written to silently.");
	}
}
