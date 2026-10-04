using System.IO;
using NUnit.Framework;

public sealed class HuntLoop411ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop411_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "Art2D_IconsUI_List.cs");
		Assert.That(src, Does.Contain("Save_MGR.instance?.MergeIcons( onHaveAlbedo, oldIcons_survive: true);"));
	}
}
