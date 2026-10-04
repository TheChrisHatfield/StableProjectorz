using System.IO;
using NUnit.Framework;

public sealed class HuntLoop493ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop493_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "Skybox + Background", "HDR_PanoSkybox_MGR.cs");
		Assert.That(src, Does.Contain("StableDiffusion_Hub.instance?.ManuallyControlnetDetect(ctrlPayload, onDetected);"));
	}
}
