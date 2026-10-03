using System.IO;
using NUnit.Framework;

public sealed class HuntLoop224ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PayloadStatus_224_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs");
		Assert.That(src, Does.Contain("Klein img2img init from ControlNet {kleinUnitIx} ({kleinSrcLabel}), denoise {denoiseStrength_:0.00}."));
	}
}
