using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Viewport context menu must not NRE when CommandRibbon_UI or the art list is missing.
/// </summary>
public sealed class ViewportContextMenuRibbonNullContractTests {

	[Test]
	public void DecideArtPanel_GuardsRibbonAndArtListSingletons() {
		string path = Path.GetFullPath(Path.Combine(
			Application.dataPath,
			"..",
			"Assets/_gm/Features/Viewport/Main View ContextMenu/Viewport_ContextMenu_MGR_UI.cs"));
		Assert.That(File.Exists(path), Is.True, path);
		string src = File.ReadAllText(path);
		Assert.That(src, Does.Contain("var ribbon = CommandRibbon_UI.instance;"));
		Assert.That(src, Does.Contain("if (ribbon == null) return;"));
		Assert.That(src, Does.Contain("var artList = Art2D_IconsUI_List.instance;"));
		Assert.That(src, Does.Contain("if (artList == null) return;"));
		Assert.That(src, Does.Not.Contain("CommandRibbon_UI.instance._currentPanel"));
		Assert.That(src, Does.Not.Contain("Art2D_IconsUI_List.instance._mainSelectedIcon"));
		Assert.That(src, Does.Contain("affectThisIcon._genData == null"));
		Assert.That(src, Does.Contain("affectThisIcon==null || _currentlyActiveMenu==null"));
	}
}
