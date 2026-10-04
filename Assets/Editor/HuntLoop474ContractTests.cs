using System.IO;
using NUnit.Framework;

public sealed class HuntLoop474ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop474_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Render", "Objects_Renderer_MGR.cs");
		Assert.That(src, Does.Contain("ModelsHandler_3D.instance?.DoForIsolatedMeshes( isolateAndEnable:nothing,  DoStuff );"));
	}
}
