using System.IO;
using NUnit.Framework;

public sealed class HuntLoop521ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop521_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Samplers.cs");
		Assert.That(src, Does.Contain("Coroutines_MGR.instance?.StartCoroutine( GetSamplers_crtn() );"));
	}
}
