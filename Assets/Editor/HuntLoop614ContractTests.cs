using System.IO;
using NUnit.Framework;

/// <summary>Writing the Cryptomatte Union depth PNG could throw out of the upload coroutine.</summary>
public sealed class HuntLoop614ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void UnionDepthWrite_ReportsError() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Cryptomatte", "CryptomatteComfyApply.cs");
		Assert.That(src, Does.Contain("Cryptomatte Union depth could not be written: "));
	}
}
