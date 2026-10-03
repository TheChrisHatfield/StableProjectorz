using System.IO;
using NUnit.Framework;

public sealed class HuntLoop268ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt268_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "SD_ControlNetsList_UI.cs");
		Assert.That(src, Does.Contain(@"	            Viewport_StatusText.instance?.ShowStatusText("));
	}
}
