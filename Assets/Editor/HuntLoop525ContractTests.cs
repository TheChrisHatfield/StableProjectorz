using System.IO;
using NUnit.Framework;

public sealed class HuntLoop525ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop525_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Upscalers.cs");
		Assert.That(src, Does.Contain("StableDiffusion_Hub.instance?.isCanGenerate(out can_genArt, out can_genBG);"));
	}
}
