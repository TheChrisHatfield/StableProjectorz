using System.IO;
using NUnit.Framework;

public sealed class HuntLoop522ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop522_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Scheduler.cs");
		Assert.That(src, Does.Contain("Coroutines_MGR.instance?.StopCoroutine(_catalogFetch);"));
	}
}
