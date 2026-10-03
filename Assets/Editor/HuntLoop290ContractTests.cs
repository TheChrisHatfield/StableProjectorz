using System.IO;
using NUnit.Framework;

public sealed class HuntLoop290ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt290_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "Skybox + Background", "UI", "SkyboxColorButtons_UI_MGR.cs");
		Assert.That(src, Does.Contain(@"	        MouseWorkbench_Zone.instance?.ShowAtScreenCoord(screenPoint, image.color, "));
	}
}
