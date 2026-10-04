using System.IO;
using NUnit.Framework;

public sealed class HuntLoop509ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop509_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Maker.cs");
		Assert.That(src, Does.Contain("GenData2D_Archive.instance?.WillGenerate(genData);"));
	}
}
