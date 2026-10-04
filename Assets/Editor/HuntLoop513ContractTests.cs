using System.IO;
using NUnit.Framework;

public sealed class HuntLoop513ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop513_CaptureBlitsColorOnceInsideThePayload() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs");
		string payload = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs");
		Assert.That(src, Does.Not.Contain("EnsureInpaintColorLayerAppliedForCapture"));
		Assert.That(payload, Does.Contain("EnsureInpaintColorLayerAppliedForCapture"));
	}
}
