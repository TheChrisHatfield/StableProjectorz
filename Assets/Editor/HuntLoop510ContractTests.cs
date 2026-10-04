using System.IO;
using NUnit.Framework;

public sealed class HuntLoop510ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop510_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs");
		Assert.That(src, Does.Contain("Objects_Renderer_MGR.instance?.EnsureInpaintColorLayerAppliedForCapture();"));
	}
}
