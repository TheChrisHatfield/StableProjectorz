using System.IO;
using NUnit.Framework;

public sealed class HuntLoop267ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt267_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs");
		Assert.That(src, Does.Contain(@"	            if (Viewport_StatusText.instance != null){
	                Viewport_StatusText.instance?.ShowStatusText(
	                    ""Skipped ControlNet: control image encode failed."", false, 4f, false);"));
	}
}
