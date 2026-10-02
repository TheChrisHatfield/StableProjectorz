using System.IO;
using NUnit.Framework;

/// <summary>
/// Delete non-selected icons passed the flag that can also destroy the chosen background icon.
/// </summary>
public sealed class HuntLoop79ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void NonSelectedIconDelete_KeepsTheChosenIcon() {
		string list = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(list, Does.Contain("DeleteAllIcons_ExceptChosen( deleteEvenSelected_maybe:false)"));
		Assert.That(list, Does.Contain("if (ConfirmPopup_UI.instance == null) return"));
		Assert.That(list, Does.Contain("Viewport_StatusText.instance?.ShowStatusText"));

		string group = Read("Assets", "_gm", "Features", "Icons", "IconUI", "ArtIconsGroup.cs");
		Assert.That(group, Does.Contain("if (icons == null) return"));
		Assert.That(group, Does.Contain("if (myGenData == null || chosenIcon == null) return"));
		Assert.That(group, Does.Contain("SkyboxBackground_MGR.instance != null"));
	}
}
