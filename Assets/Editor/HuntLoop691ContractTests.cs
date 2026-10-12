using System.IO;
using NUnit.Framework;

/// <summary>Skip a generator-catalogue row when its prefab or parent is missing so later rows can still spawn.</summary>
public sealed class HuntLoop691ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt691_KeepsTheRestOfThePath() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Generators Catalogue UI", "Gen3D_Catalogue_UI.cs");
		Assert.That(src, Does.Contain(@"if (entry == null || _row_PREFAB == null || _rows_parent == null) return;"));
	}
}
