using System.IO;
using NUnit.Framework;

public sealed class HuntLoop492ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop492_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Skybox + Background", "HDR_PanoSkybox_MGR.cs");
		Assert.That(src, Does.Contain("SD_WorkflowOptionsRibbon_UI.instance?.SetIsSoftInpaint_from_script(false);"));
	}
}
