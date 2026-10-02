using System.IO;
using NUnit.Framework;

/// <summary>
/// Merge-all art icons opened the confirm dialog and the save manager without checking either existed.
/// </summary>
public sealed class HuntLoop84ContractTests {

	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ArtMerge_SkipsMissingPopupAndSaveManager() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "Art2D_IconsUI_List.cs");
		Assert.That(src, Does.Contain("if (ConfirmPopup_UI.instance == null) return"));
		Assert.That(src, Does.Contain("if (Save_MGR.instance == null) return"));
	}
}
