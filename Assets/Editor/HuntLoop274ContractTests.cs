using System.IO;
using NUnit.Framework;

public sealed class HuntLoop274ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt274_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Webui", "Launch_WebUI_bat_File.cs");
		Assert.That(src, Does.Contain(@"	        Viewport_StatusText.instance?.ShowStatusText(readyOrFailMsg, false, ok ? 4f : 8f, false);"));
	}
}
