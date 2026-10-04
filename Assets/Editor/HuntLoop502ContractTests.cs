using System.IO;
using NUnit.Framework;

public sealed class HuntLoop502ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop502_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "StableDiffusion_Hub.cs");
		Assert.That(src, Does.Contain("Save_MGR.instance?.SaveProjectionTextures(isDilate);"));
	}
}
