using System.IO;
using NUnit.Framework;

public sealed class HuntLoop401ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop401_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Icons", "IconUI", "IconUI.cs");
		Assert.That(src, Does.Contain("StableDiffusion_Hub.instance?.ManuallyUpscale(upscaleFactor, texture0().guid, _genData);"));
	}
}
