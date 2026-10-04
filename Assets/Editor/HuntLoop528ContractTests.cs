using System.IO;
using NUnit.Framework;

public sealed class HuntLoop528ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop528_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_VAE.cs");
		Assert.That(src, Does.Contain("Coroutines_MGR.instance?.StartCoroutine(GetVAEs_crtn());"));
	}
}
