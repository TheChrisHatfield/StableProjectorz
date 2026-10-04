using System.IO;
using NUnit.Framework;

public sealed class HuntLoop295ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop295_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_WorkflowOptionsRibbon_UI.cs");
		Assert.That(src, Does.Contain("Rembg_PythonRunner.instance?.RemoveBackground_Rembg(rembg_arg);"));
	}
}
