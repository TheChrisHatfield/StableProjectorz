using System.IO;
using NUnit.Framework;

public sealed class HuntLoop165ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void IconClone_NullSafeRerender() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI_List_Art", "IconsUI_List.cs");
		Assert.That(src, Does.Contain("genData_clone.ForceEvent_OnGenerationCompleted()"));
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.ReRenderAll_soon()"));
	}
}
