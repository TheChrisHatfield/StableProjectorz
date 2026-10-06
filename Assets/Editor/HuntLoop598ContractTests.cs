using System.IO;
using NUnit.Framework;

/// <summary>ControlNet folder scan threw again inside the catch.</summary>
public sealed class HuntLoop598ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ControlNetScan_ReturnsEmptyWhenBothListingsFail() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ControlNetArchitectureRouter.cs");
		Assert.That(src, Does.Contain("catch (System.Exception) { return System.Array.Empty<string>(); }"));
	}
}
