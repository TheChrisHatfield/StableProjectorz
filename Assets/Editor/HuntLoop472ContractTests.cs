using System.IO;
using NUnit.Framework;

public sealed class HuntLoop472ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop472_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Undo", "PaintUndo_MGR.cs");
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.ReRenderAll_soon();"));
	}
}
