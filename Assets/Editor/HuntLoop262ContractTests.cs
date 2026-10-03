using System.IO;
using NUnit.Framework;

public sealed class HuntLoop262ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt262_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_DownloadHelper.cs");
		Assert.That(src, Does.Contain(@"	            Viewport_StatusText.instance?.ShowStatusText(userMessage, false, 5f, false);"));
	}
}
