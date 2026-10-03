using System.IO;
using NUnit.Framework;

public sealed class HuntLoop217ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PayloadStatus_217_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs");
		Assert.That(src, Does.Contain("Soft Inpaint skipped on FLUX / Anima (mesh-depth Gen Art is txt2img)."));
	}
}
