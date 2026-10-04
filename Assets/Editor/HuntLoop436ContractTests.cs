using System.IO;
using NUnit.Framework;

public sealed class HuntLoop436ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop436_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Paint", "Inpaint", "Inpaint_MaskPainter.cs");
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.ReRenderAll_soon();"));
	}
}
