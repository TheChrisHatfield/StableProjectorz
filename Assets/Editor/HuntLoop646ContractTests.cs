using System.IO;
using NUnit.Framework;

/// <summary>Reloading a project threw while clearing the old icon groups, so the new groups never spawned.</summary>
public sealed class HuntLoop646ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void IconReload_SnapshotsGroupsBeforeDestroy() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("_genGUID_to_iconGroup.Values.ToList()"));
		Assert.That(src, Does.Contain("if (_iconsListSL == null) return;"));
	}
}
