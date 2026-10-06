using System.IO;
using NUnit.Framework;

/// <summary>Forge checkpoint scan threw again inside the catch.</summary>
public sealed class HuntLoop599ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ForgeScan_ReturnsEmptyWhenBothListingsFail() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Controlnet", "ForgeNeoCheckpointRouter.cs");
		Assert.That(src, Does.Contain("catch (System.Exception) { return System.Array.Empty<string>(); }"));
	}
}
