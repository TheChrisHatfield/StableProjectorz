using System.IO;
using NUnit.Framework;

public sealed class HuntLoop272ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt272_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Webui", "Launch_WebUI_bat_File.cs");
		Assert.That(src, Does.Contain(@"	        Viewport_StatusText.instance?.ShowStickyMsg(SdLoadingStickyMsg, new Color(1f, 0.85f, 0.35f, 1f));"));
	}
}
