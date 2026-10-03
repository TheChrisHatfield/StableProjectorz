using System.IO;
using NUnit.Framework;

public sealed class HuntLoop277ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt277_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Webui", "Launch_WebUI_bat_File.cs");
		Assert.That(src, Does.Contain(@"	                if (Viewport_StatusText.instance != null)
	                    Viewport_StatusText.instance?.ShowStatusText(
	                        needRestartForHide"));
	}
}
