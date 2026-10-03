using System.IO;
using NUnit.Framework;

public sealed class HuntLoop163ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ChangeVisibility_NullSafeRerender() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		int i = src.IndexOf("ChangeVisibility_of_IconGroup", System.StringComparison.Ordinal);
		string body = src.Substring(i, System.Math.Min(180, src.Length - i));
		Assert.That(body, Does.Contain("Objects_Renderer_MGR.instance?.ReRenderAll_soon()"));
	}
}
