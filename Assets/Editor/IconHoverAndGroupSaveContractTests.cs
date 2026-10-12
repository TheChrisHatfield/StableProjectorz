using System.IO;
using NUnit.Framework;

public sealed class IconHoverAndGroupSaveContractTests {

	[Test]
	public void Hover_DoesNotRequireBothContextMenus() {
		string icon = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Icons", "IconUI", "IconUI.cs"));
		Assert.That(icon, Does.Contain("_art_contextMenu != null && _art_contextMenu.gameObject.activeSelf"));
		Assert.That(icon, Does.Contain("if (_art_contextMenu == null) return;"));
		Assert.That(icon, Does.Contain("if (myIconsGroup == null) return;"));

		string list = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs"));
		Assert.That(list, Does.Contain("if (_genGUID_to_iconGroup.ContainsKey(genData.total_GUID)) return;"));
		Assert.That(list, Does.Contain("[IconsUI_List] Save icon group failed:"));

		string group = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Icons", "IconUI", "ArtIconsGroup.cs"));
		Assert.That(group, Does.Contain("int n = Math.Min(grpSL.icons.Count, icons.Length);"));
		Assert.That(group, Does.Contain("[ArtIconsGroup] Load icon "));
	}
}
