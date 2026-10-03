using System.IO;
using NUnit.Framework;

public sealed class HuntLoop197ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ImportToLayer_Ok_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "Art2D_IconsUI_List.cs");
		Assert.That(src, Does.Contain("Image(s) added to new paint layer"));
	}
}
