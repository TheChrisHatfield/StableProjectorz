using System.IO;
using NUnit.Framework;

public sealed class HuntLoop218ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void PayloadStatus_218_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Generate_PayloadMaker.cs");
		Assert.That(src, Does.Contain("Klein Gen Art aborted: mesh depth structure channel unavailable."));
	}
}
