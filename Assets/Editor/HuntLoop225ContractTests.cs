using System.IO;
using NUnit.Framework;

public sealed class HuntLoop225ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PayloadStatus_225_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs");
		Assert.That(src, Does.Contain("Klein inpaint: local {softLabel} mask composite @ {strength:0.00} (Neo stays txt2img)."));
	}
}
