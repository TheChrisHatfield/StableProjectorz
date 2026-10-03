using System.IO;
using NUnit.Framework;

public sealed class HuntLoop164ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void DisableSolo_NullSafeRerender() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("disable_IsSolo_inAllGroups"));
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.ReRenderAll_soon()"));
	}
}
