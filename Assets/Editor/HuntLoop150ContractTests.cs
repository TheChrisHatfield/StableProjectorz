using System.IO;
using NUnit.Framework;

public sealed class HuntLoop150ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void OnWillGenerate_ScrollIsNullSafe() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		int i = src.IndexOf("void OnWillGenerate(GenData2D genData)", System.StringComparison.Ordinal);
		Assert.That(i, Is.GreaterThanOrEqualTo(0));
		string body = src.Substring(i, System.Math.Min(420, src.Length - i));
		Assert.That(body, Does.Contain("autoScroll?.ScrollToEnd"));
	}
}
