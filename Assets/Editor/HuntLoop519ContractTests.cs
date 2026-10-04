using System.IO;
using NUnit.Framework;

public sealed class HuntLoop519ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop519_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Neural_Models.cs");
		Assert.That(src, Does.Contain("Coroutines_MGR.instance?.StartCoroutine(GetModels_crtn());"));
	}
}
