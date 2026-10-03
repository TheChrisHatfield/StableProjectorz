using System.IO;
using NUnit.Framework;

public sealed class HuntLoop261ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt261_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_DownloadHelper.cs");
		Assert.That(src, Does.Contain(@"	            Viewport_StatusText.instance?.ShowStatusText(status, false, 8f, false);"));
	}
}
