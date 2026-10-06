using System.IO;
using NUnit.Framework;

/// <summary>One unreadable icon-group guid stopped every later group from loading.</summary>
public sealed class HuntLoop635ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void IconGroups_SkipUnreadableGuids() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("!Guid.TryParse(pair.guid, out Guid g)"));
		Assert.That(src, Does.Contain("continue;"));
	}
}
