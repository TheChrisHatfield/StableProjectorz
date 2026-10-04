using System.IO;
using NUnit.Framework;

public sealed class HuntLoop514ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop514_HelperDoesNotBlitBeforeThePayloadCapture() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs");
		Assert.That(src, Does.Not.Contain("EnsureInpaintColorLayerAppliedForCapture"));
		Assert.That(src, Does.Contain("WaitForEndOfFrame"));
	}
}
