using System.IO;
using NUnit.Framework;

public sealed class HuntLoop264ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt264_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_UI.cs");
		Assert.That(src, Does.Contain(@"	            if (Viewport_StatusText.instance != null){
	                Viewport_StatusText.instance?.ShowStatusText(
	                    ""Skipped ControlNet: InstantX / Fun-Union / Anima mesh-depth is not sent from a Cryptomatte slot."","));
	}
}
