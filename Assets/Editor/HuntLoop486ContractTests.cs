using System.IO;
using NUnit.Framework;

public sealed class HuntLoop486ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop486_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Settings", "SceneResolution_MGR.cs");
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.ReRenderAll_soon();"));
	}
}
