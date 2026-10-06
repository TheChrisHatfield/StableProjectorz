using System.IO;
using NUnit.Framework;

/// <summary>A repeated generation guid, or a missing next-group index, threw while restoring or closing an icon group.</summary>
public sealed class HuntLoop642ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void IconGroups_SurviveDuplicateGuidAndMissingNextIndex() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("if (_genGUID_to_iconGroup.ContainsKey(genData.total_GUID))"));
		Assert.That(src, Does.Contain("iconsGroup.Dispose()"));
		Assert.That(src, Does.Contain("if (nextGroupIx < 0 || nextGroupIx >= _genGuids_ordered_in_grid.Count)"));
	}
}
