using System.IO;
using NUnit.Framework;

public sealed class HuntLoop504ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop504_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetUnit_Dropdowns.cs");
		Assert.That(src, Does.Contain("SD_ControlNetsList_UI.instance?.DoForEvery_CtrlUnit( Adjust_StartingStep );"));
	}
}
