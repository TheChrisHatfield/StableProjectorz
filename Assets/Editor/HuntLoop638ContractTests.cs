using System.IO;
using NUnit.Framework;

/// <summary>A blank selected-icon guid is what save writes when nothing is selected, and new Guid threw.</summary>
public sealed class HuntLoop638ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void IconGroupLoad_DoesNotParseABlankSelection() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("Guid.TryParse(_iconsListSL._mainSelectedIcon_groupGuid, out Guid selectedGroup)"));
		Assert.That(src, Does.Contain("if (genData == null) return null;"));
		Assert.That(src, Does.Contain("icon_group_SL.icons == null"));
	}
}
