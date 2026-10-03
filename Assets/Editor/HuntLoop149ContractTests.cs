using System.IO;
using NUnit.Framework;

public sealed class HuntLoop149ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void OnAfterAllLoaded_ScrollIsNullSafe() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("autoScroll?.ScrollToEnd(0.4f, isScrollDown:true)"));
	}
}
