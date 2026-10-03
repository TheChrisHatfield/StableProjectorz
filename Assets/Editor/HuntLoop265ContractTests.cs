using System.IO;
using NUnit.Framework;

public sealed class HuntLoop265ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt265_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs");
		Assert.That(src, Does.Contain(@"	                Viewport_StatusText.instance?.ShowStatusText(msg, false, 4f, false);"));
	}
}
