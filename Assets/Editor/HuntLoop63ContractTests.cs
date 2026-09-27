using System.IO;
using NUnit.Framework;

/// <summary>
/// Art import, export, and the icon menu threw when a generation, folder pick, or delete button was missing.
/// </summary>
public sealed class HuntLoop63ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ArtImportExportAndMenu_SkipMissingPieces() {
		string art = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "Art2D_IconsUI_List.cs");
		Assert.That(art, Does.Contain("if (info == null || info.isKeep_Art2D_Icons)"));
		Assert.That(art, Does.Contain("if (genDict == null) return"));
		Assert.That(art, Does.Contain("if (d != null)"));
		Assert.That(art, Does.Contain("if (ConfirmPopup_UI.instance == null) return"));
		Assert.That(art, Does.Contain("if (paths == null || paths.Length == 0) return"));
		Assert.That(art, Does.Contain("if (i == null || i._genData == null) continue"));
		Assert.That(art, Does.Not.Contain("proj_genData.ForEach"));

		string bg = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_BG", "ArtBG_IconsUI_List.cs");
		Assert.That(bg, Does.Contain("if (info == null || info.isKeep_ArtBG_Icons)"));
		Assert.That(bg, Does.Contain("paths == null || paths.Length == 0"));
		Assert.That(bg, Does.Contain("if (i == null || i._genData == null) continue"));

		string menu = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI_Art2D_ContextMenu.cs");
		Assert.That(menu, Does.Contain("if (_delete_button != null)"));
		Assert.That(menu, Does.Contain("void SetDepthObstructorsActive"));
		Assert.That(menu, Does.Contain("_showDepth_toggle != null"));
		Assert.That(menu, Does.Not.Contain("_disableWhenDepth.ForEach"));
	}
}
