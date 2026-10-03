using System.IO;
using NUnit.Framework;

public sealed class HuntLoop158ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ImportButton_GuardsHelper() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		int i = src.IndexOf("void OnButton_ImportCustomImage", System.StringComparison.Ordinal);
		string body = src.Substring(i, System.Math.Min(220, src.Length - i));
		Assert.That(body, Does.Contain("if (Images_ImportHelper.instance == null) return"));
	}
}
